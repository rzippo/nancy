using System.Collections.Concurrent;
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
/// Class which describes NetCal expressions that evaluate to curves. The class aims at providing the main methods to
/// build, manipulate and print network calculus expressions.
/// </summary>
[System.Text.Json.Serialization.JsonConverter(typeof(Json.ExpressionSystemJsonConverter))]
public abstract record CurveExpression : IGenericExpression<Curve>, IVisitableCurve, IValueCacheOwner
{
    #region Properties

    /// <inheritdoc />
    public string Name { get; init; }

    /// <inheritdoc />
    public int Generation { get; init; }

    /// <summary>
    /// Static dictionary field collecting the well-known equivalences, indexed by the "main" type of equivalence
    /// </summary>
    public static readonly ConcurrentDictionary<Type, List<Equivalence>> Equivalences = new();

    /// <inheritdoc />
    public ExpressionSettings? Settings { get; init; }
    
    /// <summary>
    /// Private cache field for <see cref="Value"/>
    /// </summary>
    internal Lazy<Curve>? _value;

    /// <inheritdoc />
    public Curve Value => Compute();

    /// <inheritdoc cref="IExpression.IsComputed"/>
    public bool IsComputed
        => Volatile.Read(ref _value) is { IsValueCreated: true };

    /// <summary>
    /// True if this node's own cached <see cref="Value"/> is small enough to be worth keeping.
    /// </summary>
    /// <remarks>
    /// The cached value's element count is checked against <see cref="CacheSettings.CheapCacheElementThreshold"/>, taken from <see cref="ExpressionSettings.CacheSettings"/> on <see cref="Settings"/>, or from the default threshold when unset.
    /// A node with no cached value yet has nothing to clear, and reports <see langword="true"/>.
    /// </remarks>
    protected internal virtual bool ValueCacheIsCheap
    {
        get
        {
            var cache = Volatile.Read(ref _value);
            if (cache is not { IsValueCreated: true })
                return true;
            var threshold = Settings?.CacheSettings?.CheapCacheElementThreshold
                ?? new CacheSettings().CheapCacheElementThreshold;
            return cache.Value.BaseSequence.Elements.Count <= threshold;
        }
    }

    /// <inheritdoc />
    void IValueCacheOwner.DropValueIfLargerThan(int threshold)
    {
        var cache = Volatile.Read(ref _value);
        if (cache is { IsValueCreated: true } && cache.Value.BaseSequence.Elements.Count > threshold)
            Interlocked.CompareExchange(ref _value, null, cache);
    }

    /// <summary>
    /// Forgets every cached predicate.
    /// </summary>
    private void ClearPredicates()
    {
        Interlocked.Exchange(ref _isSubAdditive, null);
        Interlocked.Exchange(ref _isSuperAdditive, null);
        Interlocked.Exchange(ref _isLeftContinuous, null);
        Interlocked.Exchange(ref _isRightContinuous, null);
        Interlocked.Exchange(ref _isNonNegative, null);
        Interlocked.Exchange(ref _isNonDecreasing, null);
        Interlocked.Exchange(ref _isIncreasing, null);
        Interlocked.Exchange(ref _isConcave, null);
        Interlocked.Exchange(ref _isConvex, null);
        Interlocked.Exchange(ref _isPassingThroughOrigin, null);
        Interlocked.Exchange(ref _isUltimatelyFinite, null);
        Interlocked.Exchange(ref _isPlain, null);
        Interlocked.Exchange(ref _isUltimatelyPlain, null);
        Interlocked.Exchange(ref _isUltimatelyAffine, null);
        Interlocked.Exchange(ref _isUltimatelyConstant, null);
        Interlocked.Exchange(ref _isWellDefined, null);
        Interlocked.Exchange(ref _isNonIncreasing, null);
        Interlocked.Exchange(ref _isDecreasing, null);
        Interlocked.Exchange(ref _isNonPositive, null);
        Interlocked.Exchange(ref _isPositive, null);
        Interlocked.Exchange(ref _isNegative, null);
        Interlocked.Exchange(ref _isConstant, null);
        Interlocked.Exchange(ref _isAffine, null);
        Interlocked.Exchange(ref _isZero, null);
    }

    /// <summary>
    /// Clears this node's own cached <see cref="Value"/>, and, per <paramref name="scope"/>, its descendants', mutating them in place.
    /// </summary>
    /// <remarks>
    /// Mutating in place is what makes this cheap: a shared node's memory is reclaimed while every ancestor holding a reference to it stays as it is.
    /// A node whose own <see cref="ValueCacheIsCheap"/> is <see langword="true"/> keeps its cache, and recursion still descends into its children, since a cheap node can have expensive descendants.
    /// A horizontal deviation is the case to have in mind: its own <see cref="Rational"/> result is two integers, while the curves it was computed from can be arbitrarily large.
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

        if (force)
            ClearPredicates();

        if (scope == CacheClearScope.SelfOnly)
            return;

