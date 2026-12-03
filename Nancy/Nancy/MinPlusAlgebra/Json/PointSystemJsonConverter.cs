using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.MinPlusAlgebra.Json;

/// <summary>
/// Custom System.Text.Json JsonConverter for <see cref="Point"/>.
/// </summary>
/// <remarks>
/// Writes the point with its <c>type</c>, whether it is declared as a <see cref="Point"/> or as an <see cref="Element"/>.
/// Reads a point through its constructor, and rejects a point without its <c>type</c>, <c>time</c> or <c>value</c>, or naming another type.
/// Like the curve converters, it reads and writes the field names as they are, whatever the options.
/// </remarks>
internal class PointSystemJsonConverter : JsonConverter<Point>
{
    /// <inheritdoc cref="JsonConverter{T}.Read"/>
    public override Point Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Point cannot be deserialized: JSON value is not an object.");

        var hasType = false;
        Rational? time = null;
        Rational? value = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString();
            reader.Read();
            switch (name)
            {
                case "type":
                    var type = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                    if (type != Point.TypeCode)
                        throw new JsonException($"Point cannot be deserialized: unexpected type '{type}'.");
                    hasType = true;
                    break;

                case "time":
                    time = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.Rational);
                    break;

                case "value":
                    value = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.Rational);
                    break;

                default:
                    reader.Skip();
                    break;
            }
        }

        if (!hasType)
            throw new JsonException("Point cannot be deserialized: missing field 'type'.");
        if (time == null)
            throw new JsonException("Point cannot be deserialized: missing field 'time'.");
        if (value == null)
            throw new JsonException("Point cannot be deserialized: missing field 'value'.");
        return new Point(time.Value, value.Value);
    }

    /// <inheritdoc cref="JsonConverter{T}.Write"/>
    public override void Write(
        Utf8JsonWriter writer,
        Point value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("type", Point.TypeCode);
        writer.WritePropertyName("time");
        JsonSerializer.Serialize(writer, value.Time, NancyJsonSerializerContext.Default.Rational);
        writer.WritePropertyName("value");
        JsonSerializer.Serialize(writer, value.Value, NancyJsonSerializerContext.Default.Rational);
        writer.WriteEndObject();
    }
}
