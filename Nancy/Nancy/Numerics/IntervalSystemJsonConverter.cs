using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Unipi.Nancy.Numerics;

/// <summary>
/// Custom System.Text.Json JsonConverter for <see cref="Interval"/>.
/// </summary>
/// <remarks>
/// Writes the interval with its <c>type</c>.
/// Reads an interval through its constructor, and rejects an interval without its <c>type</c> or one of its four other fields, or naming another type.
/// Like the curve converters, it reads and writes the field names as they are, whatever the options.
/// </remarks>
internal class IntervalSystemJsonConverter : JsonConverter<Interval>
{
    /// <inheritdoc cref="JsonConverter{T}.Read"/>
    public override Interval Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Interval cannot be deserialized: JSON value is not an object.");

        var hasType = false;
        Rational? lower = null;
        Rational? upper = null;
        bool? isLowerIncluded = null;
        bool? isUpperIncluded = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString();
            reader.Read();
            switch (name)
            {
                case "type":
                    var type = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                    if (type != Interval.TypeCode)
                        throw new JsonException($"Interval cannot be deserialized: unexpected type '{type}'.");
                    hasType = true;
                    break;

                case "lower":
                    lower = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.Rational);
                    break;

                case "upper":
                    upper = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.Rational);
                    break;

                case "isLowerIncluded":
                    isLowerIncluded = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.Boolean);
                    break;

                case "isUpperIncluded":
                    isUpperIncluded = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.Boolean);
                    break;

                default:
                    reader.Skip();
                    break;
            }
        }

        if (!hasType)
            throw new JsonException("Interval cannot be deserialized: missing field 'type'.");
        if (lower == null)
            throw new JsonException("Interval cannot be deserialized: missing field 'lower'.");
        if (upper == null)
            throw new JsonException("Interval cannot be deserialized: missing field 'upper'.");
        if (isLowerIncluded == null)
            throw new JsonException("Interval cannot be deserialized: missing field 'isLowerIncluded'.");
        if (isUpperIncluded == null)
            throw new JsonException("Interval cannot be deserialized: missing field 'isUpperIncluded'.");
        return new Interval(lower.Value, upper.Value, isLowerIncluded.Value, isUpperIncluded.Value);
    }

    /// <inheritdoc cref="JsonConverter{T}.Write"/>
    public override void Write(
        Utf8JsonWriter writer,
        Interval value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("type", Interval.TypeCode);
        writer.WritePropertyName("lower");
        JsonSerializer.Serialize(writer, value.Lower, NancyJsonSerializerContext.Default.Rational);
        writer.WritePropertyName("upper");
        JsonSerializer.Serialize(writer, value.Upper, NancyJsonSerializerContext.Default.Rational);
        writer.WriteBoolean("isLowerIncluded", value.IsLowerIncluded);
        writer.WriteBoolean("isUpperIncluded", value.IsUpperIncluded);
        writer.WriteEndObject();
    }
}
