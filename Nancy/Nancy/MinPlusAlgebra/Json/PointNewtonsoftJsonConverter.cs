using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.MinPlusAlgebra.Json;

/// <summary>
/// Custom Newtonsoft.Json JsonConverter for <see cref="Point"/>.
/// </summary>
/// <remarks>
/// Reads and writes the same document as <see cref="PointSystemJsonConverter"/>.
/// Writes the point with its <c>type</c>, whether it is declared as a <see cref="Point"/> or as an <see cref="Element"/>.
/// Reads a point through its constructor, and rejects a point without its <c>type</c>, <c>time</c> or <c>value</c>, or naming another type.
/// </remarks>
internal class PointNewtonsoftJsonConverter : JsonConverter
{
    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(Point);
    }

    /// <inheritdoc />
    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
            return null;

        if (JToken.Load(reader) is not JObject jo)
            throw new JsonSerializationException("Point cannot be deserialized: JSON value is not an object.");
        jo.RequireType(Point.TypeCode, "Point");

        var time = jo["time"]
            ?? throw new JsonSerializationException("Point cannot be deserialized: missing field 'time'.");
        var value = jo["value"]
            ?? throw new JsonSerializationException("Point cannot be deserialized: missing field 'value'.");
        return new Point(time.ToObject<Rational>(serializer), value.ToObject<Rational>(serializer));
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        var point = (Point)value;

        writer.WriteStartObject();
        writer.WritePropertyName("type");
        writer.WriteValue(Point.TypeCode);
        writer.WritePropertyName("time");
        serializer.Serialize(writer, point.Time);
        writer.WritePropertyName("value");
        serializer.Serialize(writer, point.Value);
        writer.WriteEndObject();
    }
}