        foreach (var child in (this as IExpressionNode)?.Children ?? [])
        {
            if (scope == CacheClearScope.SubtreeUntilNamed && !string.IsNullOrEmpty(child.Name))
                continue;
            child.ClearValueCache(scope, force);
        }
    }

    #region IfKnown accessors

    /// <summary>
    /// <see cref="IsSubAdditive"/> if already cached, without forcing the check.
    /// </summary>
    public bool? SubAdditiveIfKnown => KnownProperties.GetIfKnown(ref _isSubAdditive);

    /// <summary>
    /// <see cref="IsSuperAdditive"/> if already cached, without forcing the check.
    /// </summary>
    public bool? SuperAdditiveIfKnown => KnownProperties.GetIfKnown(ref _isSuperAdditive);

    /// <summary>
    /// <see cref="IsLeftContinuous"/> if already cached, without forcing the check.
    /// </summary>
    public bool? LeftContinuousIfKnown => KnownProperties.GetIfKnown(ref _isLeftContinuous);

    /// <summary>
    /// <see cref="IsRightContinuous"/> if already cached, without forcing the check.
    /// </summary>
    public bool? RightContinuousIfKnown => KnownProperties.GetIfKnown(ref _isRightContinuous);

    /// <summary>
    /// <see cref="IsNonNegative"/> if already cached, without forcing the check.
    /// </summary>
    public bool? NonNegativeIfKnown => KnownProperties.GetIfKnown(ref _isNonNegative);

    /// <summary>
    /// <see cref="IsNonDecreasing"/> if already cached, without forcing the check.
    /// </summary>
    public bool? NonDecreasingIfKnown => KnownProperties.GetIfKnown(ref _isNonDecreasing);

    /// <summary>
    /// <see cref="IsIncreasing"/> if already cached, without forcing the check.
    /// </summary>
    public bool? IncreasingIfKnown => KnownProperties.GetIfKnown(ref _isIncreasing);

    /// <summary>
    /// <see cref="IsConcave"/> if already cached, without forcing the check.
    /// </summary>
    public bool? ConcaveIfKnown => KnownProperties.GetIfKnown(ref _isConcave);

    /// <summary>
    /// <see cref="IsConvex"/> if already cached, without forcing the check.
    /// </summary>
    public bool? ConvexIfKnown => KnownProperties.GetIfKnown(ref _isConvex);

    /// <summary>
    /// <see cref="IsPassingThroughOrigin"/> if already cached, without forcing the check.
    /// </summary>
    public bool? PassingThroughOriginIfKnown => KnownProperties.GetIfKnown(ref _isPassingThroughOrigin);

    /// <summary>
    /// <see cref="IsUltimatelyFinite"/> if already cached, without forcing the check.
    /// </summary>
    public bool? UltimatelyFiniteIfKnown => KnownProperties.GetIfKnown(ref _isUltimatelyFinite);

    /// <summary>
    /// <see cref="IsPlain"/> if already cached, without forcing the check.
    /// </summary>
    public bool? PlainIfKnown => KnownProperties.GetIfKnown(ref _isPlain);

    /// <summary>
    /// <see cref="IsUltimatelyPlain"/> if already cached, without forcing the check.
    /// </summary>
    public bool? UltimatelyPlainIfKnown => KnownProperties.GetIfKnown(ref _isUltimatelyPlain);

    /// <summary>
    /// <see cref="IsUltimatelyAffine"/> if already cached, without forcing the check.
    /// </summary>
    public bool? UltimatelyAffineIfKnown => KnownProperties.GetIfKnown(ref _isUltimatelyAffine);

    /// <summary>
    /// <see cref="IsUltimatelyConstant"/> if already cached, without forcing the check.
    /// </summary>
    public bool? UltimatelyConstantIfKnown => KnownProperties.GetIfKnown(ref _isUltimatelyConstant);

    /// <summary>
    /// <see cref="IsWellDefined"/> if already cached, without forcing the check.
    /// </summary>
    public bool? WellDefinedIfKnown => KnownProperties.GetIfKnown(ref _isWellDefined);

    /// <summary>
    /// <see cref="IsNonIncreasing"/> if already cached, without forcing the check.
    /// </summary>
    public bool? NonIncreasingIfKnown => KnownProperties.GetIfKnown(ref _isNonIncreasing);

    /// <summary>
    /// <see cref="IsDecreasing"/> if already cached, without forcing the check.
    /// </summary>
    public bool? DecreasingIfKnown => KnownProperties.GetIfKnown(ref _isDecreasing);

    /// <summary>
    /// <see cref="IsNonPositive"/> if already cached, without forcing the check.
    /// </summary>
    public bool? NonPositiveIfKnown => KnownProperties.GetIfKnown(ref _isNonPositive);

    /// <summary>
    /// <see cref="IsPositive"/> if already cached, without forcing the check.
    /// </summary>
    public bool? PositiveIfKnown => KnownProperties.GetIfKnown(ref _isPositive);

    /// <summary>
    /// <see cref="IsNegative"/> if already cached, without forcing the check.
    /// </summary>
    public bool? NegativeIfKnown => KnownProperties.GetIfKnown(ref _isNegative);

    /// <summary>
    /// <see cref="IsConstant"/> if already cached, without forcing the check.
    /// </summary>
    public bool? ConstantIfKnown => KnownProperties.GetIfKnown(ref _isConstant);

    /// <summary>
    /// <see cref="IsAffine"/> if already cached, without forcing the check.
    /// </summary>
    public bool? AffineIfKnown => KnownProperties.GetIfKnown(ref _isAffine);

    /// <summary>
    /// <see cref="IsZero"/> if already cached, without forcing the check.
    /// </summary>
    public bool? ZeroIfKnown => KnownProperties.GetIfKnown(ref _isZero);

    #endregion IfKnown accessors

    /// <summary>
    /// Private cache field for <see cref="IsSubAdditive"/>.
    /// </summary>
    internal Lazy<bool>? _isSubAdditive;

    /// <summary>
    /// True if the curve is subadditive, i.e. $f(t+s) \le f(t) + f(s)$.
    /// See <see cref="Curve.IsSubAdditive"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsSubAdditiveVisitor"/> to determine whether the curve is subadditive without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsSubAdditive"/> on the resulting curve.
    /// </remarks>
    public bool IsSubAdditive
        => KnownProperties.Get(ref _isSubAdditive, this, static self =>
        {
            var visitor = new IsSubAdditiveVisitor();
            self.Accept(visitor);
            return visitor.IsSubAdditive;
        });

    /// <summary>
    /// Private cache field for <see cref="IsSuperAdditive"/>.
    /// </summary>
    internal Lazy<bool>? _isSuperAdditive;

    /// <summary>
    /// True if the curve is super-additive, i.e. $f(t+s) \ge f(t) + f(s)$.
    /// See <see cref="Curve.IsSuperAdditive"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsSuperAdditiveVisitor"/> to determine whether the curve is superadditive without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsSuperAdditive"/> on the resulting curve.
    /// </remarks>
    public bool IsSuperAdditive
        => KnownProperties.Get(ref _isSuperAdditive, this, static self =>
        {
            var visitor = new IsSuperAdditiveVisitor();
            self.Accept(visitor);
            return visitor.IsSuperAdditive;
        });

    /// <summary>
    /// Private cache field for <see cref="IsLeftContinuous"/>.
    /// </summary>
    internal Lazy<bool>? _isLeftContinuous;

    /// <summary>
    /// True if there is no left-discontinuity within the curve.
    /// See <see cref="Curve.IsLeftContinuous"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsLeftContinuousVisitor"/> to determine left-continuity without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsLeftContinuous"/> on the resulting curve.
    /// </remarks>
    public bool IsLeftContinuous
        => KnownProperties.Get(ref _isLeftContinuous, this, static self =>
        {
            var visitor = new IsLeftContinuousVisitor();
            self.Accept(visitor);
            return visitor.IsLeftContinuous;
        });

    /// <summary>
    /// Private cache field for <see cref="IsRightContinuous"/>.
    /// </summary>
    internal Lazy<bool>? _isRightContinuous;

    /// <summary>
    /// True if there is no right-discontinuity within the curve.
    /// See <see cref="Curve.IsRightContinuous"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsRightContinuousVisitor"/> to determine right-continuity without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsRightContinuous"/> on the resulting curve.
    /// </remarks>
    public bool IsRightContinuous
        => KnownProperties.Get(ref _isRightContinuous, this, static self =>
        {
            var visitor = new IsRightContinuousVisitor();
            self.Accept(visitor);
            return visitor.IsRightContinuous;
        });

    /// <summary>
    /// Private cache field for <see cref="IsNonNegative"/>.
    /// </summary>
    internal Lazy<bool>? _isNonNegative;

    /// <summary>
    /// True if the curve is non-negative, i.e. $f(t) \ge 0$ for any $t$.
    /// See <see cref="Curve.IsNonNegative"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsNonNegativeVisitor"/> to determine whether the curve is non-negative without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsNonNegative"/> on the resulting curve.
    /// </remarks>
    public bool IsNonNegative
        => KnownProperties.Get(ref _isNonNegative, this, static self =>
        {
            var visitor = new IsNonNegativeVisitor();
            self.Accept(visitor);
            return visitor.IsNonNegative;
        });

    /// <summary>
    /// Private cache field for <see cref="IsNonPositive"/>.
    /// </summary>
    internal Lazy<bool>? _isNonPositive;

    /// <summary>
    /// True if every defined value is non-positive.
    /// See <see cref="Curve.IsNonPositive"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsNonPositiveVisitor"/> to determine whether the curve is non-positive without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsNonPositive"/> on the resulting curve.
    /// </remarks>
    public bool IsNonPositive
        => KnownProperties.Get(ref _isNonPositive, this, static self =>
        {
            var visitor = new IsNonPositiveVisitor();
            self.Accept(visitor);
            return visitor.IsNonPositive;
        });

    /// <summary>
    /// Private cache field for <see cref="IsPositive"/>.
    /// </summary>
    internal Lazy<bool>? _isPositive;

    /// <summary>
    /// True if every defined value is strictly positive, including plus infinity.
    /// See <see cref="Curve.IsPositive"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsPositiveVisitor"/> to determine whether the curve is strictly positive without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsPositive"/> on the resulting curve.
    /// </remarks>
    public bool IsPositive
        => KnownProperties.Get(ref _isPositive, this, static self =>
        {
            var visitor = new IsPositiveVisitor();
            self.Accept(visitor);
            return visitor.IsPositive;
        });

    /// <summary>
    /// Private cache field for <see cref="IsNegative"/>.
    /// </summary>
    internal Lazy<bool>? _isNegative;

    /// <summary>
    /// True if every defined value is strictly negative, including minus infinity.
    /// See <see cref="Curve.IsNegative"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsNegativeVisitor"/> to determine whether the curve is strictly negative without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsNegative"/> on the resulting curve.
    /// </remarks>
    public bool IsNegative
        => KnownProperties.Get(ref _isNegative, this, static self =>
        {
            var visitor = new IsNegativeVisitor();
            self.Accept(visitor);
            return visitor.IsNegative;
        });

    /// <summary>
    /// Private cache field for <see cref="IsZero"/>.
    /// </summary>
    internal Lazy<bool>? _isZero;

    /// <summary>
    /// True if the curve described by the expression is zero, as <see cref="Curve.IsZero"/> defines it.
    /// This computes the expression's value.
    /// </summary>
    public bool IsZero
        => KnownProperties.Get(ref _isZero, this, static self => self.Value.IsZero);

    /// <summary>
    /// Private cache field for <see cref="IsNonDecreasing"/>.
    /// </summary>
    internal Lazy<bool>? _isNonDecreasing;

    /// <summary>
    /// True if for any $t > s$, $f(t) \ge f(s)$.
    /// See <see cref="Curve.IsNonDecreasing"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsNonDecreasingVisitor"/> to determine whether the curve is non-decreasing without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsNonDecreasing"/> on the resulting curve.
    /// </remarks>
    public bool IsNonDecreasing
        => KnownProperties.Get(ref _isNonDecreasing, this, static self =>
        {
            var visitor = new IsNonDecreasingVisitor();
            self.Accept(visitor);
            return visitor.IsNonDecreasing;
        });

    /// <summary>
    /// Private cache field for <see cref="IsIncreasing"/>.
    /// </summary>
    internal Lazy<bool>? _isIncreasing;

    /// <summary>
    /// True if for any $t > s$, $f(t) > f(s)$.
    /// See <see cref="Curve.IsIncreasing"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsIncreasingVisitor"/> to determine strict increase without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsIncreasing"/> on the resulting curve.
    /// </remarks>
    public bool IsIncreasing
        => KnownProperties.Get(ref _isIncreasing, this, static self =>
        {
            var visitor = new IsIncreasingVisitor();
            self.Accept(visitor);
            return visitor.IsIncreasing;
        });

    /// <summary>
    /// Private cache field for <see cref="IsNonIncreasing"/>.
    /// </summary>
    internal Lazy<bool>? _isNonIncreasing;

    /// <summary>
    /// True if the curve described by the expression is non-increasing, as <see cref="Curve.IsNonIncreasing"/> defines it.
    /// This computes the expression's value.
    /// </summary>
    public bool IsNonIncreasing
        => KnownProperties.Get(ref _isNonIncreasing, this, static self => self.Value.IsNonIncreasing);

    /// <summary>
    /// Private cache field for <see cref="IsDecreasing"/>.
    /// </summary>
    internal Lazy<bool>? _isDecreasing;

    /// <summary>
    /// True if the curve described by the expression is (strictly) decreasing, as <see cref="Curve.IsDecreasing"/> defines it.
    /// This computes the expression's value.
    /// </summary>
    public bool IsDecreasing
        => KnownProperties.Get(ref _isDecreasing, this, static self => self.Value.IsDecreasing);

    /// <summary>
    /// Private cache field for <see cref="IsConcave"/>.
    /// </summary>
    internal Lazy<bool>? _isConcave;

    /// <summary>
    /// Tests if the curve is concave,
    /// i.e. for any two points $(t, f(t))$ the straight line joining them is below $f$.
    /// See <see cref="Curve.IsConcave"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsConcaveVisitor"/> to determine concavity without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsConcave"/> on the resulting curve.
    /// </remarks>
    public bool IsConcave
        => KnownProperties.Get(ref _isConcave, this, static self =>
        {
            var visitor = new IsConcaveVisitor();
            self.Accept(visitor);
            return visitor.IsConcave;
        });

    /// <summary>
    /// Private cache field for <see cref="IsConvex"/>.
    /// </summary>
    internal Lazy<bool>? _isConvex;

    /// <summary>
    /// Tests if the curve is convex,
    /// i.e. for any two points $(t, f(t))$ the straight line joining them is above $f$.
    /// See <see cref="Curve.IsConvex"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsConvexVisitor"/> to determine convexity without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsConvex"/> on the resulting curve.
    /// </remarks>
    public bool IsConvex
        => KnownProperties.Get(ref _isConvex, this, static self =>
        {
            var visitor = new IsConvexVisitor();
            self.Accept(visitor);
            return visitor.IsConvex;
        });

    /// <summary>
    /// Private cache field for <see cref="IsPassingThroughOrigin"/>.
    /// </summary>
    internal Lazy<bool>? _isPassingThroughOrigin;

    /// <summary>
    /// True if $f(0) = 0$.
    /// See <see cref="Curve.IsPassingThroughOrigin"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsPassingThroughOriginVisitor"/> to determine whether the curve is passing through the origin without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsPassingThroughOrigin"/> on the resulting curve.
    /// </remarks>
    public bool IsPassingThroughOrigin
        => KnownProperties.Get(ref _isPassingThroughOrigin, this, static self =>
        {
            var visitor = new IsPassingThroughOriginVisitor();
            self.Accept(visitor);
            return visitor.IsPassingThroughOrigin;
        });

    /// <summary>
    /// Private cache field for <see cref="IsUltimatelyFinite"/>.
    /// </summary>
    internal Lazy<bool>? _isUltimatelyFinite;

    /// <summary>
    /// True if for all $t \ge$ <see cref="Curve.PseudoPeriodStart"/> the curve is finite.
    /// See <see cref="Curve.IsUltimatelyFinite"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsUltimatelyFiniteVisitor"/> to determine whether the curve is ultimately finite without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsUltimatelyFinite"/> on the resulting curve.
    /// </remarks>
    public bool IsUltimatelyFinite
        => KnownProperties.Get(ref _isUltimatelyFinite, this, static self =>
        {
            var visitor = new IsUltimatelyFiniteVisitor();
            self.Accept(visitor);
            return visitor.IsUltimatelyFinite;
        });

    /// <summary>
    /// Private cache field for <see cref="IsPlain"/>.
    /// </summary>
    internal Lazy<bool>? _isPlain;

    /// <summary>
    /// True if $f$ is plain, i.e., it is either always finite, always plus or minus infinite (without changing sign), or finite up to a $T$, then always plus or minus infinite (without changing sign), as defined in [BT08, Definition 1].
    /// See <see cref="Curve.IsPlain"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsPlainVisitor"/> to determine whether the curve is plain without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsPlain"/> on the resulting curve.
    /// </remarks>
    public bool IsPlain
        => KnownProperties.Get(ref _isPlain, this, static self =>
        {
            var visitor = new IsPlainVisitor();
            self.Accept(visitor);
            return visitor.IsPlain;
        });

    /// <summary>
    /// Private cache field for <see cref="IsUltimatelyPlain"/>.
    /// </summary>
    internal Lazy<bool>? _isUltimatelyPlain;

    /// <summary>
    /// True if for all $t >$ <see cref="Curve.PseudoPeriodStart"/> the curve is either always finite or always infinite with the same sign.
    /// See <see cref="Curve.IsUltimatelyPlain"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsUltimatelyPlainVisitor"/> to determine whether the curve is ultimately plain without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsUltimatelyPlain"/> on the resulting curve.
    /// </remarks>
    public bool IsUltimatelyPlain
        => KnownProperties.Get(ref _isUltimatelyPlain, this, static self =>
        {
            var visitor = new IsUltimatelyPlainVisitor();
            self.Accept(visitor);
            return visitor.IsUltimatelyPlain;
        });

    /// <summary>
    /// Private cache field for <see cref="IsUltimatelyAffine"/>.
    /// </summary>
    internal Lazy<bool>? _isUltimatelyAffine;

    /// <summary>
    /// True if for all $t \ge$ <see cref="Curve.PseudoPeriodStart"/> the curve is finite and affine.
    /// See <see cref="Curve.IsUltimatelyAffine"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsUltimatelyAffineVisitor"/> to determine whether the curve is ultimately affine without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsUltimatelyAffine"/> on the resulting curve.
    /// </remarks>
    public bool IsUltimatelyAffine
        => KnownProperties.Get(ref _isUltimatelyAffine, this, static self =>
        {
            var visitor = new IsUltimatelyAffineVisitor();
            self.Accept(visitor);
            return visitor.IsUltimatelyAffine;
        });

    /// <summary>
    /// Private cache field for <see cref="IsUltimatelyConstant"/>.
    /// </summary>
    internal Lazy<bool>? _isUltimatelyConstant;

    /// <summary>
    /// True if for $t \ge$ <see cref="Curve.PseudoPeriodStart"/> the curve has one finite constant value.
    /// See <see cref="Curve.IsUltimatelyConstant"/>.
    /// </summary>
    /// <remarks>
    /// Uses the rules described in <see cref="IsUltimatelyConstantVisitor"/> to determine whether the curve is ultimately constant without computing the expression when possible.
    /// Otherwise, computes the expression and checks <see cref="Curve.IsUltimatelyConstant"/> on the resulting curve.
    /// </remarks>
    public bool IsUltimatelyConstant
        => KnownProperties.Get(ref _isUltimatelyConstant, this, static self =>
        {
            var visitor = new IsUltimatelyConstantVisitor();
            self.Accept(visitor);
            return visitor.IsUltimatelyConstant;
        });

    /// <summary>
    /// Private cache field for <see cref="IsAffine"/>.
    /// </summary>
    internal Lazy<bool>? _isAffine;

    /// <summary>
    /// True if the curve described by the expression is affine, as <see cref="Curve.IsAffine"/> defines it.
    /// This computes the expression's value.
    /// </summary>
    public bool IsAffine
        => KnownProperties.Get(ref _isAffine, this, static self => self.Value.IsAffine);

    /// <summary>
    /// Private cache field for <see cref="IsConstant"/>.
    /// </summary>
    internal Lazy<bool>? _isConstant;

    /// <summary>
    /// True if the curve described by the expression is constant, as <see cref="Curve.IsConstant"/> defines it.
    /// This computes the expression's value.
    /// </summary>
    public bool IsConstant
        => KnownProperties.Get(ref _isConstant, this, static self => self.Value.IsConstant);

    /// <summary>
    /// Private cache field for <see cref="IsWellDefined"/>.
    /// </summary>
    internal Lazy<bool>? _isWellDefined;

    /// <summary>
    /// Class which describes NetCal expressions that evaluate to curves. The class aims at providing the main methods to
    /// build, manipulate and print network calculus expressions.
    /// </summary>
    /// <param name="expressionName">The name of the expression</param>
    /// <param name="settings">Optional settings for the operation.</param>
    protected CurveExpression(string expressionName = "", ExpressionSettings? settings = null)
    {
        Name = expressionName;
        Settings = settings;
    }

    /// <summary>
    /// True if the operation described by the expression is well-defined according to the definition
    /// in [BT08] Section 2.1.
    /// </summary>
    public bool IsWellDefined
        => KnownProperties.Get(ref _isWellDefined, this, static self =>
        {
            var visitor = new IsWellDefinedVisitor();
            self.Accept(visitor);
            return visitor.IsWellDefined;
        });

    /// <summary>
    /// True if the curve described by the expression has no discontinuity, i.e., it is both left- and right-continuous.
    /// </summary>
    /// <seealso cref="Curve.IsContinuous"/>
    public bool IsContinuous
        => IsLeftContinuous && IsRightContinuous;

    /// <summary>
    /// True if the curve described by the expression is subadditive with $f(0) = 0$.
    /// </summary>
    /// <seealso cref="Curve.IsRegularSubAdditive"/>
    public bool IsRegularSubAdditive
        => IsSubAdditive && IsPassingThroughOrigin;

    /// <summary>
    /// True if the curve described by the expression is super-additive with $f(0) = 0$.
    /// </summary>
    /// <seealso cref="Curve.IsRegularSuperAdditive"/>
    public bool IsRegularSuperAdditive
        => IsSuperAdditive && IsPassingThroughOrigin;

    /// <summary>
    /// True if the curve described by the expression is concave with $f(0) = 0$.
    /// </summary>
    /// <seealso cref="Curve.IsRegularConcave"/>
    public bool IsRegularConcave
        => IsConcave && IsPassingThroughOrigin;

    /// <summary>
    /// True if the curve described by the expression is convex with $f(0) = 0$.
    /// </summary>
    /// <seealso cref="Curve.IsRegularConvex"/>
    public bool IsRegularConvex
        => IsConvex && IsPassingThroughOrigin;

    #endregion Properties

    #region Constructors

    /// <summary>
    /// Copy constructor.
    /// </summary>
    /// <param name="other">The other value.</param>
    /// <remarks>
    /// Made explicit so that the `with` operator carries what the caller set, the name, the generation and the settings, and leaves behind the cache fields, which the new expression has to earn again.
    /// </remarks>
    public CurveExpression(CurveExpression other)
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
    public virtual bool Equals(CurveExpression? other)
        => other is not null;

    /// <inheritdoc />
    /// <remarks>
    /// Seeded by the concrete <see cref="Type"/>, so every expression's hash differs from the hash of the bare value it wraps, a <see cref="ConcreteCurveExpression"/> from its own <see cref="Curve"/> included.
    /// </remarks>
    public override int GetHashCode()
        => HashCode.Combine(-363510328, GetType());

    #endregion Equality

    #region Methods

    /// <summary>
    /// Adds the opposite operator to the expression.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Negate()"/>
    public CurveExpression Negate(string expressionName = "", ExpressionSettings? settings = null)
        => new NegateExpression(this, expressionName, settings);

    /// <summary>
    /// Implementation of the unary - operator as the negation of a <see cref="CurveExpression"/>.
    /// </summary>
    /// <param name="expression">The operand expression.</param>
    /// <seealso cref="Curve.operator -(Curve)"/>
    public static CurveExpression operator -(CurveExpression expression)
        => expression.Negate();

    /// <summary>
    /// Adds to the expression the operation to compute its non-negative version.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.ToNonNegative()"/>
    public CurveExpression ToNonNegative(string expressionName = "", ExpressionSettings? settings = null)
        => new ToNonNegativeExpression(this, expressionName, settings);

    /// <summary>
    /// Adds the floor operator to the expression, $\lfloor f(t) \rfloor$.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Floor()"/>
    public CurveExpression Floor(string expressionName = "", ExpressionSettings? settings = null)
        => new FloorExpression(this, expressionName, settings);

    /// <summary>
    /// Adds the ceiling operator to the expression, $\lceil f(t) \rceil$.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Ceil()"/>
    public CurveExpression Ceil(string expressionName = "", ExpressionSettings? settings = null)
        => new CeilExpression(this, expressionName, settings);

    /// <summary>
    /// Adds the sub-additive closure operator to the expression.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.SubAdditiveClosure(ComputationSettings)"/>
    public CurveExpression SubAdditiveClosure(string expressionName = "", ExpressionSettings? settings = null)
        => new SubAdditiveClosureExpression(this, expressionName, settings);

    /// <summary>
    /// Adds the super-additive closure operator to the expression.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.SuperAdditiveClosure(ComputationSettings)"/>
    public CurveExpression SuperAdditiveClosure(string expressionName = "", ExpressionSettings? settings = null)
        => new SuperAdditiveClosureExpression(this, expressionName, settings);

    /// <summary>
    /// Adds to the expression the operation to compute its upper non-decreasing version.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.ToUpperNonDecreasing(ComputationSettings)"/>
    public CurveExpression ToUpperNonDecreasing(string expressionName = "", ExpressionSettings? settings = null)
        => new ToUpperNonDecreasingExpression(this, expressionName, settings);

    /// <summary>
    /// Adds to the expression the operation to compute its lower non-decreasing version.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.ToLowerNonDecreasing(ComputationSettings)"/>
    public CurveExpression ToLowerNonDecreasing(string expressionName = "", ExpressionSettings? settings = null)
        => new ToLowerNonDecreasingExpression(this, expressionName, settings);

    /// <summary>
    /// Adds to the expression the operation to compute its upper non-increasing version.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.ToUpperNonIncreasing(ComputationSettings)"/>
    public CurveExpression ToUpperNonIncreasing(string expressionName = "", ExpressionSettings? settings = null)
        => new ToUpperNonIncreasingExpression(this, expressionName, settings);

    /// <summary>
    /// Adds to the expression the operation to compute its lower non-increasing version.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.ToLowerNonIncreasing(ComputationSettings)"/>
    public CurveExpression ToLowerNonIncreasing(string expressionName = "", ExpressionSettings? settings = null)
        => new ToLowerNonIncreasingExpression(this, expressionName, settings);

    /// <summary>
    /// Adds to the expression the operation to compute a left continuous version of it.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.ToLeftContinuous()"/>
    public CurveExpression ToLeftContinuous(string expressionName = "", ExpressionSettings? settings = null)
        => new ToLeftContinuousExpression(this, expressionName, settings);

    /// <summary>
    /// Adds to the expression the operation to compute a right continuous version of it.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.ToRightContinuous()"/>
    public CurveExpression ToRightContinuous(string expressionName = "", ExpressionSettings? settings = null)
        => new ToRightContinuousExpression(this, expressionName, settings);

    /// <summary>
    /// Adds to the expression an operation which enforces it to assume 0 at time 0.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.WithZeroOrigin()"/>
    public CurveExpression WithZeroOrigin(string expressionName = "", ExpressionSettings? settings = null)
        => new WithZeroOriginExpression(this, expressionName, settings);

    /// <summary>
    /// Adds to the expression an operation which enforces it to assume the given value at time 0.
    /// </summary>
    /// <param name="value">The value at the origin.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.WithOriginAt(Rational)"/>
    public CurveExpression WithOriginAt(Rational value, string expressionName = "",
        ExpressionSettings? settings = null)
        => new WithOriginAtExpression(this, value, expressionName, settings);

    /// <summary>
    /// Adds to the expression the operation to compute the lower pseudo-inverse function,
    /// $f^{-1}_\downarrow(x) = \inf \left\{ t : f(t) \ge x \right\} = \sup \left\{ t : f(t) &lt; x \right\}$.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.LowerPseudoInverse()"/>
    public CurveExpression LowerPseudoInverse(string expressionName = "", ExpressionSettings? settings = null)
        => new LowerPseudoInverseExpression(this, expressionName, settings);

    /// <summary>
    /// Adds to the expression the operation to compute the upper pseudo-inverse function,
    /// $f^{-1}_\uparrow(x) = \inf\{ t : f(t) > x \} = \sup\{ t : f(t) \le x \}$.
    /// </summary>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.UpperPseudoInverse()"/>
    public CurveExpression UpperPseudoInverse(string expressionName = "", ExpressionSettings? settings = null)
        => new UpperPseudoInverseExpression(this, expressionName, settings);

    #region Addition
    
    /// <summary>
    /// Creates a new expression composed of the addition between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Addition(Curve, ComputationSettings)"/>
    public CurveExpression Addition(CurveExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => CheckNAryExpressionTypes(typeof(AdditionExpression), this, operand) switch
        {
            1 => ((AdditionExpression)this).Append(operand, expressionName, settings),
            2 => ((AdditionExpression)operand).Append(this, expressionName, settings),
            _ => new AdditionExpression([this, operand], expressionName, settings)
        };

    /// <summary>
    /// Creates a new expression composed of the addition between the current expression and the curve (internally
    /// converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="curve">The operand curve.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Addition(Curve, ComputationSettings)"/>
    public CurveExpression Addition(Curve curve, [CallerArgumentExpression("curve")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        if (this is AdditionExpression e && string.IsNullOrEmpty(Name))
            return e.Append(new ConcreteCurveExpression(curve, name), expressionName, settings);
        return new AdditionExpression([this, new ConcreteCurveExpression(curve, name)], expressionName, settings);
    }

    /// <summary>
    /// Creates a new expression composed of the addition between the two expressions.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Addition(Curve, ComputationSettings)"/>
    public static CurveExpression Addition(CurveExpression left, CurveExpression right, string expressionName = "",
        ExpressionSettings? settings = null)
        => left.Addition(right, expressionName:expressionName, settings: settings);

    /// <summary>
    /// Creates a new expression composed of the addition between the expression <paramref name="left"/> and the curve
    /// <paramref name="right"/> (internally converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Addition(Curve, ComputationSettings)"/>
    public static CurveExpression Addition(CurveExpression left, Curve right, string expressionName = "",
        ExpressionSettings? settings = null)
        => left.Addition(right, expressionName:expressionName, settings: settings);

    /// <summary>
    /// Implementation of the + operator as the addition between <see cref="CurveExpression"/> objects.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Curve.operator +(Curve, Curve)"/>
    public static CurveExpression operator +(CurveExpression left, CurveExpression right)
        => Addition(left, right);

    /// <summary>
    /// Implementation of the + operator as the addition between <see cref="CurveExpression"/> objects.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Curve.operator +(Curve, Curve)"/>
    public static CurveExpression operator +(CurveExpression left, Curve right)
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
    /// <seealso cref="Curve.Subtraction(Curve, ComputationSettings)"/>
    public CurveExpression Subtraction(CurveExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new SubtractionExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the subtraction between the current expression and the curve (internally
    /// converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="curve">The operand curve.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Subtraction(Curve, ComputationSettings)"/>
    public CurveExpression Subtraction(Curve curve, [CallerArgumentExpression("curve")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
        => Subtraction(new ConcreteCurveExpression(curve, name), expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the subtraction between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="nonNegative">If true, replace negative values of the result with zero.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Subtraction(Curve, ComputationSettings)"/>
    [Obsolete("Subtraction with implicit handling of negative values is going to be removed in a later version.")]
    public CurveExpression Subtraction(CurveExpression operand, bool nonNegative, string expressionName = "",
        ExpressionSettings? settings = null)
        => new SubtractionExpression(this, operand, nonNegative, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the subtraction between the current expression and the curve (internally
    /// converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="curve">The operand curve.</param>
    /// <param name="nonNegative">If true, replace negative values of the result with zero.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Subtraction(Curve, ComputationSettings)"/>
    [Obsolete("Subtraction with implicit handling of negative values is going to be removed in a later version.")]
    public CurveExpression Subtraction(Curve curve, bool nonNegative, [CallerArgumentExpression("curve")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
        => Subtraction(new ConcreteCurveExpression(curve, name), nonNegative, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the subtraction between the two expressions.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Subtraction(Curve, ComputationSettings)"/>
    public static CurveExpression Subtraction(CurveExpression left, CurveExpression right, string expressionName = "",
        ExpressionSettings? settings = null)
        => left.Subtraction(right, expressionName:expressionName, settings: settings);

    /// <summary>
    /// Creates a new expression composed of the subtraction between the expression <paramref name="left"/> and the curve
    /// <paramref name="right"/> (internally converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Subtraction(Curve, ComputationSettings)"/>
    public static CurveExpression Subtraction(CurveExpression left, Curve right, string expressionName = "",
        ExpressionSettings? settings = null)
        => left.Subtraction(right, expressionName:expressionName, settings: settings);

    /// <summary>
    /// Implementation of the - operator as the subtraction between <see cref="CurveExpression"/> objects.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Curve.operator -(Curve, Curve)"/>
    public static CurveExpression operator -(CurveExpression left, CurveExpression right)
        => Subtraction(left, right);

    /// <summary>
    /// Implementation of the - operator as the subtraction between <see cref="CurveExpression"/> objects.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <seealso cref="Curve.operator -(Curve, Curve)"/>
    public static CurveExpression operator -(CurveExpression left, Curve right)
        => Subtraction(left, right);

    #endregion Subtraction
    
    #region Minimum 
    
    /// <summary>
    /// Creates a new expression composed of the minimum between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Minimum(Curve, ComputationSettings)"/>
    public CurveExpression Minimum(CurveExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => CheckNAryExpressionTypes(typeof(MinimumExpression), this, operand) switch
        {
            1 => ((MinimumExpression)this).Append(operand, expressionName, settings),
            2 => ((MinimumExpression)operand).Append(this, expressionName, settings),
            _ => new MinimumExpression([this, operand], expressionName, settings)
        };

    /// <summary>
    /// Creates a new expression composed of the minimum between the current expression and the curve (internally
    /// converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="curve">The operand curve.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Minimum(Curve, ComputationSettings)"/>
    public CurveExpression Minimum(Curve curve, [CallerArgumentExpression("curve")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        if (this is MinimumExpression e && string.IsNullOrEmpty(Name))
            return e.Append(new ConcreteCurveExpression(curve, name), expressionName, settings);
        return new MinimumExpression([this, new ConcreteCurveExpression(curve, name)], expressionName, settings);
    }

    #endregion Minimum
    
    #region Maximum
    
    /// <summary>
    /// Creates a new expression composed of the maximum between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Maximum(Curve, ComputationSettings)"/>
    public CurveExpression Maximum(CurveExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => CheckNAryExpressionTypes(typeof(MaximumExpression), this, operand) switch
        {
            1 => ((MaximumExpression)this).Append(operand, expressionName, settings),
            2 => ((MaximumExpression)operand).Append(this, expressionName, settings),
            _ => new MaximumExpression([this, operand], expressionName, settings),
        };

    /// <summary>
    /// Creates a new expression composed of the maximum between the current expression and the curve (internally
    /// converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="curve">The operand curve.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Maximum(Curve, ComputationSettings)"/>
    public CurveExpression Maximum(Curve curve, [CallerArgumentExpression("curve")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        if (this is MaximumExpression e && string.IsNullOrEmpty(Name))
            return e.Append(new ConcreteCurveExpression(curve, name, settings));
        return new MaximumExpression([this, new ConcreteCurveExpression(curve, name)], expressionName, settings);
    }
    
    #endregion Maximum
    
    #region Convolution

    /// <summary>
    /// Creates a new expression composed of the convolution between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Convolution(Curve, ComputationSettings)"/>
    public CurveExpression Convolution(CurveExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => CheckNAryExpressionTypes(typeof(ConvolutionExpression), this, operand) switch
        {
            1 => ((ConvolutionExpression)this).Append(operand, expressionName, settings),
            2 => ((ConvolutionExpression)operand).Append(this, expressionName, settings),
            _ => new ConvolutionExpression([this, operand], expressionName, settings),
        };

    /// <summary>
    /// Creates a new expression composed of the convolution between the current expression and the curve (internally
    /// converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="curve">The operand curve.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Convolution(Curve, ComputationSettings)"/>
    public CurveExpression Convolution(Curve curve, [CallerArgumentExpression("curve")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        if (this is ConvolutionExpression e && string.IsNullOrEmpty(Name))
            return e.Append(new ConcreteCurveExpression(curve, name), expressionName, settings);
        return new ConvolutionExpression([this, new ConcreteCurveExpression(curve, name)], expressionName, settings);
    }
    
    #endregion Convolution
    
    #region Deconvolution

    /// <summary>
    /// Creates a new expression composed of the deconvolution between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Deconvolution(Curve, ComputationSettings)"/>
    public CurveExpression Deconvolution(CurveExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new DeconvolutionExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the deconvolution between the current expression and the curve (internally
    /// converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="curve">The operand curve.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Deconvolution(Curve, ComputationSettings)"/>
    public CurveExpression Deconvolution(Curve curve, [CallerArgumentExpression("curve")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
        => Deconvolution(new ConcreteCurveExpression(curve, name), expressionName, settings);

    #endregion Deconvolution
    
    #region MaxPlusConvolution
    
    /// <summary>
    /// Creates a new expression composed of the max-plus convolution between the current expression and the one passed
    /// as argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.MaxPlusConvolution(Curve, ComputationSettings)"/>
    public CurveExpression MaxPlusConvolution(CurveExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => CheckNAryExpressionTypes(typeof(MaxPlusConvolutionExpression), this, operand) switch
        {
            1 => ((MaxPlusConvolutionExpression)this).Append(operand, expressionName, settings),
            2 => ((MaxPlusConvolutionExpression)operand).Append(this, expressionName, settings),
            _ => new MaxPlusConvolutionExpression([this, operand], expressionName, settings),
        };

    /// <summary>
    /// Creates a new expression composed of the max-plus convolution between the current expression and the curve (internally
    /// converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="curve">The operand curve.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.MaxPlusConvolution(Curve, ComputationSettings)"/>
    public CurveExpression MaxPlusConvolution(Curve curve, [CallerArgumentExpression("curve")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
    {
        if (this is MaxPlusConvolutionExpression e && string.IsNullOrEmpty(Name))
            return e.Append(new ConcreteCurveExpression(curve, name), expressionName, settings);
        return new MaxPlusConvolutionExpression([this, new ConcreteCurveExpression(curve, name)], expressionName,
            settings);
    }

    #endregion MaxPlusConvolution

    #region MaxPlusDeconvolution
    
    /// <summary>
    /// Creates a new expression composed of the max-plus deconvolution between the current expression and the one
    /// passed as argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.MaxPlusDeconvolution(Curve, ComputationSettings)"/>
    public CurveExpression MaxPlusDeconvolution(CurveExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new MaxPlusDeconvolutionExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the max-plus deconvolution between the current expression and the curve (internally
    /// converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="curve">The operand curve.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.MaxPlusDeconvolution(Curve, ComputationSettings)"/>
    public CurveExpression MaxPlusDeconvolution(Curve curve, [CallerArgumentExpression("curve")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
        => MaxPlusDeconvolution(new ConcreteCurveExpression(curve, name), expressionName, settings);
    
    #endregion MaxPlusDeconvolution

    #region Composition
    
    /// <summary>
    /// Creates a new expression composed of the composition between the current expression and the one passed as
    /// argument.
    /// </summary>
    /// <param name="operand">The operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Composition(Curve, ComputationSettings)"/>
    public CurveExpression Composition(CurveExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new CompositionExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the composition between the current expression and the curve (internally
    /// converted to <see cref="ConcreteCurveExpression"/>) passed as argument.
    /// </summary>
    /// <param name="curve">The operand curve.</param>
    /// <param name="name">The name to assign to the operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Composition(Curve, ComputationSettings)"/>
    public CurveExpression Composition(Curve curve, [CallerArgumentExpression("curve")] string name = "",
        string expressionName = "", ExpressionSettings? settings = null)
        => Composition(new ConcreteCurveExpression(curve, name), expressionName, settings);

    #endregion Composition
    
    #region DelayBy
    
    /// <summary>
    /// Creates a new expression that delays the current expression by the rational <paramref name="operand"/>,
    /// i.e., computing $f(t - T)$, with $T \ge 0$.
    /// </summary>
    /// <remarks>
    /// Computing the expression will throw an <see cref="ArgumentException"/> 
    /// if the delay argument turns out to be either negative or infinite.
    /// </remarks>
    /// <seealso cref="Curve.DelayBy"/>
    /// <seealso cref="ForwardBy(Unipi.Nancy.Expressions.RationalExpression,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <seealso cref="HorizontalShift(Unipi.Nancy.Expressions.RationalExpression,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <param name="operand">The amount of the delay.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    public CurveExpression DelayBy(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new DelayByExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression that delays the current expression by the rational <paramref name="delay"/>,
    /// i.e., computing $f(t - T)$, with $T \ge 0$.
    /// </summary>
    /// <remarks>
    /// Computing the expression will throw an <see cref="ArgumentException"/> 
    /// if the delay argument turns out to be either negative or infinite.
    /// </remarks>
    /// <seealso cref="Curve.DelayBy"/>
    /// <seealso cref="ForwardBy(Unipi.Nancy.Numerics.Rational,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <seealso cref="HorizontalShift(Unipi.Nancy.Numerics.Rational,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <param name="delay">The amount of the delay.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    public CurveExpression DelayBy(Rational delay, string expressionName = "", ExpressionSettings? settings = null)
        => DelayBy(new RationalNumberExpression(delay), expressionName, settings);

    #endregion DelayBy

    #region ForwardBy

    /// <summary>
    /// Creates a new expression that forwards the current expression by the rational <paramref name="operand"/>,
    /// i.e., computing $f(t + T)$, with $T \ge 0$. 
    /// </summary>
    /// <remarks>
    /// Computing the expression will throw an <see cref="ArgumentException"/> 
    /// if the time argument turns out to be either negative or infinite.
    /// </remarks>
    /// <seealso cref="Curve.ForwardBy"/>
    /// <seealso cref="DelayBy(Unipi.Nancy.Expressions.RationalExpression,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <seealso cref="HorizontalShift(Unipi.Nancy.Expressions.RationalExpression,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <param name="operand">The amount of the anticipation.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    public CurveExpression ForwardBy(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new ForwardByExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression that forwards the current expression by the rational <paramref name="time"/>,
    /// i.e., computing $f(t + T)$, with $T \ge 0$. 
    /// </summary>
    /// <remarks>
    /// Computing the expression will throw an <see cref="ArgumentException"/> 
    /// if the time argument turns out to be either negative or infinite.
    /// </remarks>
    /// <seealso cref="Curve.ForwardBy"/>
    /// <seealso cref="DelayBy(Unipi.Nancy.Numerics.Rational,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <seealso cref="HorizontalShift(Unipi.Nancy.Numerics.Rational,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <param name="time">The amount of the anticipation.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    public CurveExpression ForwardBy(Rational time, string expressionName = "", ExpressionSettings? settings = null)
        => ForwardBy(new RationalNumberExpression(time), expressionName, settings);

    #endregion ForwardBy
    
    #region HorizontalShift

    /// <summary>
    /// Creates a new expression that shifts the current expression by the rational <paramref name="operand"/>,
    /// i.e., computing $f(t - T)$. 
    /// </summary>
    /// <remarks>
    /// Computing the expression will throw an <see cref="ArgumentException"/> 
    /// if the shift argument turns out to be infinite.
    /// </remarks>
    /// <seealso cref="Curve.HorizontalShift"/>
    /// <seealso cref="DelayBy(Unipi.Nancy.Expressions.RationalExpression,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <seealso cref="ForwardBy(Unipi.Nancy.Expressions.RationalExpression,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <param name="operand">The amount of the shift.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    public CurveExpression HorizontalShift(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new HorizontalShiftExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression that shifts the current expression by the rational <paramref name="value"/>,
    /// i.e., computing $f(t - T)$. 
    /// </summary>
    /// <remarks>
    /// Computing the expression will throw an <see cref="ArgumentException"/> 
    /// if the shift argument turns out to be infinite.
    /// </remarks>
    /// <seealso cref="Curve.HorizontalShift"/>
    /// <seealso cref="DelayBy(Unipi.Nancy.Numerics.Rational,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <seealso cref="ForwardBy(Unipi.Nancy.Numerics.Rational,string,Unipi.Nancy.Expressions.ExpressionSettings?)"/>
    /// <param name="value">The amount of the shift.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    public CurveExpression HorizontalShift(Rational value, string expressionName = "", ExpressionSettings? settings = null)
        => HorizontalShift(new RationalNumberExpression(value), expressionName, settings);

    #endregion HorizontalShift
    
    #region VerticalShift

    /// <summary>
    /// Creates a new expression that shifts the current
    /// expression by the rational <paramref name="operand"/>, i.e., computing $f(t) + K$. 
    /// </summary>
    /// <remarks>
    /// The shift always moves the entire curve, including the point at the origin.
    /// </remarks>
    /// <param name="operand">The amount of the shift.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.VerticalShift(Rational, bool, ComputationSettings)"/>
    public CurveExpression VerticalShift(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new VerticalShiftExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression that shifts the current curve
    /// expression by the rational <paramref name="value"/>, i.e., computing $f(t) + K$.
    /// </summary>
    /// <remarks>
    /// The shift always moves the entire curve, including the point at the origin.
    /// </remarks>
    /// <param name="value">The amount of the shift.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.VerticalShift(Rational, bool, ComputationSettings)"/>
    public CurveExpression VerticalShift(Rational value, string expressionName = "", ExpressionSettings? settings = null)
        => VerticalShift(new RationalNumberExpression(value), expressionName, settings);

    #endregion VerticalShift
    
    #region Scale
    
    /// <summary>
    /// Creates a new expression composed of the operation to scale the curve corresponding to the current expression
    /// by the rational number described by the argument <paramref name="operand"/> of type
    /// <see cref="RationalExpression"/>. </summary>
    /// <param name="operand">The scaling factor.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Scale(Rational)"/>
    public CurveExpression Scale(RationalExpression operand, string expressionName = "",
        ExpressionSettings? settings = null)
        => new ScaleExpression(this, operand, expressionName, settings);

    /// <summary>
    /// Creates a new expression composed of the operation to scale the curve corresponding to the current expression
    /// by the rational number <paramref name="scaleFactor"/>.</summary>
    /// <param name="scaleFactor">The scaling factor.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    /// <seealso cref="Curve.Scale(Rational)"/>
    public CurveExpression Scale(Rational scaleFactor, string expressionName = "", ExpressionSettings? settings = null)
        => Scale(new RationalNumberExpression(scaleFactor), expressionName, settings);

    /// <summary>
    /// Implementation of the * operator to scale a curve expression by a rational number.
    /// Computes $g(t) = k \cdot f(t)$.
    /// </summary>
    /// <param name="curve">The operand curve expression.</param>
    /// <param name="scaleFactor">The scaling factor.</param>
    /// <seealso cref="Curve.operator *(Curve, Rational)"/>
    public static CurveExpression operator *(CurveExpression curve, Rational scaleFactor)
        => curve.Scale(scaleFactor);

    /// <summary>
    /// Implementation of the * operator to scale a curve expression by a rational number.
    /// Computes $g(t) = k \cdot f(t)$.
    /// </summary>
    /// <param name="scaleFactor">The scaling factor.</param>
    /// <param name="curve">The operand curve expression.</param>
    /// <seealso cref="Curve.operator *(Rational, Curve)"/>
    public static CurveExpression operator *(Rational scaleFactor, CurveExpression curve)
        => curve.Scale(scaleFactor);

    /// <summary>
    /// Implementation of the * operator to scale a curve expression by a rational expression.
    /// Computes $g(t) = k \cdot f(t)$.
    /// </summary>
    /// <param name="curve">The operand curve expression.</param>
    /// <param name="scaleFactor">The scaling factor.</param>
    /// <seealso cref="Curve.operator *(Curve, Rational)"/>
    public static CurveExpression operator *(CurveExpression curve, RationalExpression scaleFactor)
        => curve.Scale(scaleFactor);

    /// <summary>
    /// Implementation of the * operator to scale a curve expression by a rational expression.
    /// Computes $g(t) = k \cdot f(t)$.
    /// </summary>
    /// <param name="scaleFactor">The scaling factor.</param>
    /// <param name="curve">The operand curve expression.</param>
    /// <seealso cref="Curve.operator *(Rational, Curve)"/>
    public static CurveExpression operator *(RationalExpression scaleFactor, CurveExpression curve)
        => curve.Scale(scaleFactor);

    /// <summary>
    /// Implementation of the / operator to scale down a curve expression by a rational number.
    /// Computes $g(t) = f(t) / k$.
    /// </summary>
    /// <param name="curve">The operand curve expression.</param>
    /// <param name="scaleFactor">The scaling factor.</param>
    /// <seealso cref="Curve.operator /(Curve, Rational)"/>
    public static CurveExpression operator /(CurveExpression curve, Rational scaleFactor)
        => curve.Scale(1 / scaleFactor);

    /// <summary>
    /// Implementation of the / operator to scale down a curve expression by a rational expression.
    /// Computes $g(t) = f(t) / k$.
    /// </summary>
    /// <param name="curve">The operand curve expression.</param>
    /// <param name="scaleFactor">The scaling factor.</param>
    /// <seealso cref="Curve.operator /(Curve, Rational)"/>
    public static CurveExpression operator /(CurveExpression curve, RationalExpression scaleFactor)
        => curve.Scale(scaleFactor.Invert());

    #endregion Scale
    
    #region Sampling

    /// <summary>
    /// Creates a new expression that computes the value of the curve expression at <paramref name="time"/>.
    /// </summary>
    /// <param name="time">The time value.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="Curve.ValueAt(Rational, ComputationSettings)"/>
    public RationalExpression ValueAt(
        Rational time,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new ValueAtExpression(this, new RationalNumberExpression(time), expressionName, settings);
    
    /// <summary>
    /// Creates a new expression that computes the value of the curve expression at the time given by <paramref name="timeExpression"/>.
    /// </summary>
    /// <param name="timeExpression">The expression that provides the time value.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="Curve.ValueAt(Rational, ComputationSettings)"/>
    public RationalExpression ValueAt(
        RationalExpression timeExpression,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new ValueAtExpression(this, timeExpression, expressionName, settings);
    
    /// <summary>
    /// Creates a new expression that computes the left-limit value of the curve expression at <paramref name="time"/>.
    /// </summary>
    /// <param name="time">The time at which to compute the limit.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="Curve.LeftLimitAt(Rational)"/>
    public RationalExpression LeftLimitAt(
        Rational time,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new LeftLimitAtExpression(this, new RationalNumberExpression(time), expressionName, settings);
    
    /// <summary>
    /// Creates a new expression that computes the left-limit value of the curve expression at the time given by <paramref name="timeExpression"/>.
    /// </summary>
    /// <param name="timeExpression">The time at which to compute the limit.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="Curve.LeftLimitAt(Rational)"/>
    public RationalExpression LeftLimitAt(
        RationalExpression timeExpression,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new LeftLimitAtExpression(this, timeExpression, expressionName, settings);
    
    /// <summary>
    /// Creates a new expression that computes the right-limit value of the curve expression at <paramref name="time"/>.
    /// </summary>
    /// <param name="time">The time at which to compute the limit.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="Curve.RightLimitAt(Rational)"/>
    public RationalExpression RightLimitAt(
        Rational time,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new RightLimitAtExpression(this, new RationalNumberExpression(time), expressionName, settings);
    
    /// <summary>
    /// Creates a new expression that computes the right-limit value of the curve expression at the time given by <paramref name="timeExpression"/>.
    /// </summary>
    /// <param name="timeExpression">The time at which to compute the limit.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="Curve.RightLimitAt(Rational)"/>
    public RationalExpression RightLimitAt(
        RationalExpression timeExpression,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new RightLimitAtExpression(this, timeExpression, expressionName, settings);

    #endregion Sampling

    #region Predicates over an interval

    /// <summary>
    /// True if the curve described by the expression is non-negative over the given interval, as <see cref="Curve.IsNonNegativeOverInterval"/> defines it.
    /// The expression's completed predicate caches answer when they establish the property, as the curve's own do; otherwise this computes the expression's value and asks its curve.
    /// The answer is not cached.
    /// </summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval; if not specified, it is assumed $+\infty$.</param>
    /// <param name="isStartIncluded">If true, the interval is left-closed.</param>
    /// <param name="isEndIncluded">If true, the interval is right-closed.</param>
    /// <exception cref="ArgumentException">If an invalid interval is given.</exception>
    public bool IsNonNegativeOverInterval(
        Rational start,
        Rational? end = null,
        bool isStartIncluded = true,
        bool isEndIncluded = false)
    {
        if (start > end)
            throw new ArgumentException("Interval start cannot be after its end.");
        if (start < 0 || start == Rational.PlusInfinity)
            throw new ArgumentException($"Invalid start: {start}");
        var intervalEnd = end ?? Rational.PlusInfinity;
        if (start == intervalEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Interval endpoints, if equal, must be both inclusive.");

        if (NonNegativeIfKnown == true)
            return true;
        else
            return Compute().IsNonNegativeOverInterval(start, end, isStartIncluded, isEndIncluded);
    }

    /// <summary>
    /// True if the curve described by the expression is non-positive over the given interval, as <see cref="Curve.IsNonPositiveOverInterval"/> defines it.
    /// The expression's completed predicate caches answer when they establish the property, as the curve's own do; otherwise this computes the expression's value and asks its curve.
    /// The answer is not cached.
    /// </summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval; if not specified, it is assumed $+\infty$.</param>
    /// <param name="isStartIncluded">If true, the interval is left-closed.</param>
    /// <param name="isEndIncluded">If true, the interval is right-closed.</param>
    /// <exception cref="ArgumentException">If an invalid interval is given.</exception>
    public bool IsNonPositiveOverInterval(
        Rational start,
        Rational? end = null,
        bool isStartIncluded = true,
        bool isEndIncluded = false)
    {
        if (start > end)
            throw new ArgumentException("Interval start cannot be after its end.");
        if (start < 0 || start == Rational.PlusInfinity)
            throw new ArgumentException($"Invalid start: {start}");
        var intervalEnd = end ?? Rational.PlusInfinity;
        if (start == intervalEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Interval endpoints, if equal, must be both inclusive.");

        if (NonPositiveIfKnown == true)
            return true;
        else
            return Compute().IsNonPositiveOverInterval(start, end, isStartIncluded, isEndIncluded);
    }

    /// <summary>
    /// True if the curve described by the expression is strictly positive over the given interval, as <see cref="Curve.IsPositiveOverInterval"/> defines it.
    /// The expression's completed predicate caches answer when they establish the property, as the curve's own do; otherwise this computes the expression's value and asks its curve.
    /// The answer is not cached.
    /// </summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval; if not specified, it is assumed $+\infty$.</param>
    /// <param name="isStartIncluded">If true, the interval is left-closed.</param>
    /// <param name="isEndIncluded">If true, the interval is right-closed.</param>
    /// <exception cref="ArgumentException">If an invalid interval is given.</exception>
    public bool IsPositiveOverInterval(
        Rational start,
        Rational? end = null,
        bool isStartIncluded = true,
        bool isEndIncluded = false)
    {
        if (start > end)
            throw new ArgumentException("Interval start cannot be after its end.");
        if (start < 0 || start == Rational.PlusInfinity)
            throw new ArgumentException($"Invalid start: {start}");
        var intervalEnd = end ?? Rational.PlusInfinity;
        if (start == intervalEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Interval endpoints, if equal, must be both inclusive.");

        if (PositiveIfKnown == true)
            return true;
        else
            return Compute().IsPositiveOverInterval(start, end, isStartIncluded, isEndIncluded);
    }

    /// <summary>
    /// True if the curve described by the expression is strictly negative over the given interval, as <see cref="Curve.IsNegativeOverInterval"/> defines it.
    /// The expression's completed predicate caches answer when they establish the property, as the curve's own do; otherwise this computes the expression's value and asks its curve.
    /// The answer is not cached.
    /// </summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval; if not specified, it is assumed $+\infty$.</param>
    /// <param name="isStartIncluded">If true, the interval is left-closed.</param>
    /// <param name="isEndIncluded">If true, the interval is right-closed.</param>
    /// <exception cref="ArgumentException">If an invalid interval is given.</exception>
    public bool IsNegativeOverInterval(
        Rational start,
        Rational? end = null,
        bool isStartIncluded = true,
        bool isEndIncluded = false)
    {
        if (start > end)
            throw new ArgumentException("Interval start cannot be after its end.");
        if (start < 0 || start == Rational.PlusInfinity)
            throw new ArgumentException($"Invalid start: {start}");
        var intervalEnd = end ?? Rational.PlusInfinity;
        if (start == intervalEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Interval endpoints, if equal, must be both inclusive.");

        if (NegativeIfKnown == true)
            return true;
        else
            return Compute().IsNegativeOverInterval(start, end, isStartIncluded, isEndIncluded);
    }

    /// <summary>
    /// True if the curve described by the expression is non-decreasing over the given interval, as <see cref="Curve.IsNonDecreasingOverInterval"/> defines it.
    /// The expression's completed predicate caches answer when they establish the property, as the curve's own do; otherwise this computes the expression's value and asks its curve.
    /// The answer is not cached.
    /// </summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval; if not specified, it is assumed $+\infty$.</param>
    /// <param name="isStartIncluded">If true, the interval is left-closed.</param>
    /// <param name="isEndIncluded">If true, the interval is right-closed.</param>
    /// <exception cref="ArgumentException">If an invalid interval is given.</exception>
    public bool IsNonDecreasingOverInterval(
        Rational start,
        Rational? end = null,
        bool isStartIncluded = true,
        bool isEndIncluded = false)
    {
        var intervalEnd = end ?? Rational.PlusInfinity;
        if (!start.IsFinite || start < 0)
            throw new ArgumentException("The interval start must be finite and non-negative.", nameof(start));
        if (start > intervalEnd)
            throw new ArgumentException("The interval start cannot follow its end.", nameof(end));
        if (start == intervalEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Equal interval endpoints must both be included.");

        if (start == intervalEnd || NonDecreasingIfKnown == true)
            return true;
        else
            return Compute().IsNonDecreasingOverInterval(start, end, isStartIncluded, isEndIncluded);
    }

    /// <summary>
    /// True if the curve described by the expression is strictly increasing over the given interval, as <see cref="Curve.IsIncreasingOverInterval"/> defines it.
    /// The expression's completed predicate caches answer when they establish the property, as the curve's own do; otherwise this computes the expression's value and asks its curve.
    /// The answer is not cached.
    /// </summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval; if not specified, it is assumed $+\infty$.</param>
    /// <param name="isStartIncluded">If true, the interval is left-closed.</param>
    /// <param name="isEndIncluded">If true, the interval is right-closed.</param>
    /// <exception cref="ArgumentException">If an invalid interval is given.</exception>
    public bool IsIncreasingOverInterval(
        Rational start,
        Rational? end = null,
        bool isStartIncluded = true,
        bool isEndIncluded = false)
    {
        var intervalEnd = end ?? Rational.PlusInfinity;
        if (!start.IsFinite || start < 0)
            throw new ArgumentException("The interval start must be finite and non-negative.", nameof(start));
        if (start > intervalEnd)
            throw new ArgumentException("The interval start cannot follow its end.", nameof(end));
        if (start == intervalEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Equal interval endpoints must both be included.");

        if (start == intervalEnd || IncreasingIfKnown == true)
            return true;
        else
            return Compute().IsIncreasingOverInterval(start, end, isStartIncluded, isEndIncluded);
    }

    /// <summary>
    /// True if the curve described by the expression is non-increasing over the given interval, as <see cref="Curve.IsNonIncreasingOverInterval"/> defines it.
    /// The expression's completed predicate caches answer when they establish the property, as the curve's own do; otherwise this computes the expression's value and asks its curve.
    /// The answer is not cached.
    /// </summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval; if not specified, it is assumed $+\infty$.</param>
    /// <param name="isStartIncluded">If true, the interval is left-closed.</param>
    /// <param name="isEndIncluded">If true, the interval is right-closed.</param>
    /// <exception cref="ArgumentException">If an invalid interval is given.</exception>
    public bool IsNonIncreasingOverInterval(
        Rational start,
        Rational? end = null,
        bool isStartIncluded = true,
        bool isEndIncluded = false)
    {
        var intervalEnd = end ?? Rational.PlusInfinity;
        if (!start.IsFinite || start < 0)
            throw new ArgumentException("The interval start must be finite and non-negative.", nameof(start));
        if (start > intervalEnd)
            throw new ArgumentException("The interval start cannot follow its end.", nameof(end));
        if (start == intervalEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Equal interval endpoints must both be included.");

        if (start == intervalEnd || NonIncreasingIfKnown == true)
            return true;
        else
            return Compute().IsNonIncreasingOverInterval(start, end, isStartIncluded, isEndIncluded);
    }

    /// <summary>
    /// True if the curve described by the expression is strictly decreasing over the given interval, as <see cref="Curve.IsDecreasingOverInterval"/> defines it.
    /// The expression's completed predicate caches answer when they establish the property, as the curve's own do; otherwise this computes the expression's value and asks its curve.
    /// The answer is not cached.
    /// </summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval; if not specified, it is assumed $+\infty$.</param>
    /// <param name="isStartIncluded">If true, the interval is left-closed.</param>
    /// <param name="isEndIncluded">If true, the interval is right-closed.</param>
    /// <exception cref="ArgumentException">If an invalid interval is given.</exception>
    public bool IsDecreasingOverInterval(
        Rational start,
        Rational? end = null,
        bool isStartIncluded = true,
        bool isEndIncluded = false)
    {
        var intervalEnd = end ?? Rational.PlusInfinity;
        if (!start.IsFinite || start < 0)
            throw new ArgumentException("The interval start must be finite and non-negative.", nameof(start));
        if (start > intervalEnd)
            throw new ArgumentException("The interval start cannot follow its end.", nameof(end));
        if (start == intervalEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Equal interval endpoints must both be included.");

        if (start == intervalEnd || DecreasingIfKnown == true)
            return true;
        else
            return Compute().IsDecreasingOverInterval(start, end, isStartIncluded, isEndIncluded);
    }

    /// <summary>
    /// True if the curve described by the expression is continuous over the given interval, as <see cref="Curve.IsContinuousOverInterval"/> defines it.
    /// The expression's completed predicate caches answer when they establish the property, as the curve's own do; otherwise this computes the expression's value and asks its curve.
    /// The answer is not cached.
    /// </summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval; if not specified, it is assumed $+\infty$.</param>
    /// <param name="isStartIncluded">If true, the interval is left-closed.</param>
    /// <param name="isEndIncluded">If true, the interval is right-closed.</param>
    /// <exception cref="ArgumentException">If an invalid interval is given.</exception>
    public bool IsContinuousOverInterval(
        Rational start,
        Rational? end = null,
        bool isStartIncluded = true,
        bool isEndIncluded = false)
    {
        var intervalEnd = end ?? Rational.PlusInfinity;
        if (!start.IsFinite || start < 0)
            throw new ArgumentException("The interval start must be finite and non-negative.", nameof(start));
        if (start > intervalEnd)
            throw new ArgumentException("The interval start cannot follow its end.", nameof(end));
        if (start == intervalEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Equal interval endpoints must both be included.");

        if (start == intervalEnd || LeftContinuousIfKnown == true && RightContinuousIfKnown == true)
            return true;
        else
            return Compute().IsContinuousOverInterval(start, end, isStartIncluded, isEndIncluded);
    }

    /// <summary>
    /// True if the curve described by the expression is left-continuous over the given interval, as <see cref="Curve.IsLeftContinuousOverInterval"/> defines it.
    /// The expression's completed predicate caches answer when they establish the property, as the curve's own do; otherwise this computes the expression's value and asks its curve.
    /// The answer is not cached.
    /// </summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval; if not specified, it is assumed $+\infty$.</param>
    /// <param name="isStartIncluded">If true, the interval is left-closed.</param>
    /// <param name="isEndIncluded">If true, the interval is right-closed.</param>
    /// <exception cref="ArgumentException">If an invalid interval is given.</exception>
    public bool IsLeftContinuousOverInterval(
        Rational start,
        Rational? end = null,
        bool isStartIncluded = true,
        bool isEndIncluded = false)
    {
        var intervalEnd = end ?? Rational.PlusInfinity;
        if (!start.IsFinite || start < 0)
            throw new ArgumentException("The interval start must be finite and non-negative.", nameof(start));
        if (start > intervalEnd)
            throw new ArgumentException("The interval start cannot follow its end.", nameof(end));
        if (start == intervalEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Equal interval endpoints must both be included.");

        if (start == intervalEnd || LeftContinuousIfKnown == true)
            return true;
        else
            return Compute().IsLeftContinuousOverInterval(start, end, isStartIncluded, isEndIncluded);
    }

    /// <summary>
    /// True if the curve described by the expression is right-continuous over the given interval, as <see cref="Curve.IsRightContinuousOverInterval"/> defines it.
    /// The expression's completed predicate caches answer when they establish the property, as the curve's own do; otherwise this computes the expression's value and asks its curve.
    /// The answer is not cached.
    /// </summary>
    /// <param name="start">Start of the interval.</param>
    /// <param name="end">End of the interval; if not specified, it is assumed $+\infty$.</param>
    /// <param name="isStartIncluded">If true, the interval is left-closed.</param>
    /// <param name="isEndIncluded">If true, the interval is right-closed.</param>
    /// <exception cref="ArgumentException">If an invalid interval is given.</exception>
    public bool IsRightContinuousOverInterval(
        Rational start,
        Rational? end = null,
        bool isStartIncluded = true,
        bool isEndIncluded = false)
    {
        var intervalEnd = end ?? Rational.PlusInfinity;
        if (!start.IsFinite || start < 0)
            throw new ArgumentException("The interval start must be finite and non-negative.", nameof(start));
        if (start > intervalEnd)
            throw new ArgumentException("The interval start cannot follow its end.", nameof(end));
        if (start == intervalEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Equal interval endpoints must both be included.");

        if (start == intervalEnd || RightContinuousIfKnown == true)
            return true;
        else
            return Compute().IsRightContinuousOverInterval(start, end, isStartIncluded, isEndIncluded);
    }

    #endregion Predicates over an interval

    #region Extrema

    /// <summary>
    /// Creates a new expression that computes the supremum value attained by the curve expression, $\sup_{t \ge 0} f(t)$.
    /// </summary>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="MinPlusAlgebra.Curve.SupValue"/>
    public RationalExpression SupValue(string expressionName = "", ExpressionSettings? settings = null)
        => new SupValueExpression(this, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the infimum value attained by the curve expression, $\inf_{t \ge 0} f(t)$.
    /// </summary>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="MinPlusAlgebra.Curve.InfValue"/>
    public RationalExpression InfValue(string expressionName = "", ExpressionSettings? settings = null)
        => new InfValueExpression(this, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the maximum value attained by the curve expression.
    /// </summary>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// Computing the resulting expression throws an <see cref="InvalidOperationException"/> if the curve does not
    /// attain a maximum (i.e., its supremum is not attained by any point of the curve); use <see cref="SupValue"/>
    /// if the supremum is sufficient.
    /// </remarks>
    /// <seealso cref="MinPlusAlgebra.Curve.MaxValue"/>
    public RationalExpression MaxValue(string expressionName = "", ExpressionSettings? settings = null)
        => new MaxValueExpression(this, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the minimum value attained by the curve expression.
    /// </summary>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// Computing the resulting expression throws an <see cref="InvalidOperationException"/> if the curve does not
    /// attain a minimum (i.e., its infimum is not attained by any point of the curve); use <see cref="InfValue"/>
    /// if the infimum is sufficient.
    /// </remarks>
    /// <seealso cref="MinPlusAlgebra.Curve.MinValue"/>
    public RationalExpression MinValue(string expressionName = "", ExpressionSettings? settings = null)
        => new MinValueExpression(this, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the earliest boundary location of the supremum of the curve expression.
    /// </summary>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="MinPlusAlgebra.Curve.SupArg"/>
    public RationalExpression SupArg(
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new SupArgExpression(this, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the earliest boundary location of the infimum of the curve expression.
    /// </summary>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="MinPlusAlgebra.Curve.InfArg"/>
    public RationalExpression InfArg(
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new InfArgExpression(this, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes a time attaining the maximum of the curve expression.
    /// </summary>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// Computing the resulting expression throws an <see cref="InvalidOperationException"/> if the curve does not attain a maximum; use <see cref="SupArg"/> if the location of the supremum is sufficient.
    /// </remarks>
    /// <seealso cref="MinPlusAlgebra.Curve.MaxArg"/>
    public RationalExpression MaxArg(
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new MaxArgExpression(this, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes a time attaining the minimum of the curve expression.
    /// </summary>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// Computing the resulting expression throws an <see cref="InvalidOperationException"/> if the curve does not attain a minimum; use <see cref="InfArg"/> if the location of the infimum is sufficient.
    /// </remarks>
    /// <seealso cref="MinPlusAlgebra.Curve.MinArg"/>
    public RationalExpression MinArg(
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new MinArgExpression(this, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the supremum of the curve expression over an interval.
    /// </summary>
    /// <param name="interval">The interval over which the extremum is taken.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="MinPlusAlgebra.Curve.SupValueOverInterval"/>
    public RationalExpression SupValueOverInterval(
        Interval interval,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new SupValueOverIntervalExpression(this, interval, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the earliest boundary location of the supremum of the curve expression over an interval.
    /// </summary>
    /// <param name="interval">The interval over which the extremum is taken.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="MinPlusAlgebra.Curve.SupArgOverInterval"/>
    public RationalExpression SupArgOverInterval(
        Interval interval,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new SupArgOverIntervalExpression(this, interval, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the infimum of the curve expression over an interval.
    /// </summary>
    /// <param name="interval">The interval over which the extremum is taken.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="MinPlusAlgebra.Curve.InfValueOverInterval"/>
    public RationalExpression InfValueOverInterval(
        Interval interval,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new InfValueOverIntervalExpression(this, interval, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the earliest boundary location of the infimum of the curve expression over an interval.
    /// </summary>
    /// <param name="interval">The interval over which the extremum is taken.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <seealso cref="MinPlusAlgebra.Curve.InfArgOverInterval"/>
    public RationalExpression InfArgOverInterval(
        Interval interval,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new InfArgOverIntervalExpression(this, interval, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the maximum value of the curve expression over an interval.
    /// </summary>
    /// <param name="interval">The interval over which the extremum is taken.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// Computing the resulting expression throws an <see cref="InvalidOperationException"/> if the curve does not attain a maximum over the interval; use <see cref="SupValueOverInterval"/> if the supremum is sufficient.
    /// </remarks>
    /// <seealso cref="MinPlusAlgebra.Curve.MaxValueOverInterval"/>
    public RationalExpression MaxValueOverInterval(
        Interval interval,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new MaxValueOverIntervalExpression(this, interval, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes a time attaining the maximum of the curve expression over an interval.
    /// </summary>
    /// <param name="interval">The interval over which the extremum is taken.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// Computing the resulting expression throws an <see cref="InvalidOperationException"/> if the curve does not attain a maximum over the interval; use <see cref="SupArgOverInterval"/> if the location of the supremum is sufficient.
    /// </remarks>
    /// <seealso cref="MinPlusAlgebra.Curve.MaxArgOverInterval"/>
    public RationalExpression MaxArgOverInterval(
        Interval interval,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new MaxArgOverIntervalExpression(this, interval, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes the minimum value of the curve expression over an interval.
    /// </summary>
    /// <param name="interval">The interval over which the extremum is taken.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// Computing the resulting expression throws an <see cref="InvalidOperationException"/> if the curve does not attain a minimum over the interval; use <see cref="InfValueOverInterval"/> if the infimum is sufficient.
    /// </remarks>
    /// <seealso cref="MinPlusAlgebra.Curve.MinValueOverInterval"/>
    public RationalExpression MinValueOverInterval(
        Interval interval,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new MinValueOverIntervalExpression(this, interval, expressionName, settings);

    /// <summary>
    /// Creates a new expression that computes a time attaining the minimum of the curve expression over an interval.
    /// </summary>
    /// <param name="interval">The interval over which the extremum is taken.</param>
    /// <param name="expressionName">The name to assign to the expression.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// Computing the resulting expression throws an <see cref="InvalidOperationException"/> if the curve does not attain a minimum over the interval; use <see cref="InfArgOverInterval"/> if the location of the infimum is sufficient.
    /// </remarks>
    /// <seealso cref="MinPlusAlgebra.Curve.MinArgOverInterval"/>
    public RationalExpression MinArgOverInterval(
        Interval interval,
        string expressionName = "",
        ExpressionSettings? settings = null)
        => new MinArgOverIntervalExpression(this, interval, expressionName, settings);

    #endregion Extrema

    /// <inheritdoc />
    public Curve Compute(ExpressionSettings? settings = null)
        => (Volatile.Read(ref _value) ?? InitializeValueCache(settings)).Value;

    private Lazy<Curve> InitializeValueCache(ExpressionSettings? settings)
    {
        var candidate = new Lazy<Curve>(() =>
        {
            var evaluator = new CurveExpressionEvaluator(settings);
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
    /// New expression object (of type <see cref="CurveExpression"/>) with replaced sub-expressions.
    /// When the pattern matches nothing, this is the original expression, unchanged.
    /// Use <see cref="ReplaceByValueWithResult{T1}"/> to learn whether anything matched.
    /// </returns>
    public CurveExpression ReplaceByValue<T1>(
        IGenericExpression<T1> expressionPattern,
        IGenericExpression<T1> newExpressionToReplace,
        bool ignoreNotMatchedExpressions = false
    )
        => (CurveExpression)ReplaceByValueWithResult(expressionPattern, newExpressionToReplace, ignoreNotMatchedExpressions).Expression;

    IGenericExpression<Curve> IGenericExpression<Curve>.ReplaceByValue<T1>(
        IGenericExpression<T1> expressionPattern,
        IGenericExpression<T1> newExpressionToReplace,
        bool ignoreNotMatchedExpressions
    ) 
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
    /// New expression object (of type <see cref="CurveExpression"/>) with replaced sub-expression.
    /// A valid position is always replaced, so nothing is left unmatched; a position that does not fit the expression is rejected with an <see cref="ArgumentException"/>.
    /// </returns>
    public CurveExpression ReplaceByPosition<T1>(ExpressionPosition expressionPosition,
        IGenericExpression<T1> newExpressionToReplace)
        => (CurveExpression)ReplaceByPositionWithResult(expressionPosition, newExpressionToReplace).Expression;

    IGenericExpression<Curve> IGenericExpression<Curve>.ReplaceByPosition<T1>(ExpressionPosition expressionPosition,
        IGenericExpression<T1> newExpressionToReplace) => ReplaceByPosition(expressionPosition, newExpressionToReplace);

    /// <summary>
    /// Replaces the sub-expression at a certain position in the expression to which the method is applied.
    /// </summary>
    /// <param name="positionPath">Position of the expression to be replaced. The position is expressed as a path from
    /// the root of the expression by using a list of strings "Operand" for unary operators, "LeftOperand"/"RightOperand"
    /// for binary operators, the operand's index, from 0, for n-ary operators.</param>
    /// <param name="newExpressionToReplace">The new sub-expression.</param>
    /// <returns>New expression object (of type <see cref="CurveExpression"/>) with the replaced sub-expression.
    /// A valid position is always replaced; a position that does not fit the expression is rejected with an <see cref="ArgumentException"/>.
    /// </returns>
    [Obsolete("Use the overload taking an ExpressionPosition instead.")]
    public CurveExpression ReplaceByPosition<T1>(
        IEnumerable<string> positionPath,
        IGenericExpression<T1> newExpressionToReplace)
    {
        return (CurveExpression)ExpressionRewriter
            .ReplaceByPosition(this, new ExpressionPosition(positionPath).Steps, newExpressionToReplace)
            .Expression;
    }

    /// <summary>
    /// Replaces the sub-expression at a certain position in the expression to which the method is applied.
    /// </summary>
    /// <param name="expressionPosition">Position of the expression to be replaced.</param>
    /// <param name="newValueToReplace">The new value to replace the sub-expression.</param>
    /// <param name="name">The name of the new value.</param>
    /// <returns>New expression object (of type <see cref="CurveExpression"/>) with replaced sub-expression.</returns>
    /// <remarks>
    /// A <see cref="Curve"/> is hosted wherever a curve node is expected, which in this tree is every curve operand.
    /// A valid position is always replaced; a position that does not fit the expression is rejected with an <see cref="ArgumentException"/>.
    /// </remarks>
    public CurveExpression ReplaceByPosition(ExpressionPosition expressionPosition,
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
    /// <returns>New expression object (of type <see cref="CurveExpression"/>) with replaced sub-expression.</returns>
    /// <remarks>
    /// A <see cref="Rational"/> is hosted by the curve nodes that take a rational operand, such as <see cref="ScaleExpression"/>.
    /// A valid position is always replaced; a position that does not fit the expression is rejected with an <see cref="ArgumentException"/>.
    /// </remarks>
    public CurveExpression ReplaceByPosition(ExpressionPosition expressionPosition,
        Rational newValueToReplace,
        [CallerArgumentExpression("newValueToReplace")] string name = ""
    )
        => ReplaceByPosition(expressionPosition, newValueToReplace.ToExpression(name));

    IGenericExpression<Curve> IGenericExpression<Curve>.ReplaceByPosition<T1>(IEnumerable<string> positionPath,
        IGenericExpression<T1> newExpressionToReplace) => ReplaceByPosition(new ExpressionPosition(positionPath), newExpressionToReplace);

    #endregion Replace
    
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
    public CurveExpression ApplyEquivalence(Equivalence equivalence, CheckType checkType = CheckType.CheckLeftOnly)
        => (CurveExpression)ApplyEquivalenceWithResult(equivalence, checkType).Expression;

    IGenericExpression<Curve> IGenericExpression<Curve>.ApplyEquivalence(Equivalence equivalence, CheckType checkType)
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
    public CurveExpression ApplyEquivalenceByPosition(IEnumerable<string> positionPath, Equivalence equivalence,
        CheckType checkType = CheckType.CheckLeftOnly)
    {
        return (CurveExpression)ExpressionRewriter
            .ApplyEquivalenceByPosition(this, new ExpressionPosition(positionPath).Steps, equivalence, checkType)
            .Expression;
    }

    IGenericExpression<Curve> IGenericExpression<Curve>.ApplyEquivalenceByPosition(IEnumerable<string> positionPath,
        Equivalence equivalence,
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
    public CurveExpression ApplyEquivalenceByPosition(ExpressionPosition expressionPosition, Equivalence equivalence,
        CheckType checkType = CheckType.CheckLeftOnly)
        => (CurveExpression)ApplyEquivalenceByPositionWithResult(expressionPosition, equivalence, checkType).Expression;

    /// <inheritdoc />
    IGenericExpression<Curve> IGenericExpression<Curve>.ApplyEquivalenceByPosition(
        ExpressionPosition expressionPosition, Equivalence equivalence,
        CheckType checkType)
        => ApplyEquivalenceByPosition(expressionPosition, equivalence, checkType);

    /// <summary>
    /// Checks if two expressions are equivalent by computing their values
    /// </summary>
    /// <param name="other">The expression to compare with.</param>
    public bool Equivalent(IGenericExpression<Curve> other)
        => Curve.Equivalent(Compute(),
            other.Compute());
    
    /// <summary>
    /// Adds an equivalence to the static field <see cref="Equivalences"/>.
    /// </summary>
    /// <param name="type">The main type of operation (e.g., <see cref="ConvolutionExpression"/> in the equivalence
    /// $f \otimes f = f) involved in the equivalence.</param>
    /// <param name="equivalence">The equivalence to be added.</param>
    public static void AddEquivalence(Type type, Equivalence equivalence)
    {
        if (equivalence.LeftSideExpression.GetType() != type) return;
        Equivalences.TryAdd(type, []);
        Equivalences[type].Add(equivalence);
    }
    
    #endregion Equivalence
    
    #region Accept
    
    /// <inheritdoc />
    public void Accept(IExpressionVisitor<Curve> visitor)
        => Accept((ICurveExpressionVisitor) visitor);

    /// <inheritdoc />
    public abstract void Accept(ICurveExpressionVisitor visitor);
    
    /// <inheritdoc />
    public TResult Accept<TResult>(IExpressionVisitor<Curve, TResult> visitor)
        => Accept((ICurveExpressionVisitor<TResult>) visitor);

    /// <inheritdoc />
    public abstract TResult Accept<TResult>(ICurveExpressionVisitor<TResult> visitor);
    
    #endregion Accept
    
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
    private static int CheckNAryExpressionTypes(Type type, CurveExpression e1, CurveExpression e2)
    {
        if (e1.GetType() == type && string.IsNullOrEmpty(e1.Name))
            return 1;
        return e2.GetType() == type && string.IsNullOrEmpty(e2.Name) ? 2 : 0;
    }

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

    /// <summary>
    /// Returns a string that represents the current expression using the Unicode character set.
    /// </summary>
    public sealed override string ToString()
        => ToUnicodeString();
    
    /// <inheritdoc />
    public double Estimate()
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc />
    public ExpressionPosition RootPosition() => new();

    /// <summary>
    /// Changes the name of the expression.
    /// </summary>
    /// <param name="expressionName">The new name of the expression</param>
    /// <returns>
    /// The expression (new object of type <see cref="CurveExpression"/>) with the new name.
    /// </returns>
    /// <remarks>
    /// Renaming can be done using the with operator, but that will clear out the cache fields, causing re-computation of the expression.
    /// This method will instead copy over the cache fields.
    /// </remarks>
    public CurveExpression WithName(string expressionName)
    {
        var changeNameVisitor = new RenameCurveVisitor(expressionName);
        Accept(changeNameVisitor);

        return changeNameVisitor.Result;
    }

    /// <inheritdoc />
    IGenericExpression<Curve> IGenericExpression<Curve>.WithName(string expressionName) => WithName(expressionName);

    /// <returns>
    /// The expression (new object of type <see cref="CurveExpression"/>) with the new generation.
    /// </returns>
    /// <remarks>
    /// Same non-destructive, cache-preserving shape as <see cref="WithName"/>.
    /// </remarks>
    /// <param name="generation">The new generation of the expression.</param>
    public CurveExpression WithGeneration(int generation)
    {
        var changeGenerationVisitor = new RenameCurveVisitor(newGeneration: generation);
        Accept(changeGenerationVisitor);

        return changeGenerationVisitor.Result;
    }

    /// <inheritdoc />
    IGenericExpression<Curve> IGenericExpression<Curve>.WithGeneration(int generation) => WithGeneration(generation);

    /// <summary>
    /// Collapses this expression to a plain leaf wrapping its current <see cref="Value"/>.
    /// </summary>
    /// <remarks>
    /// Pure: this expression's own tree is untouched, and remains exactly as valid as before.
    /// </remarks>
    /// <param name="expressionName">The name of the expression, or null to keep its current name.</param>
    public ConcreteCurveExpression ToConcrete(string? expressionName = null)
        => new(Value, expressionName ?? Name, Settings);

    /// <summary>
    /// This operator returns true if the value of a curve expression is below or equal than the value of another one.
    /// </summary>
    /// <param name="expressionL">The left operand.</param>
    /// <param name="expressionR">The right operand.</param>
    /// <seealso cref="Curve.operator &lt;=(Curve, Curve)"/>
    public static bool operator <=(CurveExpression expressionL, CurveExpression expressionR)
        => expressionL.Compute() <= expressionR.Compute();

    /// <summary>
    /// This operator returns true if the value of a curve expression is greater or equal than the value of another one.
    /// </summary>
    /// <param name="expressionL">The left operand.</param>
    /// <param name="expressionR">The right operand.</param>
    /// <seealso cref="Curve.operator >=(Curve, Curve)"/>
    public static bool operator >=(CurveExpression expressionL, CurveExpression expressionR)
        => expressionL.Compute() >= expressionR.Compute();

    /// <summary>
    /// This operator returns true if the value of a curve expression is below or equal than the value of another one, and the two values are not equivalent.
    /// </summary>
    /// <param name="expressionL">The left operand.</param>
    /// <param name="expressionR">The right operand.</param>
    /// <seealso cref="Curve.operator &lt;(Curve, Curve)"/>
    public static bool operator <(CurveExpression expressionL, CurveExpression expressionR)
        => expressionL.Compute() < expressionR.Compute();

    /// <summary>
    /// This operator returns true if the value of a curve expression is greater or equal than the value of another one, and the two values are not equivalent.
    /// </summary>
    /// <param name="expressionL">The left operand.</param>
    /// <param name="expressionR">The right operand.</param>
    /// <seealso cref="Curve.operator >(Curve, Curve)"/>
    public static bool operator >(CurveExpression expressionL, CurveExpression expressionR)
        => expressionL.Compute() > expressionR.Compute();

    /// <summary>
    /// Creates a new expression that shifts the <see cref="CurveExpression"/>
    /// by <paramref name="rationalExpression"/>, i.e., computing $f(t) + K$.
    /// </summary>
    /// <param name="curveExpression">The curve expression.</param>
    /// <param name="rationalExpression">The rational expression.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// The shift always moves the entire curve, including the point at the origin.
    /// </remarks>
    /// <seealso cref="Curve.operator +(Curve, Rational)"/>
    public static CurveExpression operator +(CurveExpression curveExpression, RationalExpression rationalExpression)
        => curveExpression.VerticalShift(rationalExpression);
    
    /// <summary>
    /// Creates a new expression that shifts the <see cref="CurveExpression"/>
    /// by <paramref name="rational"/>, i.e., computing $f(t) + K$.
    /// </summary>
    /// <param name="curveExpression">The curve expression.</param>
    /// <param name="rational">The rational value.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// The shift always moves the entire curve, including the point at the origin.
    /// </remarks>
    /// <seealso cref="Curve.operator +(Curve, Rational)"/>
    public static CurveExpression operator +(CurveExpression curveExpression, Rational rational)
        => curveExpression.VerticalShift(rational);

    /// <summary>
    /// Creates a new expression that shifts the <see cref="CurveExpression"/>
    /// by <paramref name="rationalExpression"/>, i.e., computing $f(t) + K$.
    /// </summary>
    /// <param name="curveExpression">The curve expression.</param>
    /// <param name="rationalExpression">The rational expression.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// The shift always moves the entire curve, including the point at the origin.
    /// </remarks>
    /// <seealso cref="Curve.operator +(Rational, Curve)"/>
    public static CurveExpression operator +(RationalExpression rationalExpression, CurveExpression curveExpression)
        => curveExpression.VerticalShift(rationalExpression);
    
    /// <summary>
    /// Creates a new expression that shifts the <see cref="CurveExpression"/>
    /// by <paramref name="rational"/>, i.e., computing $f(t) + K$.
    /// </summary>
    /// <param name="curveExpression">The curve expression.</param>
    /// <param name="rational">The rational value.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// The shift always moves the entire curve, including the point at the origin.
    /// </remarks>
    /// <seealso cref="Curve.operator +(Rational, Curve)"/>
    public static CurveExpression operator +(Rational rational, CurveExpression curveExpression)
        => curveExpression.VerticalShift(rational);
    
    /// <summary>
    /// Creates a new expression that shifts the <see cref="CurveExpression"/>
    /// by <paramref name="rationalExpression"/>, i.e., computing $f(t) - K$.
    /// </summary>
    /// <param name="curveExpression">The curve expression.</param>
    /// <param name="rationalExpression">The rational expression.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// The shift always moves the entire curve, including the point at the origin.
    /// </remarks>
    /// <seealso cref="Curve.operator -(Curve, Rational)"/>
    public static CurveExpression operator -(CurveExpression curveExpression, RationalExpression rationalExpression)
        => curveExpression.VerticalShift(rationalExpression.Negate());
    
    /// <summary>
    /// Creates a new expression that shifts the <see cref="CurveExpression"/>
    /// by <paramref name="rational"/>, i.e., computing $f(t) - K$.
    /// </summary>
    /// <param name="curveExpression">The curve expression.</param>
    /// <param name="rational">The rational value.</param>
    /// <returns>The result.</returns>
    /// <remarks>
    /// The shift always moves the entire curve, including the point at the origin.
    /// </remarks>
    /// <seealso cref="Curve.operator -(Curve, Rational)"/>
    public static CurveExpression operator -(CurveExpression curveExpression, Rational rational)
        => curveExpression.VerticalShift(-rational);

    #endregion Methods

    #region Json Methods

    /// <inheritdoc />
    public string ToJson()
        => ExpressionNewtonsoftJsonConverter.ToJson(this);

    /// <summary>
    /// Deserializes a curve expression written by <see cref="ToJson"/>.
    /// </summary>
    /// <param name="json">The JSON document of the expression.</param>
    /// <param name="settings">The settings given to every expression read.</param>
    /// <returns>The expression.</returns>
    /// <remarks>
    /// A concrete curve read as <see cref="NetworkCalculus.SubAdditiveCurve"/> is tested to be sub-additive with $f(0) = 0$, which costs a convolution of the curve with itself.
    /// To skip the test, or to read references to named expressions, deserialize with an <see cref="ExpressionNewtonsoftJsonConverter"/> so configured.
    /// For documents deeper than 64 nested objects and arrays, register that converter with a larger <see cref="JsonSerializerSettings.MaxDepth"/>.
    /// </remarks>
    /// <exception cref="JsonSerializationException">The document is not a curve expression written by <see cref="ToJson"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// The document is null, or a concrete curve read as <see cref="NetworkCalculus.SubAdditiveCurve"/> is not sub-additive with $f(0) = 0$.
    /// </exception>
    public static CurveExpression FromJson(string json, ExpressionSettings? settings = null)
    {
        var expression = JsonConvert.DeserializeObject<CurveExpression>(json, new ExpressionNewtonsoftJsonConverter { Settings = settings });
        if (expression == null)
            throw new InvalidOperationException("Invalid JSON format.");
        return expression;
    }

    #endregion Json Methods
}
