using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.MinPlusAlgebra.Json;

/// <summary>
/// Custom System.Text.Json JsonConverter for <see cref="Segment"/>.
/// </summary>
/// <remarks>
/// Writes the segment with its <c>type</c>, whether it is declared as a <see cref="Segment"/> or as an <see cref="Element"/>.
/// Reads a segment through its constructor, and rejects a segment without its <c>type</c> or one of its four other fields, or naming another type.
/// Like the curve converters, it reads and writes the field names as they are, whatever the options.
/// </remarks>
internal class SegmentSystemJsonConverter : JsonConverter<Segment>
{
    /// <inheritdoc cref="JsonConverter{T}.Read"/>
    public override Segment Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Segment cannot be deserialized: JSON value is not an object.");

        var hasType = false;
        Rational? startTime = null;
        Rational? endTime = null;
        Rational? rightLimitAtStartTime = null;
        Rational? slope = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString();
            reader.Read();
            switch (name)
            {
                case "type":
                    var type = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                    if (type != Segment.TypeCode)
                        throw new JsonException($"Segment cannot be deserialized: unexpected type '{type}'.");
                    hasType = true;
                    break;

                case "startTime":
                    startTime = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.Rational);
                    break;

                case "endTime":
                    endTime = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.Rational);
                    break;

                case "rightLimitAtStartTime":
                    rightLimitAtStartTime = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.Rational);
                    break;

                case "slope":
                    slope = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.Rational);
                    break;

                default:
                    reader.Skip();
                    break;
            }
        }

        if (!hasType)
            throw new JsonException("Segment cannot be deserialized: missing field 'type'.");
        if (startTime == null)
            throw new JsonException("Segment cannot be deserialized: missing field 'startTime'.");
        if (endTime == null)
            throw new JsonException("Segment cannot be deserialized: missing field 'endTime'.");
        if (rightLimitAtStartTime == null)
            throw new JsonException("Segment cannot be deserialized: missing field 'rightLimitAtStartTime'.");
        if (slope == null)
            throw new JsonException("Segment cannot be deserialized: missing field 'slope'.");
        return new Segment(startTime.Value, endTime.Value, rightLimitAtStartTime.Value, slope.Value);
    }

    /// <inheritdoc cref="JsonConverter{T}.Write"/>
    public override void Write(
        Utf8JsonWriter writer,
        Segment value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("type", Segment.TypeCode);
        writer.WritePropertyName("startTime");
        JsonSerializer.Serialize(writer, value.StartTime, NancyJsonSerializerContext.Default.Rational);
        writer.WritePropertyName("endTime");
        JsonSerializer.Serialize(writer, value.EndTime, NancyJsonSerializerContext.Default.Rational);
        writer.WritePropertyName("rightLimitAtStartTime");
        JsonSerializer.Serialize(writer, value.RightLimitAtStartTime, NancyJsonSerializerContext.Default.Rational);
        writer.WritePropertyName("slope");
        JsonSerializer.Serialize(writer, value.Slope, NancyJsonSerializerContext.Default.Rational);
        writer.WriteEndObject();
    }
}
