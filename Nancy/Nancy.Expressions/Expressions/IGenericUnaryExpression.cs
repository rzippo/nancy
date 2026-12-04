namespace Unipi.Nancy.Expressions;

/// <summary>
/// Interface with members and functions which allow to define a unary expression, i.e. an expression whose root node
/// corresponds to an operation that involves only one operand.
/// </summary>
/// <typeparam name="T">Operand type</typeparam>
/// <typeparam name="TResult">Result type</typeparam>
[System.Text.Json.Serialization.JsonConverter(typeof(Json.ExpressionSystemJsonConverter))]
public interface IGenericUnaryExpression<out T, out TResult> : IGenericExpression<TResult> 
{
    /// <inheritdoc />
    IReadOnlyList<IExpression> IExpression.Children => [Operand];

    /// <summary>
    /// The single operand of the operator.
    /// </summary>
    public IGenericExpression<T> Operand { get; }

    /// <inheritdoc cref="Operand"/>
    [Obsolete("Renamed to Operand.")]
    public IGenericExpression<T> Expression => Operand;
}