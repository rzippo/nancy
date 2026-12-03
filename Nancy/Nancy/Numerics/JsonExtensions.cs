using System;
using System.Globalization;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Unipi.Nancy.Numerics;

internal static class JsonExtensions
{
    /// <summary>
    /// The JSON token for <paramref name="value"/>: a number if it fits in a <see cref="long"/>, a string otherwise, as <see cref="BigIntegerSystemJsonConverter"/> writes it.
    /// </summary>
    public static JToken ToJsonInteger(BigInteger value)
        => value.GetBitLength() < 64
            ? new JValue((long)value)
            : new JValue(value.ToString(CultureInfo.InvariantCulture));

    /// <summary>
    /// The integer <paramref name="token"/> holds, as a JSON number or as a string of decimal digits.
    /// </summary>
    /// <param name="token">The token to read.</param>
    /// <param name="what">The name of the value, for the message of the exception.</param>
    /// <param name="typeName">The type being deserialized, for the message of the exception.</param>
    /// <exception cref="JsonSerializationException"><paramref name="token"/> holds anything else.</exception>
    public static BigInteger ToBigInteger(this JToken token, string what, string typeName)
    {
        if (token.Type == JTokenType.Integer)
            return token.ToObject<BigInteger>();
        if (token.Type == JTokenType.String
            && BigInteger.TryParse((string)token!, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        throw new JsonSerializationException($"{typeName} cannot be deserialized: {what} is not an integer.");
    }

    /// <inheritdoc cref="ToBigInteger"/>
    /// <exception cref="JsonSerializationException">
    /// <paramref name="token"/> holds anything else, or an integer outside the range of <see cref="long"/>.
    /// </exception>
    public static long ToInt64(this JToken token, string what, string typeName)
    {
        var value = token.ToBigInteger(what, typeName);
        if (value < long.MinValue || value > long.MaxValue)
            throw new JsonSerializationException($"{typeName} cannot be deserialized: {what} is outside the range of a 64-bit integer.");
        return (long)value;
    }

    /// <summary>
    /// The rational that <paramref name="token"/>, a JSON number with a fraction or an exponent, stands for.
    /// </summary>
    /// <remarks>
    /// Newtonsoft.Json parses such a number as a <see cref="double"/>, unless the reader is set to <see cref="FloatParseHandling.Decimal"/>.
    /// A <see cref="decimal"/> is converted exactly, as System.Text.Json converts the number;
    /// a <see cref="double"/> is converted through its shortest round-trippable decimal form, which equals the written number when it has at most 15 significant digits.
    /// </remarks>
    /// <param name="token">The token to read.</param>
    /// <param name="typeName">The type being deserialized, for the message of the exception.</param>
    /// <param name="fromDecimal">Constructs the rational from a <see cref="decimal"/>.</param>
    /// <param name="fromDouble">Constructs the rational from a <see cref="double"/>.</param>
    /// <exception cref="JsonSerializationException">
    /// The number is not finite as a <see cref="double"/>, or the rational type cannot represent it.
    /// </exception>
    public static T ToRational<T>(this JToken token, string typeName, Func<decimal, T> fromDecimal, Func<double, T> fromDouble)
    {
        try
        {
            switch (((JValue)token).Value)
            {
                case decimal d:
                    return fromDecimal(d);
                case double x when double.IsFinite(x):
                    return fromDouble(x);
                default:
                    throw new JsonSerializationException($"{typeName} cannot be deserialized: {token} is not a finite number.");
            }
        }
        catch (OverflowException e)
        {
            throw new JsonSerializationException($"{typeName} cannot be deserialized: {token} cannot be represented exactly.", e);
        }
    }

    /// <summary>
    /// Checks that the <c>type</c> field of <paramref name="token"/> is the string <paramref name="typeCode"/>.
    /// </summary>
    /// <exception cref="JsonSerializationException">The field is missing, or holds anything else.</exception>
    public static void RequireType(this JToken token, string typeCode, string typeName)
    {
        var type = token["type"];
        if (type is null)
            throw new JsonSerializationException($"{typeName} cannot be deserialized: missing field 'type'.");
        if (type.Type != JTokenType.String || (string)type! != typeCode)
            throw new JsonSerializationException($"{typeName} cannot be deserialized: unexpected type {type.ToString(Formatting.None)}.");
    }

    /// <summary>
    /// The token for <paramref name="field"/> within <paramref name="token"/>.
    /// </summary>
    /// <exception cref="JsonSerializationException">
    /// <paramref name="field"/> is missing from <paramref name="token"/>, or is JSON <see langword="null"/>.
    /// </exception>
    public static JToken RequireNonNull(this JToken token, string field, string typeName)
    {
        var value = token[field];
        if (value is null || value.Type == JTokenType.Null)
            throw new JsonSerializationException($"{typeName} cannot be deserialized: {field} cannot be null.");
        return value;
    }

    /// <summary>
    /// The value of <paramref name="field"/> within <paramref name="token"/>, deserialized as <typeparamref name="T"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="JToken.ToObject{T}()"/> returns <c>T?</c> for every <typeparamref name="T"/>, so deserializing at the call site leaves a reference-typed result nullable there.
    /// Deserializing here keeps it non-nullable, and the one case a call site could not have ruled out is answered once, below.
    /// </remarks>
    /// <exception cref="JsonSerializationException">
    /// <paramref name="field"/> is missing from <paramref name="token"/>, is JSON <see langword="null"/>,
    /// or does not deserialize to a <typeparamref name="T"/>.
    /// </exception>
    public static T RequireNonNull<T>(this JToken token, string field, string typeName, JsonSerializer? serializer = null)
    {
        var value = token.RequireNonNull(field, typeName);
        var deserialized = serializer is null ? value.ToObject<T>() : value.ToObject<T>(serializer);
        if (deserialized is null)
            throw new JsonSerializationException(
                $"{typeName} cannot be deserialized: {field} is not a {typeof(T).Name}.");
        return deserialized;
    }
}
