using System.Runtime.CompilerServices;
using Unipi.Nancy.Expressions.Visitors;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.Expressions.Nodes;

/// <summary>
/// Class describing an expression composed of a rational (<see cref="Rational"/>) number
/// </summary>
[System.Text.Json.Serialization.JsonConverter(typeof(Json.ExpressionSystemJsonConverter))]
public record RationalNumberExpression : RationalExpression, IExpressionLeaf
{
    /// <summary>
    /// Creates a rational number expression starting from a <see cref="Rational"/> object
    /// </summary>
    /// <param name="number">The rational number.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    public RationalNumberExpression(
        Rational number,
        [CallerArgumentExpression("number")] string expressionName = "", 
        ExpressionSettings? settings = null)
        : base(expressionName, settings)
    {
        _value = new Lazy<Rational>(number);
    }

    /// <summary>
    /// Copy constructor.
    /// </summary>
    /// <param name="other">The leaf to copy.</param>
    /// <remarks>
    /// Made explicit so that the `with` operator carries the number, which the leaf keeps in its value cache.
    /// </remarks>
    protected RationalNumberExpression(RationalNumberExpression other) : base(other)
    {
        _value = new Lazy<Rational>(other.Value);
    }

    /// <inheritdoc />
    public override void Accept(IRationalExpressionVisitor visitor)
        => visitor.Visit(this);

    /// <inheritdoc />
    public override TResult Accept<TResult>(IRationalExpressionVisitor<TResult> visitor)
        => visitor.Visit(this);

    /// <summary>
    /// Always <see langword="true"/>.
    /// </summary>
    /// <remarks>
    /// A leaf's <c>Value</c> is its only state, set once at construction and never recomputed, so clearing it would lose the value for good.
    /// </remarks>
    protected internal override bool ValueCacheIsCheap => true;

    /// <summary>
    /// True if <paramref name="other"/> wraps an equal <see cref="Rational"/>.
    /// </summary>
    public virtual bool Equals(RationalNumberExpression? other)
        => other is not null && base.Equals(other) && Value.Equals(other.Value);

    /// <inheritdoc />
    bool IExpressionLeaf.ValueMatches(IExpression other)
        => other is RationalNumberExpression number && Value.Equals(number.Value);

    /// <inheritdoc />
    /// <remarks>
    /// Does nothing: a <see cref="Rational"/> caches nothing.
    /// </remarks>
    void IExpressionLeaf.ResetValueCaches() { }

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(base.GetHashCode(), Value);
}