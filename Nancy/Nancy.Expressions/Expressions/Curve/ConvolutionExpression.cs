using Unipi.Nancy.Expressions.Equivalences;
using Unipi.Nancy.Expressions.Visitors;
using Unipi.Nancy.MinPlusAlgebra;

namespace Unipi.Nancy.Expressions.Nodes;

/// <summary>
/// Class representing an expression whose root operation is the convolution (n-ary operation)
/// </summary>
[System.Text.Json.Serialization.JsonConverter(typeof(Json.ExpressionSystemJsonConverter))]
public record ConvolutionExpression : CurveNAryExpression
{
    /// <summary>
    /// Statically adds the set of well-known equivalences involving the convolution operation to the dictionary of the
    /// equivalences (<see cref="Equivalences"/>)
    /// </summary>
    static ConvolutionExpression()
    {
        AddEquivalence(typeof(ConvolutionExpression), new ConvolutionSubAdditiveWithDominance());
        AddEquivalence(typeof(ConvolutionExpression), new ConvSubAdditiveAsSelfConvMinimum());
        AddEquivalence(typeof(ConvolutionExpression), new ConvolutionDistributivityMin());
        AddEquivalence(typeof(ConvolutionExpression), new ConvAdditionByAConstant());
        AddEquivalence(typeof(ConvolutionExpression), new ConvAndSubadditiveClosure());
        AddEquivalence(typeof(ConvolutionExpression), new ConvolutionWithConcaveFunctions());
        AddEquivalence(typeof(ConvolutionExpression), new SelfConvolutionSubAdditive());
    }

    /// <summary>
    /// Creates a convolution expression
    /// </summary>
    /// <param name="operands">The operands (expressions) of the addition</param>
    /// <param name="expressionName">The name of the expression</param>
    /// <param name="settings">Settings for the expression definition and evaluation</param>
    public ConvolutionExpression(IReadOnlyCollection<IGenericExpression<Curve>> operands,
        string expressionName = "", ExpressionSettings? settings = null) : base(operands, expressionName, settings)
    {
    }

    /// <summary>
    /// Creates a convolution expression from a collection of curves
    /// </summary>
    /// <param name="curves">Collection of curves representing the operands of the addition</param>
    /// <param name="names">Collection of the names of the curves operands</param>
    /// <param name="expressionName">The name of the expression</param>
    /// <param name="settings">Settings for the expression definition and evaluation</param>
    /// <exception cref="ArgumentException">The number of names differs from the number of operands.</exception>
    public ConvolutionExpression(IReadOnlyCollection<Curve> curves,
        IReadOnlyCollection<string> names,
        string expressionName = "", ExpressionSettings? settings = null) : base(curves, names, expressionName, settings)
    {
    }

    /// <inheritdoc />
    public override void Accept(ICurveExpressionVisitor visitor)
        => visitor.Visit(this);

    /// <inheritdoc />
    public override TResult Accept<TResult>(ICurveExpressionVisitor<TResult> visitor)
        => visitor.Visit(this);
}