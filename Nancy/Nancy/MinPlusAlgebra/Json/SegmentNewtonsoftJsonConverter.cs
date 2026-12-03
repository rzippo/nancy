using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.MinPlusAlgebra.Json;

/// <summary>
/// Custom Newtonsoft.Json JsonConverter for <see cref="Segment"/>.
/// </summary>
/// <remarks>
/// Reads and writes the same document as <see cref="SegmentSystemJsonConverter"/>.
/// Writes the segment with its <c>type</c>, whether it is declared as a <see cref="Segment"/> or as an <see cref="Element"/>.
/// Reads a segment through its constructor, and rejects a segment without its <c>type</c> or one of its four other fields, or naming another type.
/// </remarks>
internal class SegmentNewtonsoftJsonConverter : JsonConverter
{
    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return objectType == typeof(Segment);
    }

    /// <inheritdoc />
    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
            return null;

        if (JToken.Load(reader) is not JObject jo)
            throw new JsonSerializationException("Segment cannot be deserialized: JSON value is not an object.");
        jo.RequireType(Segment.TypeCode, "Segment");

        var startTime = jo["startTime"]
            ?? throw new JsonSerializationException("Segment cannot be deserialized: missing field 'startTime'.");
        var endTime = jo["endTime"]
            ?? throw new JsonSerializationException("Segment cannot be deserialized: missing field 'endTime'.");
        var rightLimitAtStartTime = jo["rightLimitAtStartTime"]
            ?? throw new JsonSerializationException("Segment cannot be deserialized: missing field 'rightLimitAtStartTime'.");
        var slope = jo["slope"]
            ?? throw new JsonSerializationException("Segment cannot be deserialized: missing field 'slope'.");
        return new Segment(
            startTime.ToObject<Rational>(serializer),
            endTime.ToObject<Rational>(serializer),
            rightLimitAtStartTime.ToObject<Rational>(serializer),
            slope.ToObject<Rational>(serializer)
        );
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        var segment = (Segment)value;

        writer.WriteStartObject();
        writer.WritePropertyName("type");
        writer.WriteValue(Segment.TypeCode);
        writer.WritePropertyName("startTime");
        serializer.Serialize(writer, segment.StartTime);
        writer.WritePropertyName("endTime");
        serializer.Serialize(writer, segment.EndTime);
        writer.WritePropertyName("rightLimitAtStartTime");
        serializer.Serialize(writer, segment.RightLimitAtStartTime);
        writer.WritePropertyName("slope");
        serializer.Serialize(writer, segment.Slope);
        writer.WriteEndObject();
    }
}
