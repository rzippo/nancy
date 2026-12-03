using System;
using System.Runtime.CompilerServices;
using Unipi.Nancy.Expressions.Visitors;
using Unipi.Nancy.MinPlusAlgebra;

namespace Unipi.Nancy.Expressions.Nodes;

/// <summary>
/// Class describing an expression composed of a concrete curve.
/// </summary>
[System.Text.Json.Serialization.JsonConverter(typeof(Json.ExpressionSystemJsonConverter))]
public record ConcreteSequenceExpression : SequenceExpression, IExpressionLeaf
{
    /// <summary>
    /// Creates a concrete sequence expression with a default sequence.
    /// </summary>
    public ConcreteSequenceExpression() : this(Sequence.Zero(0, 1), "defaultSequence")
    {
    }

    /// <summary>
    /// Creates a concrete sequence expression starting from a <see cref="Sequence"/> object.
    /// </summary>
    /// <param name="sequence">The operand sequence.</param>
    /// <param name="name">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    public ConcreteSequenceExpression(Sequence sequence,
        [CallerArgumentExpression("sequence")] string name = "",
        ExpressionSettings? settings = null) : base(name, settings)
    {
        _value = new Lazy<Sequence>(sequence);
    }

    /// <summary>
    /// Copy constructor.
    /// </summary>
    /// <param name="other">The leaf to copy.</param>
    /// <remarks>
    /// Made explicit so that the `with` operator carries the sequence, which the leaf keeps in its value cache.
    /// </remarks>
    protected ConcreteSequenceExpression(ConcreteSequenceExpression other) : base(other)
    {
        _value = new Lazy<Sequence>(other.Value);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The cached value is the sequence this leaf wraps, not a computed result, so there is nothing to reclaim by clearing it.
    /// </remarks>
    protected internal override bool ValueCacheIsCheap => true;

    /// <inheritdoc />
    public override void Accept(ISequenceExpressionVisitor visitor)
        => visitor.Visit(this);

    /// <inheritdoc />
    public override TResult Accept<TResult>(ISequenceExpressionVisitor<TResult> visitor)
        => visitor.Visit(this);

    /// <summary>
    /// True if <paramref name="other"/> wraps the same sequence.
    /// </summary>
    /// <remarks>
    /// The sequence lives in the base's value cache, which equality otherwise ignores, so a leaf has to compare it itself.
    /// </remarks>
    public virtual bool Equals(ConcreteSequenceExpression? other)
        => other is not null && base.Equals(other) && Value.Equals(other.Value);

    /// <inheritdoc />
    bool IExpressionLeaf.ValueMatches(IExpression other)
        => other is ConcreteSequenceExpression sequence && Value.Equals(sequence.Value);

    /// <inheritdoc />
    void IExpressionLeaf.ResetValueCaches()
        => Value.ResetCachedProperties();

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(base.GetHashCode(), Value);
}
