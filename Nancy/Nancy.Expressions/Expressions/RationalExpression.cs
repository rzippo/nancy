using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Unipi.Nancy.Expressions.Equivalences;
using Unipi.Nancy.Expressions.Utility;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.Expressions.Visitors;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Numerics;
using Unipi.Nancy.Expressions.Json;

namespace Unipi.Nancy.Expressions;

/// <summary>
/// The class aims at providing the main methods to build, manipulate and print expressions which evaluate to rational
/// numbers and are based on NetCal curves.
/// </summary>
[System.Text.Json.Serialization.JsonConverter(typeof(Json.ExpressionSystemJsonConverter))]
public abstract record RationalExpression : IGenericExpression<Rational>, IVisitableRational, IValueCacheOwner
{
    #region Properties

    /// <inheritdoc />
    public string Name { get; init; }

    /// <inheritdoc />
    public int Generation { get; init; }

    /// <inheritdoc />
    public ExpressionSettings? Settings { get; init; }

    /// <summary>
    /// Private cache field for <see cref="Value"/>
    /// </summary>
    internal Lazy<Rational>? _value;

    /// <summary>
    /// The class aims at providing the main methods to build, manipulate and print expressions which evaluate to rational
    /// numbers and are based on NetCal curves.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    protected RationalExpression(
        string expressionName = "", 
        ExpressionSettings? settings = null
    )
    {
        Name = expressionName;
        Settings = settings;
    }

    /// <inheritdoc />
    public Rational Value => Compute();
    
    /// <inheritdoc cref="IExpression.IsComputed"/>
    public bool IsComputed
        => Volatile.Read(ref _value) is { IsValueCreated: true };

    /// <summary>
    /// Always <see langword="true"/>.
    /// </summary>
    /// <remarks>
    /// A <see cref="Rational"/>'s cached value is a pair of integers, however expensive it was to compute, so clearing it frees nothing worth the recomputation.
    /// </remarks>
    protected internal virtual bool ValueCacheIsCheap => true;

    /// <inheritdoc />
    /// <remarks>
    /// Does nothing: a <see cref="Rational"/> is always cheap to keep, as <see cref="ValueCacheIsCheap"/> says.
    /// </remarks>
    void IValueCacheOwner.DropValueIfLargerThan(int threshold) { }

    /// <summary>
    /// Clears this node's own cached <see cref="Value"/>, and, per <paramref name="scope"/>, its descendants', mutating them in place.
    /// </summary>
    /// <remarks>
    /// Mutating in place is what makes this cheap: a shared node's memory is reclaimed while every ancestor holding a reference to it stays as it is.
    /// <see cref="ValueCacheIsCheap"/> is always <see langword="true"/> here, so this node keeps its own cache unless the clearing is forced.
    /// Recursion still descends into its children, which can be <see cref="Curve"/>-typed and arbitrarily large.
    /// </remarks>
    /// <param name="scope">Whether to clear this node alone or its subtree.</param>
    /// <param name="force">If true, discard all value and predicate caches in the selected scope, including cheap caches and retained exceptions.</param>
    public void ClearValueCache(CacheClearScope scope = CacheClearScope.Subtree, bool force = false)
    {
        if (this is IExpressionLeaf leaf)
        {
            if (force)
                leaf.ResetValueCaches();
        }
        else if (force || !ValueCacheIsCheap)
            Interlocked.Exchange(ref _value, null);

        if (scope == CacheClearScope.SelfOnly)
            return;

        foreach (var child in (this as IExpressionNode)?.Children ?? [])
        {
            if (scope == CacheClearScope.SubtreeUntilNamed && !string.IsNullOrEmpty(child.Name))
                continue;
            child.ClearValueCache(scope, force);
        }
    }

    #endregion Properties

    #region Constructors

    /// <summary>
    /// Copy constructor.
    /// </summary>
    /// <param name="other">The other value.</param>
    /// <remarks>
    /// Made explicit so that the `with` operator carries what the caller set, the name, the generation and the settings, and leaves behind the cache fields, which the new expression has to earn again.
    /// </remarks>
    public RationalExpression(RationalExpression other)
    {
        Name = other.Name;
        Generation = other.Generation;
        Settings = other.Settings;
    }

    #endregion Constructors

    #region Equality

    /// <summary>
    /// True if <paramref name="other"/> is the same operator over the same operands.
    /// </summary>
    /// <remarks>
    /// <see cref="Name"/>, <see cref="Generation"/> and <see cref="Settings"/> do not participate:
    /// an expression by a different name is the same expression.
    /// Each arity overrides this further with its own operand comparison, on top of this base check.
    /// </remarks>
    /// <param name="other">The expression to compare with.</param>
    public virtual bool Equals(RationalExpression? other)
        => other is not null;

    /// <inheritdoc />
    /// <remarks>
    /// Seeded by the concrete <see cref="Type"/>, so every expression's hash differs from the hash of the bare value it wraps, a <see cref="RationalNumberExpression"/> from its own <see cref="Rational"/> included.
    /// </remarks>
    public override int GetHashCode()
        => HashCode.Combine(274127119, GetType());

    #endregion Equality

    #region Methods

    /// <inheritdoc />
    public Rational Compute(ExpressionSettings? settings = null)
        => (Volatile.Read(ref _value) ?? InitializeValueCache(settings)).Value;

    private Lazy<Rational> InitializeValueCache(ExpressionSettings? settings)
    {
        var candidate = new Lazy<Rational>(() =>
        {
            var evaluator = new RationalExpressionEvaluator(settings);
            var value = evaluator.GetResult(this);
            evaluator.ReleaseOperands(ExpressionSettings.Resolve(settings, Settings)?.CacheSettings);
            return value;
        }, LazyThreadSafetyMode.ExecutionAndPublication);
        // Retain the selected holder: a concurrent clear may replace the field before evaluation finishes.
        return Interlocked.CompareExchange(ref _value, candidate, null) ?? candidate;
    }

    /// <inheritdoc cref="IExpression.ComputeWithoutResult"/>
    public void ComputeWithoutResult()
    {
        Compute();
    }

    #region Accept

    /// <inheritdoc />
    public void Accept(IExpressionVisitor<Rational> visitor)
        => Accept((IRationalExpressionVisitor)visitor);

    /// <summary>
    /// Method used for implementing the Visitor design pattern: the visited object must "accept" the visitor object.
    /// </summary>
    /// <param name="visitor">The Visitor object</param>
    public abstract void Accept(IRationalExpressionVisitor visitor);

    /// <inheritdoc />
    public TResult Accept<TResult>(IExpressionVisitor<Rational, TResult> visitor)
        => Accept((IRationalExpressionVisitor<TResult>)visitor);

    /// <inheritdoc />
    public abstract TResult Accept<TResult>(IRationalExpressionVisitor<TResult> visitor);

    #endregion Accept

    /// <inheritdoc />
    public string ToLatexString(int depth = 20, bool showRationalsAsName = false)
    {
        var latexFormatterVisitor = new LatexFormatterVisitor(depth, showRationalsAsName);
        var (sb, _) = Accept(latexFormatterVisitor);
        var latexExpr = sb.ToString();

        return latexExpr;
    }

    /// <inheritdoc />
    public string ToUnicodeString(int depth = 20, bool showRationalsAsName = false)
    {
        var unicodeFormatterVisitor = new UnicodeFormatterVisitor(depth, showRationalsAsName);
        var (sb, _) = Accept(unicodeFormatterVisitor);
        var unicodeExpr = sb.ToString();

        return unicodeExpr;
    }

    /// <inheritdoc />
    public string ToMppgString(int depth = 20, bool showRationalsAsName = false)
    {
        var mppgFormatterVisitor = new MppgFormatterVisitor(depth, showRationalsAsName);
        var (sb, _) = Accept(mppgFormatterVisitor);
        var mppgExpr = sb.ToString();

        return mppgExpr;
    }

    /// <inheritdoc />
    public sealed override string ToString()
        => ToUnicodeString();

    /// <inheritdoc />
    public double Estimate()
    {
        throw new NotImplementedException();
    }

    #region Replace

    /// <summary>
    /// Replaces every occurrence of a sub-expression in the expression to which the method is applied, and returns what the rewrite did.
    /// </summary>
    /// <param name="expressionPattern">The sub-expression to look for in the main expression for being replaced.</param>
    /// <param name="newExpressionToReplace">The new sub-expression.</param>
    /// <param name="ignoreNotMatchedExpressions">Whether unmatched expressions should be ignored.</param>
    /// <returns>
    /// The result, carrying the new expression, how many sites were replaced, and where.
    /// When the pattern matches nothing, the expression is the original, unchanged, and <see cref="ExpressionRewriteResult.Matched"/> is <see langword="false"/>.
    /// </returns>
    public ExpressionRewriteResult ReplaceByValueWithResult<T1>(
        IGenericExpression<T1> expressionPattern,
        IGenericExpression<T1> newExpressionToReplace,
        bool ignoreNotMatchedExpressions = false
    )
        => ExpressionRewriter
            .ReplaceByValue(this, expressionPattern, newExpressionToReplace, ignoreNotMatchedExpressions);

    /// <summary>
    /// Replaces every occurrence of a sub-expression in the expression to which the method is applied.
    /// </summary>
    /// <param name="expressionPattern">The sub-expression to look for in the main expression for being replaced.</param>
    /// <param name="newExpressionToReplace">The new sub-expression.</param>
    /// <param name="ignoreNotMatchedExpressions">Whether unmatched expressions should be ignored.</param>
    /// <returns>
    /// New expression object (of type <see cref="RationalExpression"/>) with replaced sub-expressions.
    /// When the pattern matches nothing, this is the original expression, unchanged.
    /// Use <see cref="ReplaceByValueWithResult{T1}"/> to learn whether anything matched.
    /// </returns>
    public RationalExpression ReplaceByValue<T1>(
        IGenericExpression<T1> expressionPattern,
        IGenericExpression<T1> newExpressionToReplace,
        bool ignoreNotMatchedExpressions = false
    )
        => (RationalExpression)ReplaceByValueWithResult(expressionPattern, newExpressionToReplace, ignoreNotMatchedExpressions).Expression;

    IGenericExpression<Rational> IGenericExpression<Rational>.ReplaceByValue<T1>(
        IGenericExpression<T1> expressionPattern,
        IGenericExpression<T1> newExpressionToReplace,
        bool ignoreNotMatchedExpressions) 
        => ReplaceByValue(expressionPattern, newExpressionToReplace, ignoreNotMatchedExpressions);

    /// <summary>
    /// Replaces the sub-expression at a certain position in the expression to which the method is applied, and returns what the rewrite did.
    /// </summary>
    /// <param name="expressionPosition">Position of the expression to be replaced.</param>
    /// <param name="newExpressionToReplace">The new sub-expression.</param>
    /// <returns>
    /// The result, carrying the new expression and the one position that was replaced.
    /// A valid position is always replaced, so nothing is left unmatched; a position that does not fit the expression is rejected with an <see cref="ArgumentException"/>.
    /// </returns>
    public ExpressionRewriteResult ReplaceByPositionWithResult<T1>(ExpressionPosition expressionPosition,
        IGenericExpression<T1> newExpressionToReplace)
        => ExpressionRewriter
            .ReplaceByPosition(this, expressionPosition.Steps, newExpressionToReplace);

    /// <summary>
    /// Replaces the sub-expression at a certain position in the expression to which the method is applied.
    /// </summary>
    /// <param name="expressionPosition">Position of the expression to be replaced.</param>
    /// <param name="newExpressionToReplace">The new sub-expression.</param>
    /// <returns>
    /// New expression object (of type <see cref="RationalExpression"/>) with replaced sub-expression.
    /// A valid position is always replaced, so nothing is left unmatched; a position that does not fit the expression is rejected with an <see cref="ArgumentException"/>.
    /// </returns>
    public RationalExpression ReplaceByPosition<T1>(ExpressionPosition expressionPosition,
        IGenericExpression<T1> newExpressionToReplace)
        => (RationalExpression)ReplaceByPositionWithResult(expressionPosition, newExpressionToReplace).Expression;

    /// <summary>
    /// Replaces the sub-expression at a certain position in the expression to which the method is applied.
    /// </summary>
    /// <param name="expressionPosition">Position of the expression to be replaced.</param>
    /// <param name="newExpressionToReplace">The new sub-expression.</param>
    /// <returns>New expression object (of type <see cref="RationalExpression"/>) with replaced sub-expression.</returns>
    IGenericExpression<Rational> IGenericExpression<Rational>.ReplaceByPosition<T1>(
        ExpressionPosition expressionPosition, IGenericExpression<T1> newExpressionToReplace) =>
        ReplaceByPosition(expressionPosition, newExpressionToReplace);
    
    /// <summary>
    /// Replaces the sub-expression at a certain position in the expression to which the method is applied.
    /// </summary>
    /// <param name="expressionPosition">Position of the expression to be replaced.</param>
    /// <param name="newValueToReplace">The new value to replace the sub-expression.</param>
    /// <param name="name">The name of the new value.</param>
    /// <returns>New expression object (of type <see cref="RationalExpression"/>) with replaced sub-expression.</returns>
    /// <remarks>
    /// A <see cref="Curve"/> is hosted by the rational nodes that take a curve operand, such as <see cref="HorizontalDeviationExpression"/> and <see cref="MaxValueExpression"/>.
    /// A valid position is always replaced; a position that does not fit the expression is rejected with an <see cref="ArgumentException"/>.
    /// </remarks>
    public RationalExpression ReplaceByPosition(ExpressionPosition expressionPosition,
        Curve newValueToReplace,
        [CallerArgumentExpression("newValueToReplace")] string name = ""
    )
        => ReplaceByPosition(expressionPosition, newValueToReplace.ToExpression(name));

    /// <summary>
    /// Replaces the sub-expression at a certain position in the expression to which the method is applied.
    /// </summary>
    /// <param name="expressionPosition">Position of the expression to be replaced.</param>
    /// <param name="newValueToReplace">The new value to replace the sub-expression.</param>
    /// <param name="name">The name of the new value.</param>
    /// <returns>New expression object (of type <see cref="RationalExpression"/>) with replaced sub-expression.</returns>
    /// <remarks>
    /// A <see cref="Rational"/> is hosted wherever a rational node is expected, which in this tree is any operand.
    /// A valid position is always replaced; a position that does not fit the expression is rejected with an <see cref="ArgumentException"/>.
    /// </remarks>
    public RationalExpression ReplaceByPosition(ExpressionPosition expressionPosition,
        Rational newValueToReplace,
        [CallerArgumentExpression("newValueToReplace")] string name = ""
    )
        => ReplaceByPosition(expressionPosition, newValueToReplace.ToExpression(name));

    /// <summary>
    /// Replaces the sub-expression at a certain position in the expression to which the method is applied.
    /// </summary>
    /// <param name="positionPath">Position of the expression to be replaced. The position is expressed as a path from
    /// the root of the expression by using a list of strings "Operand" for unary operators, "LeftOperand"/"RightOperand"
    /// for binary operators, the operand's index, from 0, for n-ary operators.</param>
    /// <param name="newExpressionToReplace">The new sub-expression.</param>
    /// <returns>New expression object (of type <see cref="RationalExpression"/>) with the replaced sub-expression.
    /// A valid position is always replaced; a position that does not fit the expression is rejected with an <see cref="ArgumentException"/>.
    /// </returns>
    [Obsolete("Use the overload taking an ExpressionPosition instead.")]
    public RationalExpression ReplaceByPosition<T1>(IEnumerable<string> positionPath,
        IGenericExpression<T1> newExpressionToReplace)
    {
        return (RationalExpression)ExpressionRewriter
            .ReplaceByPosition(this, new ExpressionPosition(positionPath).Steps, newExpressionToReplace)
            .Expression;
    }

    IGenericExpression<Rational> IGenericExpression<Rational>.ReplaceByPosition<T1>(IEnumerable<string> positionPath,
        IGenericExpression<T1> newExpressionToReplace) => ReplaceByPosition(new ExpressionPosition(positionPath), newExpressionToReplace);

    #endregion Replace

    /// <inheritdoc />
    public ExpressionPosition RootPosition() => new();

    /// <summary>
    /// Changes the name of the expression.
    /// </summary>
    /// <param name="expressionName">The new name of the expression</param>
    /// <returns>
    /// The expression (new object of type <see cref="RationalExpression"/>) with the new name.
    /// </returns>
    /// <remarks>
    /// Renaming can be done using the with operator, but that will clear out the cache fields, causing re-computation of the expression.
    /// This method will instead copy over the cache fields.
    /// </remarks>
    public RationalExpression WithName(string expressionName)
    {
        var changeNameVisitor = new RenameRationalVisitor(expressionName);
        Accept(changeNameVisitor);

        return changeNameVisitor.Result;
    }

    IGenericExpression<Rational> IGenericExpression<Rational>.WithName(string expressionName) =>
        WithName(expressionName);

    /// <returns>
    /// The expression (new object of type <see cref="RationalExpression"/>) with the new generation.
    /// </returns>
    /// <remarks>
    /// Same non-destructive, cache-preserving shape as <see cref="WithName"/>.
    /// </remarks>
    /// <param name="generation">The new generation of the expression.</param>
    public RationalExpression WithGeneration(int generation)
    {
        var changeGenerationVisitor = new RenameRationalVisitor(newGeneration: generation);
        Accept(changeGenerationVisitor);

        return changeGenerationVisitor.Result;
    }

    IGenericExpression<Rational> IGenericExpression<Rational>.WithGeneration(int generation) =>
        WithGeneration(generation);

    /// <summary>
    /// Collapses this expression to a plain leaf wrapping its current <see cref="Value"/>.
    /// </summary>
    /// <remarks>
    /// Pure: this expression's own tree is untouched, and remains exactly as valid as before.
    /// </remarks>
    /// <param name="expressionName">The name of the expression, or null to keep its current name.</param>
    public RationalNumberExpression ToConcrete(string? expressionName = null)
        => new(Value, expressionName ?? Name, Settings);

    /// <summary>
    /// This operator returns true if the value of a rational expression is below or equal than the value of another one.
    /// </summary>
    /// <param name="expressionL">The left operand.</param>
    /// <param name="expressionR">The right operand.</param>
    /// <seealso cref="Rational.operator &lt;=(Rational, Rational)"/>
    public static bool operator <=(RationalExpression expressionL, RationalExpression expressionR)
        => expressionL.Compute() <= expressionR.Compute();

    /// <summary>
    /// This operator returns true if the value of a rational expression is greater or equal than the value of another
    /// one.</summary>
    /// <param name="expressionL">The left operand.</param>
    /// <param name="expressionR">The right operand.</param>
    /// <seealso cref="Rational.operator >=(Rational, Rational)"/>
    public static bool operator >=(RationalExpression expressionL, RationalExpression expressionR)
        => expressionL.Compute() >= expressionR.Compute();

    /// <summary>
    /// Adds the negation operator to the expression.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Negate(Rational)"/>
    public RationalExpression Negate(string expressionName = "", ExpressionSettings? settings = null)
        => new NegateRationalExpression(this, expressionName, settings);

    /// <summary>
    /// Implementation of the unary - operator as the negation of a <see cref="RationalExpression"/>.
    /// </summary>
    /// <param name="expression">The operand expression.</param>
    /// <seealso cref="Rational.operator -(Rational)"/>
    public static RationalExpression operator -(RationalExpression expression)
        => expression.Negate();

    /// <summary>
    /// Implementation of the unary + operator as the identity on a <see cref="RationalExpression"/>.
    /// </summary>
    /// <param name="expression">The operand expression.</param>
    /// <seealso cref="Rational.operator +(Rational)"/>
    public static RationalExpression operator +(RationalExpression expression)
        => expression;

    /// <summary>
    /// Adds the inversion operator to the expression.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Invert(Rational)"/>
    public RationalExpression Invert(string expressionName = "", ExpressionSettings? settings = null)
        => new InvertRationalExpression(this, expressionName, settings);

    /// <summary>
    /// Adds the absolute value operator to the expression.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Abs(Rational)"/>
    public RationalExpression AbsoluteValue(string expressionName = "", ExpressionSettings? settings = null)
        => new RationalAbsoluteValueExpression(this, expressionName, settings);

    /// <summary>
    /// Adds the floor operator to the expression, $\lfloor x \rfloor$.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Floor()"/>
    public RationalExpression Floor(string expressionName = "", ExpressionSettings? settings = null)
        => new RationalFloorExpression(this, expressionName, settings);

    /// <summary>
    /// Adds the ceiling operator to the expression, $\lceil x \rceil$.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Ceil()"/>
    public RationalExpression Ceil(string expressionName = "", ExpressionSettings? settings = null)
        => new RationalCeilExpression(this, expressionName, settings);

    #region Addition

    /// <summary>
    /// Creates a new expression composed of the addition between the current expression and the one passed as argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator +(Rational, Rational)"/>
    public RationalExpression Addition(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => CheckNAryExpressionTypes(typeof(RationalAdditionExpression), this, operand) switch
        {
            1 => ((RationalAdditionExpression)this).Append(operand, expressionName, settings),
            2 => ((RationalAdditionExpression)operand).Append(this, expressionName, settings),
            _ => new RationalAdditionExpression([this, operand], expressionName, settings),
        };

    /// <summary>
    /// Creates a new expression composed of the addition between the expression <paramref name="left"/> and the expression
    /// <paramref name="right"/> passed as arguments.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator +(Rational, Rational)"/>
    public static RationalExpression Addition(RationalExpression left, RationalExpression right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.Addition(right, expressionName, settings:settings);

    /// <summary>
    /// Implementation of the + operator as the addition between <see cref="RationalExpression"/> objects.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Rational.operator +(Rational, Rational)"/>
    public static RationalExpression operator +(RationalExpression left, RationalExpression right)
        => Addition(left, right);

    /// <summary>
    /// Creates a new expression composed of the addition between the current expression and the rational number
    /// (internally converted to <see cref="RationalNumberExpression"/>) passed as argument.
    /// </summary>
    /// <param name="rational">The operand rational number.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator +(Rational, Rational)"/>
    public RationalExpression Addition(Rational rational, [CallerArgumentExpression("rational")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        if (this is RationalAdditionExpression e && string.IsNullOrEmpty(Name))
            return e.Append(new RationalNumberExpression(rational, name), expressionName, settings);
        return new RationalAdditionExpression([this, new RationalNumberExpression(rational, name)], expressionName,
            settings);
    }

    /// <summary>
    /// Creates a new expression composed of the addition between the expression <paramref name="left"/> and the rational
    /// number <paramref name="right"/> (internally converted to <see cref="RationalNumberExpression"/>) passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator +(Rational, Rational)"/>
    public static RationalExpression Addition(RationalExpression left, Rational right, string expressionName = "",
        ExpressionSettings? settings = null)
        => left.Addition(right, expressionName:expressionName, settings:settings);

    /// <summary>
    /// Implementation of the + operator as the addition between a rational expression (<paramref name="left"/>) and a
    /// rational number (<paramref name="right"/>), which is internally converted to a <see cref="RationalNumberExpression"/>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Rational.operator +(Rational, Rational)"/>
    public static RationalExpression operator +(RationalExpression left, Rational right)
        => Addition(left, right);

    #endregion Addition

    #region Subtraction

    /// <summary>
    /// Creates a new expression composed of the subtraction between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator -(Rational, Rational)"/>
    public RationalExpression Subtraction(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new RationalSubtractionExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the subtraction between the expression <paramref name="left"/> and the
    /// expression <paramref name="right"/> passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator -(Rational, Rational)"/>
    public static RationalExpression Subtraction(RationalExpression left, RationalExpression right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.Subtraction(right, expressionName, settings);

    /// <summary>
    /// Implementation of the - operator as the subtraction between <see cref="RationalExpression"/> objects.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Rational.operator -(Rational, Rational)"/>
    public static RationalExpression operator -(RationalExpression left, RationalExpression right)
        => Subtraction(left, right);

    /// <summary>
    /// Creates a new expression composed of the subtraction between the current expression and the rational number
    /// (internally converted to <see cref="RationalNumberExpression"/>) passed as argument.
    /// </summary>
    /// <param name="rational">The operand rational number.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator -(Rational, Rational)"/>
    public RationalExpression Subtraction(Rational rational, [CallerArgumentExpression("rational")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        return new RationalSubtractionExpression(this, new RationalNumberExpression(rational, name), expressionName,
            settings);
    }

    /// <summary>
    /// Creates a new expression composed of the subtraction between the expression <paramref name="left"/> and the rational
    /// number <paramref name="right"/> (internally converted to <see cref="RationalNumberExpression"/>) passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator -(Rational, Rational)"/>
    public static RationalExpression Subtraction(RationalExpression left, Rational right, string expressionName = "",
        ExpressionSettings? settings = null)
        => left.Subtraction(right, expressionName:expressionName, settings:settings);

    /// <summary>
    /// Implementation of the - operator as the subtraction between a rational expression and a ration number
    /// (internally converted to a <see cref="RationalNumberExpression"/>).
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Rational.operator -(Rational, Rational)"/>
    public static RationalExpression operator -(RationalExpression left, Rational right)
        => Subtraction(left, right);

    #endregion Subtraction

    #region Product

    /// <summary>
    /// Creates a new expression composed of the product between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator *(Rational, Rational)"/>
    public RationalExpression Product(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => CheckNAryExpressionTypes(typeof(RationalProductExpression), this, operand) switch
        {
            1 => ((RationalProductExpression)this).Append(operand, expressionName, settings),
            2 => ((RationalProductExpression)operand).Append(this, expressionName, settings),
            _ => new RationalProductExpression([this, operand], expressionName, settings),
        };

    /// <summary>
    /// Creates a new expression composed of the product between the expression <paramref name="left"/> and the expression
    /// <paramref name="right"/> passed as arguments.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator *(Rational, Rational)"/>
    public static RationalExpression Product(RationalExpression left, RationalExpression right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.Product(right, expressionName:expressionName, settings:settings);

    /// <summary>
    /// Implementation of the * operator as the product between <see cref="RationalExpression"/> objects.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Rational.operator *(Rational, Rational)"/>
    public static RationalExpression operator *(RationalExpression left, RationalExpression right)
        => Product(left, right);

    /// <summary>
    /// Creates a new expression composed of the product between the current expression and the rational number
    /// (internally converted to <see cref="RationalNumberExpression"/>) passed as argument.
    /// </summary>
    /// <param name="rational">The operand rational number.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator *(Rational, Rational)"/>
    public RationalExpression Product(Rational rational, [CallerArgumentExpression("rational")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        if (this is RationalProductExpression e && string.IsNullOrEmpty(Name))
            return e.Append(new RationalNumberExpression(rational, name), expressionName, settings);
        return new RationalProductExpression([this, new RationalNumberExpression(rational, name)], expressionName,
            settings);
    }

    /// <summary>
    /// Creates a new expression composed of the product between the expression <paramref name="left"/> and the rational
    /// number <paramref name="right"/> (internally converted to <see cref="RationalNumberExpression"/>) passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator *(Rational, Rational)"/>
    public static RationalExpression Product(RationalExpression left, Rational right, string expressionName = "",
        ExpressionSettings? settings = null)
        => left.Product(right, expressionName:expressionName, settings:settings);

    /// <summary>
    /// Implementation of the * operator as the product between a rational expression (<paramref name="left"/>) and a
    /// rational number (<paramref name="right"/>), which is internally converted to a <see cref="RationalNumberExpression"/>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Rational.operator *(Rational, Rational)"/>
    public static RationalExpression operator *(RationalExpression left, Rational right)
        => Product(left, right);

    #endregion Product

    #region Division

    /// <summary>
    /// Creates a new expression composed of the division between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator /(Rational, Rational)"/>
    public RationalExpression Division(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new RationalDivisionExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the division between the expression <paramref name="left"/> and the expression
    /// <paramref name="right"/> passed as arguments.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator /(Rational, Rational)"/>
    public static RationalExpression Division(RationalExpression left, RationalExpression right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.Division(right, expressionName:expressionName, settings:settings);

    /// <summary>
    /// Implementation of the / operator as the division between <see cref="RationalExpression"/> objects.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Rational.operator /(Rational, Rational)"/>
    public static RationalExpression operator /(RationalExpression left, RationalExpression right)
        => Division(left, right);

    /// <summary>
    /// Creates a new expression composed of the division between the current expression and the rational number
    /// (internally converted to <see cref="RationalNumberExpression"/>) passed as argument.
    /// </summary>
    /// <param name="rational">The operand rational number.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator /(Rational, Rational)"/>
    public RationalExpression Division(Rational rational, [CallerArgumentExpression("rational")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        return new RationalDivisionExpression(
            this, new RationalNumberExpression(rational, name),
            expressionName, settings
        );
    }

    /// <summary>
    /// Creates a new expression composed of the division between the expression <paramref name="left"/> and the rational
    /// number <paramref name="right"/> (internally converted to <see cref="RationalNumberExpression"/>) passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.operator /(Rational, Rational)"/>
    public static RationalExpression Division(RationalExpression left, Rational right, string expressionName = "",
        ExpressionSettings? settings = null)
        => left.Division(right, expressionName:expressionName, settings:settings);

    /// <summary>
    /// Implementation of the / operator as the division between a rational expression (<paramref name="left"/>) and a
    /// rational number (<paramref name="right"/>), which is internally converted to a <see cref="RationalNumberExpression"/>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Rational.operator /(Rational, Rational)"/>
    public static RationalExpression operator /(RationalExpression left, Rational right)
        => Division(left, right);

    #endregion Division

    #region Remainder

    /// <summary>
    /// Creates a new expression composed of the remainder (modulo) between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Remainder(Rational, Rational)"/>
    public RationalExpression Remainder(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new RationalModuloExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the remainder (modulo) between the expression <paramref name="left"/> and the
    /// expression <paramref name="right"/> passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Remainder(Rational, Rational)"/>
    public static RationalExpression Remainder(RationalExpression left, RationalExpression right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.Remainder(right, expressionName, settings);

    /// <summary>
    /// Implementation of the % operator as the remainder (modulo) between <see cref="RationalExpression"/> objects.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Rational.operator %(Rational, Rational)"/>
    public static RationalExpression operator %(RationalExpression left, RationalExpression right)
        => Remainder(left, right);

    /// <summary>
    /// Creates a new expression composed of the remainder (modulo) between the current expression and the rational number
    /// (internally converted to <see cref="RationalNumberExpression"/>) passed as argument.
    /// </summary>
    /// <param name="rational">The operand rational number.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Remainder(Rational, Rational)"/>
    public RationalExpression Remainder(Rational rational, [CallerArgumentExpression("rational")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
        => new RationalModuloExpression(this, new RationalNumberExpression(rational, name), expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the remainder (modulo) between the expression <paramref name="left"/> and the
    /// rational number <paramref name="right"/> (internally converted to <see cref="RationalNumberExpression"/>)
    /// passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Remainder(Rational, Rational)"/>
    public static RationalExpression Remainder(RationalExpression left, Rational right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.Remainder(right, expressionName:expressionName, settings:settings);

    /// <summary>
    /// Implementation of the % operator as the remainder (modulo) between a rational expression
    /// (<paramref name="left"/>) and a rational number (<paramref name="right"/>), which is internally converted
    /// to a <see cref="RationalNumberExpression"/>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Rational.operator %(Rational, Rational)"/>
    public static RationalExpression operator %(RationalExpression left, Rational right)
        => Remainder(left, right);

    #endregion Remainder

    #region Power

    /// <summary>
    /// Creates a new expression composed of the power of the current expression to the exponent passed as argument.
    /// </summary>
    /// <param name="exponent">The exponent of the power.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Pow(Rational, System.Numerics.BigInteger)"/>
    public RationalExpression Pow(RationalExpression exponent, string expressionName = "",
        ExpressionSettings? settings = null)
        => new RationalPowerExpression(this, exponent, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the power of the expression <paramref name="base"/> to the exponent
    /// <paramref name="exponent"/> passed as arguments.
    /// </summary>
    /// <param name="base">The base of the power.</param>
    /// <param name="exponent">The exponent of the power.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Pow(Rational, System.Numerics.BigInteger)"/>
    public static RationalExpression Pow(RationalExpression @base, RationalExpression exponent,
        string expressionName = "", ExpressionSettings? settings = null)
        => @base.Pow(exponent, expressionName, settings);

    #endregion Power

    #region LeastCommonMultiple

    /// <summary>
    /// Creates a new expression composed of the l.c.m. between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.LeastCommonMultiple(Rational, Rational)"/>
    public RationalExpression LeastCommonMultiple(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => CheckNAryExpressionTypes(typeof(RationalLeastCommonMultipleExpression), this, operand) switch
        {
            1 => ((RationalLeastCommonMultipleExpression)this).Append(operand, expressionName, settings),
            2 => ((RationalLeastCommonMultipleExpression)operand).Append(this, expressionName, settings),
            _ => new RationalLeastCommonMultipleExpression([this, operand], expressionName, settings),
        };

    /// <summary>
    /// Creates a new expression composed of the l.c.m. between the expression <paramref name="left"/> and the expression
    /// <paramref name="right"/> passed as arguments.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.LeastCommonMultiple(Rational, Rational)"/>
    public static RationalExpression LeastCommonMultiple(RationalExpression left, RationalExpression right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.LeastCommonMultiple(right, expressionName:expressionName, settings:settings);

    /// <summary>
    /// Creates a new expression composed of the l.c.m. between the current expression and the rational number
    /// (internally converted to <see cref="RationalNumberExpression"/>) passed as argument.
    /// </summary>
    /// <param name="rational">The operand rational number.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.LeastCommonMultiple(Rational, Rational)"/>
    public RationalExpression LeastCommonMultiple(Rational rational,
        [CallerArgumentExpression("rational")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        if (this is RationalLeastCommonMultipleExpression e && string.IsNullOrEmpty(Name))
            return e.Append(new RationalNumberExpression(rational, name), expressionName, settings);
        return new RationalLeastCommonMultipleExpression([this, new RationalNumberExpression(rational, name)],
            expressionName,
            settings);
    }

    /// <summary>
    /// Creates a new expression composed of the l.c.m. between the expression <paramref name="left"/> and the rational
    /// number <paramref name="right"/> (internally converted to <see cref="RationalNumberExpression"/>) passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.LeastCommonMultiple(Rational, Rational)"/>
    public static RationalExpression LeastCommonMultiple(RationalExpression left, Rational right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.LeastCommonMultiple(right, expressionName:expressionName, settings:settings);

    #endregion LeastCommonMultiple

    #region GreatestCommonDivisor

    /// <summary>
    /// Creates a new expression composed of the g.c.d. between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.GreatestCommonDivisor(Rational, Rational)"/>
    public RationalExpression GreatestCommonDivisor(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => CheckNAryExpressionTypes(typeof(RationalGreatestCommonDivisorExpression), this, operand) switch
        {
            1 => ((RationalGreatestCommonDivisorExpression)this).Append(operand, expressionName, settings),
            2 => ((RationalGreatestCommonDivisorExpression)operand).Append(this, expressionName, settings),
            _ => new RationalGreatestCommonDivisorExpression([this, operand], expressionName, settings),
        };

    /// <summary>
    /// Creates a new expression composed of the g.c.d. between the expression <paramref name="left"/> and the expression
    /// <paramref name="right"/> passed as arguments.</summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.GreatestCommonDivisor(Rational, Rational)"/>
    public static RationalExpression GreatestCommonDivisor(RationalExpression left, RationalExpression right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.GreatestCommonDivisor(right, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the g.c.d. between the current expression and the rational number
    /// (internally converted to <see cref="RationalNumberExpression"/>) passed as argument.
    /// </summary>
    /// <param name="rational">The operand rational number.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.GreatestCommonDivisor(Rational, Rational)"/>
    public RationalExpression GreatestCommonDivisor(Rational rational,
        [CallerArgumentExpression("rational")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        if (this is RationalGreatestCommonDivisorExpression e && string.IsNullOrEmpty(Name))
            return e.Append(new RationalNumberExpression(rational, name), expressionName, settings);
        return new RationalGreatestCommonDivisorExpression([this, new RationalNumberExpression(rational, name)],
            expressionName,
            settings);
    }

    /// <summary>
    /// Creates a new expression composed of the g.c.d. between the expression <paramref name="left"/> and the rational
    /// number <paramref name="right"/> (internally converted to <see cref="RationalNumberExpression"/>) passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.GreatestCommonDivisor(Rational, Rational)"/>
    public static RationalExpression GreatestCommonDivisor(RationalExpression left, Rational right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.GreatestCommonDivisor(right, expressionName: expressionName, settings: settings);

    #endregion GreatestCommonDivisor

    #region Minimum

    /// <summary>
    /// Creates a new expression that computes the minimum between the current expression and the one passed as argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Min(Rational[])"/>
    public RationalExpression Min(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => CheckNAryExpressionTypes(typeof(RationalMinimumExpression), this, operand) switch
        {
            1 => ((RationalMinimumExpression)this).Append(operand, expressionName, settings),
            2 => ((RationalMinimumExpression)operand).Append(this, expressionName, settings),
            _ => new RationalMinimumExpression([this, operand], expressionName, settings),
        };

    /// <summary>
    /// Creates a new expression that computes the minimum between the expressions <paramref name="left"/> and <paramref name="right"/> passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Min(Rational[])"/>
    public static RationalExpression Min(RationalExpression left, RationalExpression right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.Min(right, expressionName, settings:settings);

    /// <summary>
    /// Creates a new expression that computes the minimum between the current expression and the rational number passed as argument.
    /// </summary>
    /// <param name="rational">The operand rational number.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Min(Rational[])"/>
    public RationalExpression Min(Rational rational, [CallerArgumentExpression("rational")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        if (this is RationalMinimumExpression e && string.IsNullOrEmpty(Name))
            return e.Append(new RationalNumberExpression(rational, name), expressionName, settings);
        return new RationalMinimumExpression([this, new RationalNumberExpression(rational, name)], expressionName,
            settings);
    }

    /// <summary>
    /// Creates a new expression that computes the minimum between the expression <paramref name="left"/> and the rational number <paramref name="right"/> passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Min(Rational[])"/>
    public static RationalExpression Min(RationalExpression left, Rational right, string expressionName = "",
        ExpressionSettings? settings = null)
        => left.Min(right, expressionName:expressionName, settings:settings);

    /// <summary>
    /// Creates a new expression that computes the minimum between the two rational numbers passed as arguments
    /// (converted to <see cref="RationalNumberExpression"/>).
    /// </summary>
    /// <param name="rationalL">The left operand.</param>
    /// <param name="rationalR">The right operand.</param>
    /// <param name="nameL">The name to assign to the left operand.</param>
    /// <param name="nameR">The name to assign to the right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Min(Rational[])"/>
    public static RationalExpression Min(Rational rationalL, Rational rationalR,
        [CallerArgumentExpression("rationalL")] string nameL = "", [CallerArgumentExpression("rationalR")] string nameR = "",
        string expressionName = "", ExpressionSettings? settings = null)
        => new RationalMinimumExpression([rationalL, rationalR], [nameL, nameR], expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the minimum between the rational number <paramref name="rationalL"/> and the
    /// expression <paramref name="expressionR"/> passed as arguments.
    /// </summary>
    /// <param name="rationalL">The left operand.</param>
    /// <param name="expressionR">The right operand.</param>
    /// <param name="nameL">The name to assign to the left operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Min(Rational[])"/>
    public static RationalExpression Min(Rational rationalL, RationalExpression expressionR,
        [CallerArgumentExpression("rationalL")] string nameL = "",
        string expressionName = "", ExpressionSettings? settings = null)
        => new RationalNumberExpression(rationalL, nameL).Min(expressionR, expressionName, settings);
    
    #endregion Minimum
    
    #region Maximum

    /// <summary>
    /// Creates a new expression that computes the maximum between the current expression and the one passed as argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Max(Rational[])"/>
    public RationalExpression Max(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => CheckNAryExpressionTypes(typeof(RationalMaximumExpression), this, operand) switch
        {
            1 => ((RationalMaximumExpression)this).Append(operand, expressionName, settings),
            2 => ((RationalMaximumExpression)operand).Append(this, expressionName, settings),
            _ => new RationalMaximumExpression([this, operand], expressionName, settings),
        };

    /// <summary>
    /// Creates a new expression that computes the maximum between the expressions <paramref name="left"/> and <paramref name="right"/> passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Max(Rational[])"/>
    public static RationalExpression Max(RationalExpression left, RationalExpression right,
        string expressionName = "", ExpressionSettings? settings = null)
        => left.Max(right, expressionName, settings:settings);

    /// <summary>
    /// Creates a new expression that computes the maximum between the current expression and the rational number passed as argument.
    /// </summary>
    /// <param name="rational">The operand rational number.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Max(Rational[])"/>
    public RationalExpression Max(Rational rational, [CallerArgumentExpression("rational")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        if (this is RationalMaximumExpression e && string.IsNullOrEmpty(Name))
            return e.Append(new RationalNumberExpression(rational, name), expressionName, settings);
        return new RationalMaximumExpression([this, new RationalNumberExpression(rational, name)], expressionName,
            settings);
    }

    /// <summary>
    /// Creates a new expression that computes the maximum between the expression <paramref name="left"/> and the rational number <paramref name="right"/> passed as arguments.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Max(Rational[])"/>
    public static RationalExpression Max(RationalExpression left, Rational right, string expressionName = "",
        ExpressionSettings? settings = null)
        => left.Max(right, expressionName:expressionName, settings:settings);

    /// <summary>
    /// Creates a new expression that computes the maximum between the two rational numbers passed as arguments
    /// (converted to <see cref="RationalNumberExpression"/>).
    /// </summary>
    /// <param name="rationalL">The left operand.</param>
    /// <param name="rationalR">The right operand.</param>
    /// <param name="nameL">The name to assign to the left operand.</param>
    /// <param name="nameR">The name to assign to the right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Max(Rational[])"/>
    public static RationalExpression Max(Rational rationalL, Rational rationalR,
        [CallerArgumentExpression("rationalL")] string nameL = "", [CallerArgumentExpression("rationalR")] string nameR = "",
        string expressionName = "", ExpressionSettings? settings = null)
        => new RationalMaximumExpression([rationalL, rationalR], [nameL, nameR], expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the maximum between the rational number <paramref name="rationalL"/> and the
    /// expression <paramref name="expressionR"/> passed as arguments.
    /// </summary>
    /// <param name="rationalL">The left operand.</param>
    /// <param name="expressionR">The right operand.</param>
    /// <param name="nameL">The name to assign to the left operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Rational.Max(Rational[])"/>
    public static RationalExpression Max(Rational rationalL, RationalExpression expressionR,
        [CallerArgumentExpression("rationalL")] string nameL = "",
        string expressionName = "", ExpressionSettings? settings = null)
        => new RationalNumberExpression(rationalL, nameL).Max(expressionR, expressionName, settings);
    
    #endregion Maximum

    /// <summary>
    /// Private function used during the creation of the expressions to keep the n-ary expressions at the same level
    /// of the expression tree. 
    /// </summary>
    /// <param name="type">Type of the expression that needs to be created</param>
    /// <param name="e1">Left operand</param>
    /// <param name="e2">Right operand</param>
    /// <returns>If <paramref name="type"/> is equal to the type of <paramref name="e1"/> the function returns 1, which means that
    /// the new expression must be created by appending <paramref name="e2"/> to <paramref name="e1"/>.
    /// The opposite holds if <paramref name="type"/> is equal to the type of <paramref name="e2"/>, in this case the function
    /// returns 2.
    /// The function returns 0 when the <paramref name="type"/> is different by the type of <paramref name="e1"/> and
    /// <paramref name="e2"/>.</returns>
    /// <remarks>
    /// A side whose <see cref="IExpression.Name"/> is already bound is never flattened into.
    /// The caller has bound it as a value in its own right, and its internal structure stays its own.
    /// </remarks>
    private static int CheckNAryExpressionTypes(Type type, RationalExpression e1, RationalExpression e2)
    {
        if (e1.GetType() == type && string.IsNullOrEmpty(e1.Name))
            return 1;
        return e2.GetType() == type && string.IsNullOrEmpty(e2.Name) ? 2 : 0;
    }

    #region Equivalence

    /// <summary>
    /// Applies an equivalence to the current expression, at every site where it matches, and returns what the rewrite did.
    /// </summary>
    /// <param name="equivalence">The equivalence to be applied to (a sub-part of) the expression.</param>
    /// <param name="checkType">Since the equivalence is described by a left-side expression and a right-side expression, this parameter identifies the direction of application of the equivalence (match of the left side, and substitution with the right side, or vice versa, or both).</param>
    /// <returns>
    /// The result, carrying the new expression, how many sites were rewritten, where, and what the equivalence's placeholders bound to.
    /// When the equivalence matches nothing, the expression is the original, unchanged, and <see cref="ExpressionRewriteResult.Matched"/> is <see langword="false"/>.
    /// </returns>
    public ExpressionRewriteResult ApplyEquivalenceWithResult(Equivalence equivalence,
        CheckType checkType = CheckType.CheckLeftOnly)
        => ExpressionRewriter
            .ApplyEquivalence(this, equivalence, checkType);

    /// <summary>
    /// Applies an equivalence to the current expression.
    /// </summary>
    /// <param name="equivalence">The equivalence to be applied to (a sub-part of) the expression.</param>
    /// <param name="checkType">Since the equivalence is described by a left-side expression and a right-side
    /// expression, this parameter identifies the direction of application of the equivalence (match of the left side,
    /// and substitution with the right side, or vice versa, or both).</param>
    /// <returns>
    /// The new equivalent expression if the equivalence can be applied, the original expression otherwise.
    /// When the equivalence matches nothing, this is the original expression, unchanged.
    /// Use <see cref="ApplyEquivalenceWithResult"/> to learn whether anything matched.
    /// </returns>
    public RationalExpression ApplyEquivalence(Equivalence equivalence, CheckType checkType = CheckType.CheckLeftOnly)
        => (RationalExpression)ApplyEquivalenceWithResult(equivalence, checkType).Expression;

    IGenericExpression<Rational> IGenericExpression<Rational>.ApplyEquivalence(Equivalence equivalence,
        CheckType checkType)
        => ApplyEquivalence(equivalence, checkType);

    /// <summary>
    /// Applies an equivalence to the current expression, allowing the user to specify the position in the expression in
    /// which the equivalence should be applied.
    /// </summary>
    /// <param name="positionPath">Position of the sub-expression to be replaced with an equivalent one.
    /// The position is expressed as a path from the root of the expression by using a list of strings "Operand" for
    /// unary operators, "LeftOperand"/"RightOperand" for binary operators, the operand's index, from 0, for n-ary operators</param>
    /// <param name="equivalence">The equivalence to be applied to (a sub-part of) the expression.</param>
    /// <param name="checkType">Since the equivalence is described by a left-side expression and a right-side
    /// expression, this parameter identifies the direction of application of the equivalence (match of the left side,
    /// and substitution with the right side, or vice versa, or both).</param>
    /// <returns>The new equivalent expression if the equivalence can be applied, the original expression otherwise.
    /// When the equivalence matches nothing at the position, this is the original expression, unchanged.
    /// </returns>
    [Obsolete("Use the overload taking an ExpressionPosition instead.")]
    public RationalExpression ApplyEquivalenceByPosition(IEnumerable<string> positionPath, Equivalence equivalence,
        CheckType checkType = CheckType.CheckLeftOnly)
    {
        return (RationalExpression)ExpressionRewriter
            .ApplyEquivalenceByPosition(this, new ExpressionPosition(positionPath).Steps, equivalence, checkType)
            .Expression;
    }

    IGenericExpression<Rational> IGenericExpression<Rational>.ApplyEquivalenceByPosition(
        IEnumerable<string> positionPath, Equivalence equivalence,
        CheckType checkType)
        => ApplyEquivalenceByPosition(new ExpressionPosition(positionPath), equivalence, checkType);

    /// <summary>
    /// Applies an equivalence to the current expression at a certain position, and returns what the rewrite did.
    /// </summary>
    /// <param name="expressionPosition">Position of the expression to be replaced</param>
    /// <param name="equivalence">The equivalence to be applied to (a sub-part of) the expression.</param>
    /// <param name="checkType">Since the equivalence is described by a left-side expression and a right-side expression, this parameter identifies the direction of application of the equivalence (match of the left side, and substitution with the right side, or vice versa, or both).</param>
    /// <returns>
    /// The result, carrying the new expression, the one position if it was rewritten, and what the equivalence's placeholders bound to.
    /// When the equivalence matches nothing at the position, the expression is the original, unchanged, and <see cref="ExpressionRewriteResult.Matched"/> is <see langword="false"/>.
    /// </returns>
    public ExpressionRewriteResult ApplyEquivalenceByPositionWithResult(ExpressionPosition expressionPosition,
        Equivalence equivalence, CheckType checkType = CheckType.CheckLeftOnly)
        => ExpressionRewriter
            .ApplyEquivalenceByPosition(this, expressionPosition.Steps, equivalence, checkType);

    /// <summary>
    /// Applies an equivalence to the current expression, allowing the user to specify the position in the expression in
    /// which the equivalence should be applied.
    /// </summary>
    /// <param name="expressionPosition">Position of the expression to be replaced</param>
    /// <param name="equivalence">The equivalence to be applied to (a sub-part of) the expression.</param>
    /// <param name="checkType">Since the equivalence is described by a left-side expression and a right-side
    /// expression, this parameter identifies the direction of application of the equivalence (match of the left side,
    /// and substitution with the right side, or vice versa, or both).</param>
    /// <returns>
    /// The new equivalent expression if the equivalence can be applied, the original expression otherwise.
    /// When the equivalence matches nothing at the position, this is the original expression, unchanged.
    /// Use <see cref="ApplyEquivalenceByPositionWithResult"/> to learn whether anything matched.
    /// </returns>
    public RationalExpression ApplyEquivalenceByPosition(ExpressionPosition expressionPosition, Equivalence equivalence,
        CheckType checkType = CheckType.CheckLeftOnly)
        => (RationalExpression)ApplyEquivalenceByPositionWithResult(expressionPosition, equivalence, checkType).Expression;

    IGenericExpression<Rational> IGenericExpression<Rational>.ApplyEquivalenceByPosition(
        ExpressionPosition expressionPosition, Equivalence equivalence,
        CheckType checkType)
        => ApplyEquivalenceByPosition(expressionPosition, equivalence, checkType);

    #endregion Equivalence

    #endregion Methods

    #region Json Methods

    /// <inheritdoc />
    public string ToJson()
        => ExpressionNewtonsoftJsonConverter.ToJson(this);

    /// <summary>
    /// Deserializes a rational expression written by <see cref="ToJson"/>.
    /// </summary>
    /// <param name="json">The JSON document of the expression.</param>
    /// <param name="settings">The settings given to every expression read.</param>
    /// <returns>The expression.</returns>
    /// <remarks>
    /// A concrete curve read as <see cref="NetworkCalculus.SubAdditiveCurve"/> is tested to be sub-additive with $f(0) = 0$, which costs a convolution of the curve with itself.
    /// To skip the test, or to read references to named expressions, deserialize with an <see cref="ExpressionNewtonsoftJsonConverter"/> so configured.
    /// For documents deeper than 64 nested objects and arrays, register that converter with a larger <see cref="JsonSerializerSettings.MaxDepth"/>.
    /// </remarks>
    /// <exception cref="JsonSerializationException">The document is not a rational expression written by <see cref="ToJson"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// The document is null, or a concrete curve read as <see cref="NetworkCalculus.SubAdditiveCurve"/> is not sub-additive with $f(0) = 0$.
    /// </exception>
    public static RationalExpression FromJson(string json, ExpressionSettings? settings = null)
    {
        var expression = JsonConvert.DeserializeObject<RationalExpression>(json, new ExpressionNewtonsoftJsonConverter { Settings = settings });
        if (expression == null)
            throw new InvalidOperationException("Invalid JSON format.");
        return expression;
    }

    #endregion Json Methods
}