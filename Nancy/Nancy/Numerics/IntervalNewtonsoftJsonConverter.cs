using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Unipi.Nancy.Numerics;

/// <summary>
/// Custom Newtonsoft.Json JsonConverter for <see cref="Interval"/>.
/// </summary>
/// <remarks>
/// Reads and writes the same document as <see cref="IntervalSystemJsonConverter"/>.
/// Writes the interval with its <c>type</c>.
/// Reads an interval through its constructor, and rejects an interval without its <c>type</c> or one of its four other fields, or naming another type.
/// </remarks>
internal class IntervalNewtonsoftJsonConverter : JsonConverter
{
    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(Interval) || objectType == typeof(Interval?);
    }

    /// <inheritdoc />
    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
        {
            if (objectType == typeof(Interval?))
                return null;
            throw new JsonSerializationException("Interval cannot be deserialized: JSON value is null.");
        }

        if (JToken.Load(reader) is not JObject jo)
            throw new JsonSerializationException("Interval cannot be deserialized: JSON value is not an object.");

        jo.RequireType(Interval.TypeCode, "Interval");

        var lower = jo["lower"]
            ?? throw new JsonSerializationException("Interval cannot be deserialized: missing field 'lower'.");
        var upper = jo["upper"]
            ?? throw new JsonSerializationException("Interval cannot be deserialized: missing field 'upper'.");
        var isLowerIncluded = jo["isLowerIncluded"]
            ?? throw new JsonSerializationException("Interval cannot be deserialized: missing field 'isLowerIncluded'.");
        var isUpperIncluded = jo["isUpperIncluded"]
            ?? throw new JsonSerializationException("Interval cannot be deserialized: missing field 'isUpperIncluded'.");
        if (isLowerIncluded.Type != JTokenType.Boolean)
            throw new JsonSerializationException("Interval cannot be deserialized: isLowerIncluded is not a boolean.");
        if (isUpperIncluded.Type != JTokenType.Boolean)
            throw new JsonSerializationException("Interval cannot be deserialized: isUpperIncluded is not a boolean.");

        return new Interval(
            lower.ToObject<Rational>(serializer),
            upper.ToObject<Rational>(serializer),
            (bool)isLowerIncluded,
            (bool)isUpperIncluded
        );
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        var interval = (Interval)value;

        writer.WriteStartObject();
        writer.WritePropertyName("type");
        writer.WriteValue(Interval.TypeCode);
        writer.WritePropertyName("lower");
        serializer.Serialize(writer, interval.Lower);
        writer.WritePropertyName("upper");
        serializer.Serialize(writer, interval.Upper);
        writer.WritePropertyName("isLowerIncluded");
        writer.WriteValue(interval.IsLowerIncluded);
        writer.WritePropertyName("isUpperIncluded");
        writer.WriteValue(interval.IsUpperIncluded);
        writer.WriteEndObject();
    }
}
