using System;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Unipi.Nancy.Numerics;

/// <exclude />
/// <summary>
/// Custom System.Text.Json JsonConverter for <see cref="Rational"/>.
/// </summary>
public class RationalSystemJsonConverter : JsonConverter<Rational>
{
    // ugly hack...
    #if BIG_RATIONAL
        /// <summary>
        /// Proxy record for the serialization of <see cref="Rational"/>.
        /// </summary>
        public record PlainRational(
            [property: JsonRequired]
            [property: JsonConverter(typeof(BigIntegerSystemJsonConverter))]
            BigInteger num, 
            [property: JsonRequired]
            [property: JsonConverter(typeof(BigIntegerSystemJsonConverter))]
            BigInteger den
        );
    #else
        /// <summary>
        /// Proxy record for the serialization of <see cref="Rational"/>.
        /// </summary>
        public record PlainRational([property: JsonRequired] long num, [property: JsonRequired] long den);
    #endif

    /// <inheritdoc cref="JsonConverter{T}.Read"/>
    public override Rational Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
            {
                #if BIG_RATIONAL
                if (BigIntegerSystemJsonConverter.TryReadInteger(ref reader, out BigInteger bi))
                {
                    return new Rational(bi);
                }
                #else
                if (reader.TryGetInt64(out long l))
                {
                    return new Rational(l);
                }
                #endif
                else if (reader.TryGetDecimal(out decimal d))
                {
                    try
                    {
                        return (Rational)d;
                    }
                    catch (OverflowException e)
                    {
                        throw new JsonException($"Could not parse Rational from: {d}", e);
                    }
                }
                else
                    throw new JsonException($"Could not parse Rational from: {Encoding.UTF8.GetString(reader.ValueSpan)}");
            }

            #if BIG_RATIONAL
            case JsonTokenType.String:
            {
                if (BigIntegerSystemJsonConverter.TryReadInteger(ref reader, out BigInteger bi))
                {
                    return new Rational(bi);
                }
                else
                    throw new JsonException($"Could not parse Rational from: {reader.GetString()}");
            }
            #endif

            default:
            {
                var plain = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.PlainRational);
                if (plain == null)
                    throw new JsonException("Rational cannot be deserialized: JSON value is null.");
                return new Rational(plain.num, plain.den);
            }
        }
    }

    /// <inheritdoc cref="JsonConverter{T}.Write"/>
    public override void Write(
        Utf8JsonWriter writer,
        Rational value,
        JsonSerializerOptions options)
    {
        if (value.Denominator == 1)
        {
            #if BIG_RATIONAL
            new BigIntegerSystemJsonConverter().Write(writer, value.Numerator, options);
            #else
            writer.WriteNumberValue(value.Numerator);
            #endif
        }
        else
        {
            var plain = new PlainRational(value.Numerator, value.Denominator);
            JsonSerializer.Serialize(writer, plain, NancyJsonSerializerContext.Default.PlainRational);
        }
    }
}