using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Unipi.Nancy.MinPlusAlgebra.Json;

/// <summary>
/// Custom Newtonsoft.Json JsonConverter for <see cref="Sequence"/>.
/// </summary>
/// <remarks>
/// Reads and writes the same document as <see cref="SequenceSystemJsonConverter"/>.
/// Writes the sequence as its <c>elements</c>, and rejects a sequence without them or with a null element.
/// </remarks>
internal class SequenceNewtonsoftJsonConverter : JsonConverter
{
    private const string ElementsName = "elements";

    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(Sequence);
    }

    /// <inheritdoc />
    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
            return null;

        if (JToken.Load(reader) is not JObject jo)
            throw new JsonSerializationException("Sequence cannot be deserialized: JSON value is not an object.");

        var elements = jo[ElementsName]?.ToObject<List<Element>>(serializer);
        if (elements == null)
            throw new JsonSerializationException("Sequence cannot be deserialized: missing field 'elements'.");
        if (elements.Contains(null!))
            throw new JsonSerializationException("Sequence cannot be deserialized: null element.");
        return new Sequence(elements);
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        var sequence = (Sequence)value;

        writer.WriteStartObject();
        writer.WritePropertyName(ElementsName);
        serializer.Serialize(writer, sequence.Elements);
        writer.WriteEndObject();
    }
}
