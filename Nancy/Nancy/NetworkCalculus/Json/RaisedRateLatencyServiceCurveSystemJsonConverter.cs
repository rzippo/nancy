using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.NetworkCalculus.Json;

/// <exclude />
/// <summary>
/// Custom System.Text.Json JsonConverter for <see cref="RaisedRateLatencyServiceCurve"/>.
/// </summary>
public class RaisedRateLatencyServiceCurveSystemJsonConverter : JsonConverter<RaisedRateLatencyServiceCurve>
{
    /// <summary>
    /// Proxy record for the serialization of <see cref="RaisedRateLatencyServiceCurve"/>.
    /// </summary>
    // ugly hack?
    // withZeroOrigin is absent from values serialized before it was introduced, and defaults to false, which is how they were built
    public record PlainRaisedRateLatencyServiceCurve([property: JsonRequired] string type, [property: JsonRequired] Rational rate, [property: JsonRequired] Rational latency, [property: JsonRequired] Rational bufferShift, bool withZeroOrigin = false);

    /// <inheritdoc cref="JsonConverter{T}.Read"/>
    public override RaisedRateLatencyServiceCurve Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var plain = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.PlainRaisedRateLatencyServiceCurve);
        if (plain?.type != RaisedRateLatencyServiceCurve.TypeCode)
            throw new JsonException();
        return new RaisedRateLatencyServiceCurve(plain.rate, plain.latency, plain.bufferShift, plain.withZeroOrigin);
    }

    /// <inheritdoc cref="JsonConverter{T}.Write"/>
    public override void Write(
        Utf8JsonWriter writer,
        RaisedRateLatencyServiceCurve value,
        JsonSerializerOptions options)
    {
        var plain = new PlainRaisedRateLatencyServiceCurve(RaisedRateLatencyServiceCurve.TypeCode, value.Rate, value.Latency, value.BufferShift, value.HasZeroOrigin);
        JsonSerializer.Serialize(writer, plain, NancyJsonSerializerContext.Default.PlainRaisedRateLatencyServiceCurve);
    }
}