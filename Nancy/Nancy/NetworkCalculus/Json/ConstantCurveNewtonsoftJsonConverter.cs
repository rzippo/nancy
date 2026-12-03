using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.NetworkCalculus.Json;

/// <exclude />
/// <summary>
/// Custom Newtonsoft.Json JsonConverter for <see cref="ConstantCurve"/>.
/// </summary>
public class ConstantCurveNewtonsoftJsonConverter : JsonConverter
{
    private const string TypeName = "type";

    /// Json name for <see cref="ConstantCurve.Value"/>
    public static readonly string ValueName = "value";

    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return (objectType == typeof(ConstantCurve));
    }

    /// <inheritdoc />
    public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        JObject jo = JObject.Load(reader);
        jo.RequireType(ConstantCurve.TypeCode, "ConstantCurve");

        serializer.Converters.Add(new RationalNewtonsoftJsonConverter());

        Rational value = jo.RequireNonNull<Rational>(ValueName, "ConstantCurve", serializer);

        ConstantCurve curve = new ConstantCurve(
            value: value
        );
        return curve;
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        ConstantCurve curve = (ConstantCurve) value;

        serializer.Converters.Add(new RationalNewtonsoftJsonConverter());

        JObject jo = new JObject
        {
            { TypeName, JToken.FromObject(ConstantCurve.TypeCode, serializer) },
            { ValueName, JToken.FromObject(curve.Value, serializer) }
        };

        jo.WriteTo(writer);
    }
}