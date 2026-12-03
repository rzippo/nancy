using Unipi.Nancy.Expressions.Equivalences;
using Unipi.Nancy.Expressions.Visitors;
using Unipi.Nancy.MinPlusAlgebra;

namespace Unipi.Nancy.Expressions.Nodes;

/// <summary>
/// Class representing an expression whose root operation is the deconvolution
/// </summary>
[System.Text.Json.Serialization.JsonConverter(typeof(Json.ExpressionSystemJsonConverter))]
public record DeconvolutionExpression : CurveBinaryExpression<Curve, Curve>
{
    /// <summary>
    /// Statically adds the set of well-known equivalences involving the deconvolution operation to the dictionary of
    /// the equivalences (<see cref="Equivalences"/>)
    /// </summary>
    static DeconvolutionExpression()
    {
        AddEquivalence(typeof(DeconvolutionExpression), new DeconvolutionWithConvolution());
        AddEquivalence(typeof(DeconvolutionExpression), new DeconvolutionWeakCommutativity());
        AddEquivalence(typeof(DeconvolutionExpression), new DeconvDistributivityWithMax());
        AddEquivalence(typeof(DeconvolutionExpression), new DeconvDistributivityWithMin());
        AddEquivalence(typeof(DeconvolutionExpression), new DeconvAndSubAdditiveClosure());
        AddEquivalence(typeof(DeconvolutionExpression), new SelfDeconvolutionSubAdditive());
    }
    
    
    /// <summary>
    /// Creates a deconvolution expression
    /// </summary>
    /// <param name="curveL">The left operand curve.</param>
    /// <param name="nameL">The name to assign to the left operand.</param>
    /// <param name="curveR">The right operand curve.</param>
    /// <param name="nameR">The name to assign to the right operand.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    public DeconvolutionExpression(
        Curve curveL,
        string nameL,
        Curve curveR,
        string nameR,
        string expressionName = "",
        ExpressionSettings? settings = null) 
        : this(new ConcreteCurveExpression(curveL, nameL), new ConcreteCurveExpression(curveR, nameR), expressionName, settings)
    {
    }

    
    /// <summary>
    /// Creates a deconvolution expression
    /// </summary>
    /// <param name="curveL">The left operand curve.</param>
    /// <param name="nameL">The name to assign to the left operand.</param>
    /// <param name="rightOperand">The right operand expression.</param>
    /// <param name="expressionName">The name of the expression.</param>
    /// <param name="settings">Settings for the expression definition and evaluation.</param>
    public DeconvolutionExpression(
        Curve curveL,
        string nameL,
        CurveExpression rightOperand,
        string expressionName = "",
        ExpressionSettings? settings = null) 
        : this(new ConcreteCurveExpression(curveL, nameL), rightOperand, expressionName, settings)
    {
    }

    /// <summary>
    /// Creates a deconvolution expression
    /// </summary>
    /// <param name="LeftExpression">The left operand expression.</param>
    /// <param name="RightExpression">The right operand expression.</param>
    /// <param name="ExpressionName">The name of the expression.</param>
    /// <param name="Settings">Settings for the expression definition and evaluation.</param>
    public DeconvolutionExpression(
        CurveExpression LeftExpression,
        CurveExpression RightExpression,
        string ExpressionName = "",
        ExpressionSettings? Settings = null) 
        : base(LeftExpression, RightExpression, ExpressionName, Settings)
    {
    }

    /// <inheritdoc />
    public override void Accept(ICurveExpressionVisitor visitor)
        => visitor.Visit(this);

    /// <inheritdoc />
    public override TResult Accept<TResult>(ICurveExpressionVisitor<TResult> visitor)
        => visitor.Visit(this);
}