namespace Unipi.Nancy.Expressions.Json;

/// <summary>
/// The messages of the exceptions of both expression converters, so that a document is rejected alike by both.
/// </summary>
internal static class ExpressionJsonMessages
{
    internal static string NotAnObject
        => "An expression must be a JSON object.";

    internal static string NoType
        => $"An expression needs a \"{ExpressionJsonTypes.TypeName}\".";

    internal static string UnknownType(string code)
        => $"Unknown expression type \"{code}\".";

    internal static string NoJsonType(IExpression expression)
        => $"No JSON type is defined for {expression.GetType().Name}.";

    internal static string Needs(string code, string field)
        => $"A \"{code}\" expression needs \"{field}\".";

    internal static string MustBeString(string field)
        => $"\"{field}\" must be a string.";

    internal static string MustBeInteger(string field)
        => $"\"{field}\" must be an integer.";

    internal static string OutsideInt32(string field)
        => $"\"{field}\" is outside the range of a 32-bit integer.";

    internal static string MustBeBoolean(string field)
        => $"\"{field}\" must be a boolean.";

    internal static string MustNotBeNull(string field)
        => $"\"{field}\" must not be null.";

    internal static string MustBeExpressionObject(string field)
        => $"\"{field}\" must be an expression object.";

    internal static string MustBeArray(string field)
        => $"\"{field}\" must be an array.";

    internal static string MustCompute(string field, string code, Type expected, IExpression read)
        => $"\"{field}\" of a \"{code}\" expression must compute a {expected.Name}, not {read.GetType().Name}.";

    internal static string ReferenceNeedsName
        => $"A reference needs a \"{ExpressionJsonTypes.NameName}\".";

    internal static string NoReferences(string name)
        => $"\"{name}\" is a reference, and no references were given to read it.";

    internal static string NoExpressionNamed(string name)
        => $"No expression is named \"{name}\".";

    internal static string Expected(Type expected, IExpression read)
        => $"Expected {expected.Name}, read {read.GetType().Name}.";
}
