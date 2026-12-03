using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Unipi.Nancy.MinPlusAlgebra.Json;

/// <summary>
/// Custom System.Text.Json JsonConverter for <see cref="Element"/>, which reads a <see cref="Point"/> or a <see cref="Segment"/> by its <c>type</c>.
/// </summary>
/// <remarks>
/// Like the curve converters, it reads and writes the field names as they are, whatever the options.
/// </remarks>
internal class ElementSystemJsonConverter : JsonConverter<Element>
{
    private const string TypeName = "type";

    private static readonly PointSystemJsonConverter PointConverter = new();

    private static readonly SegmentSystemJsonConverter SegmentConverter = new();

    /// <inheritdoc cref="JsonConverter{T}.Read"/>
    public override Element Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var readerClone = reader;
        using var document = JsonDocument.ParseValue(ref readerClone);
        var root = document.RootElement;
        var type = root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(TypeName, out var typeProperty)
            && typeProperty.ValueKind == JsonValueKind.String
                ? typeProperty.GetString()
                : null;

        return type switch
        {
            Point.TypeCode => PointConverter.Read(ref reader, typeof(Point), options),
            Segment.TypeCode => SegmentConverter.Read(ref reader, typeof(Segment), options),
            _ => throw new JsonException($"Element cannot be deserialized: unrecognized type '{type}'.")
        };
    }

    /// <inheritdoc cref="JsonConverter{T}.Write"/>
    public override void Write(
        Utf8JsonWriter writer,
        Element value,
        JsonSerializerOptions options)
    {
        switch (value)
        {
            case Point point:
                PointConverter.Write(writer, point, options);
                break;

            case Segment segment:
                SegmentConverter.Write(writer, segment, options);
                break;

            default:
                throw new JsonException($"Element cannot be serialized: unrecognized type {value.GetType().Name}.");
        }
    }
}
