using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Unipi.Nancy.MinPlusAlgebra.Json;

/// <summary>
/// Custom System.Text.Json JsonConverter for <see cref="Sequence"/>.
/// </summary>
/// <remarks>
/// Writes the sequence as its <c>elements</c>, and rejects a sequence without them or with a null element.
/// Like the curve converters, it reads and writes the field names as they are, whatever the options.
/// </remarks>
internal class SequenceSystemJsonConverter : JsonConverter<Sequence>
{
    /// <inheritdoc cref="JsonConverter{T}.Read"/>
    public override Sequence Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Sequence cannot be deserialized: JSON value is not an object.");

        IReadOnlyList<Element>? elements = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString();
            reader.Read();
            if (name == "elements")
                elements = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.IReadOnlyListElement);
            else
                reader.Skip();
        }

        if (elements == null)
            throw new JsonException("Sequence cannot be deserialized: missing field 'elements'.");
        if (elements.Contains(null!))
            throw new JsonException("Sequence cannot be deserialized: null element.");
        return new Sequence(elements);
    }

    /// <inheritdoc cref="JsonConverter{T}.Write"/>
    public override void Write(
        Utf8JsonWriter writer,
        Sequence value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WritePropertyName("elements");
        JsonSerializer.Serialize(writer, value.Elements, NancyJsonSerializerContext.Default.IReadOnlyListElement);
        writer.WriteEndObject();
    }
}
