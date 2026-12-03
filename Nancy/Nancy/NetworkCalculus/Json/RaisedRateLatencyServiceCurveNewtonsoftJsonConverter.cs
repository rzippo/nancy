using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.NetworkCalculus.Json;

/// <exclude />
/// <summary>
/// Custom JsonConverter for <see cref="RaisedRateLatencyServiceCurve"/>.
/// </summary>
public class RaisedRateLatencyServiceCurveNewtonsoftJsonConverter : JsonConverter
{
    private const string TypeName = "type";

    private static readonly string LatencyName = "latency";
    private static readonly string RateName = "rate";
    private static readonly string BufferShiftName = "bufferShift";
    private static readonly string WithZeroOriginName = "withZeroOrigin";

    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return (objectType == typeof(RaisedRateLatencyServiceCurve));
    }

    /// <inheritdoc />
    public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        JObject jo = JObject.Load(reader);
        jo.RequireType(RaisedRateLatencyServiceCurve.TypeCode, "RaisedRateLatencyServiceCurve");

        serializer.Converters.Add(new RationalNewtonsoftJsonConverter());

        Rational latency = jo.RequireNonNull<Rational>(LatencyName, "RaisedRateLatencyServiceCurve", serializer);
        Rational rate = jo.RequireNonNull<Rational>(RateName, "RaisedRateLatencyServiceCurve", serializer);
        Rational bufferShift = jo.RequireNonNull<Rational>(BufferShiftName, "RaisedRateLatencyServiceCurve", serializer);
        // absent from values serialized before it was introduced, and false is how they were built
        bool withZeroOrigin = jo[WithZeroOriginName]?.ToObject<bool>(serializer) ?? false;

        RaisedRateLatencyServiceCurve curve = new RaisedRateLatencyServiceCurve(rate: rate,
            latency: latency, bufferShift: bufferShift, withZeroOrigin: withZeroOrigin);
        return curve;
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        RaisedRateLatencyServiceCurve curve = (RaisedRateLatencyServiceCurve) value;

        serializer.Converters.Add(new RationalNewtonsoftJsonConverter());

        JObject jo = new JObject
        {
            { TypeName, JToken.FromObject(RaisedRateLatencyServiceCurve.TypeCode, serializer) },
            { RateName, JToken.FromObject(curve.Rate, serializer) },
            { LatencyName, JToken.FromObject(curve.Latency, serializer) },
            { BufferShiftName, JToken.FromObject(curve.BufferShift, serializer) },
            { WithZeroOriginName, JToken.FromObject(curve.HasZeroOrigin, serializer) }
        };

        jo.WriteTo(writer);
    }
}