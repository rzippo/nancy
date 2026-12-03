using System;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Unipi.Nancy.Numerics;

/// <exclude />
/// <summary>
/// Custom System.Text.Json JsonConverter for <see cref="BigInteger"/>.
/// </summary>
public class BigIntegerSystemJsonConverter : JsonConverter<BigInteger>
{
    /// <summary>
    /// Reads the integer the current token holds, as a JSON number or as a string of decimal digits with an optional sign.
    /// </summary>
    /// <returns>
    /// <see langword="false"/> if the token holds anything else, such as a number with a fraction or an exponent.
    /// </returns>
    internal static bool TryReadInteger(ref Utf8JsonReader reader, out BigInteger value)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
            {
                if (reader.TryGetInt64(out long l))
                {
                    value = l;
                    return true;
                }
                using var document = JsonDocument.ParseValue(ref reader);
                return BigInteger.TryParse(document.RootElement.GetRawText(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
            }

            case JsonTokenType.String:
                return BigInteger.TryParse(reader.GetString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

            default:
                value = default;
                return false;
        }
    }

    /// <inheritdoc cref="JsonConverter{T}.Read"/>
    public override BigInteger Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (TryReadInteger(ref reader, out var value))
            return value;
        throw new JsonException($"Could not parse an integer from a JSON {reader.TokenType}.");
    }

    /// <inheritdoc cref="JsonConverter{T}.Write"/>
    public override void Write(
        Utf8JsonWriter writer,
        BigInteger value,
        JsonSerializerOptions options)
    {
        if(value.GetBitLength() < 64)
            writer.WriteNumberValue((long) value);
        else
            writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));
    }
}
