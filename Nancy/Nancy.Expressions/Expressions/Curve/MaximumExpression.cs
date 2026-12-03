using Unipi.Nancy.Expressions.Visitors;
using Unipi.Nancy.MinPlusAlgebra;

namespace Unipi.Nancy.Expressions.Nodes;

/// <summary>
/// Class representing an expression whose root operation is the maximum (n-ary operation)
/// </summary>
[System.Text.Json.Serialization.JsonConverter(typeof(Json.ExpressionSystemJsonConverter))]
public record MaximumExpression : CurveNAryExpression
{
    /// <summary>
    /// Creates a maximum expression
    /// </summary>
    /// <param name="operands">The operands (expressions) of the addition</param>
    /// <param name="expressionName">The name of the expression</param>
    /// <param name="settings">Settings for the expression definition and evaluation</param>
    public MaximumExpression(
        IReadOnlyCollection<IGenericExpression<Curve>> operands,
        string expressionName = "",
        ExpressionSettings? settings = null)
        : base(operands, expressionName, settings)
    {
    }

    /// <summary>
    /// Creates a maximum expression from a collection of curves
    /// </summary>
    /// <param name="curves">Collection of curves representing the operands of the addition</param>
    /// <param name="names">Collection of the names of the curves operands</param>
    /// <param name="expressionName">The name of the expression</param>
    /// <param name="settings">Settings for the expression definition and evaluation</param>
    /// <exception cref="ArgumentException">The number of names differs from the number of operands.</exception>
    public MaximumExpression(
        IReadOnlyCollection<Curve> curves,
        IReadOnlyCollection<string> names,
        string expressionName = "",
        ExpressionSettings? settings = null)
        : base(curves, names, expressionName, settings)
    {
    }

    /// <inheritdoc />
    public override void Accept(ICurveExpressionVisitor visitor)
        => visitor.Visit(this);

    /// <inheritdoc />
    public override TResult Accept<TResult>(ICurveExpressionVisitor<TResult> visitor)
        => visitor.Visit(this);
}