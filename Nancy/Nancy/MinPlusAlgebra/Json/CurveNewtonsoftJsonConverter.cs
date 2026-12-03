using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.MinPlusAlgebra.Json;


/// <exclude />
/// <summary>
/// Custom Newtonsoft.Json JsonConverter for <see cref="Curve"/>.
/// </summary>
public class CurveNewtonsoftJsonConverter : JsonConverter
{
    private const string TypeName = "type";

    /// Json name for <see cref="Curve.BaseSequence"/>
    public static readonly string BaseSequenceName = "baseSequence";
    /// Json name for <see cref="Curve.PseudoPeriodStart"/>
    public static readonly string PseudoPeriodStartName = "pseudoPeriodStart";
    /// Json name for <see cref="Curve.PseudoPeriodLength"/>
    public static readonly string PseudoPeriodLengthName = "pseudoPeriodLength";
    /// Json name for <see cref="Curve.PseudoPeriodHeight"/>
    public static readonly string PseudoPeriodHeightName = "pseudoPeriodHeight";

    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return (objectType == typeof(Curve));
    }

    /// <inheritdoc />
    public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        JObject jo = JObject.Load(reader);
        jo.RequireType(Curve.TypeCode, "Curve");

        serializer.Converters.Add(new RationalNewtonsoftJsonConverter());

        Sequence sequence = jo.RequireNonNull<Sequence>(BaseSequenceName, "Curve");
        Rational periodStart = jo.RequireNonNull<Rational>(PseudoPeriodStartName, "Curve");
        Rational periodLength = jo.RequireNonNull<Rational>(PseudoPeriodLengthName, "Curve");
        Rational periodHeight = jo.RequireNonNull<Rational>(PseudoPeriodHeightName, "Curve");

        Curve curve = new Curve(
            baseSequence: sequence,
            pseudoPeriodStart: periodStart,
            pseudoPeriodLength: periodLength,
            pseudoPeriodHeight: periodHeight
        );
        return curve;
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        Curve curve = (Curve) value;

        serializer.Converters.Add(new RationalNewtonsoftJsonConverter());

        JObject jo = new JObject
        {
            { TypeName, JToken.FromObject(Curve.TypeCode, serializer) },
            { BaseSequenceName, JToken.FromObject(curve.BaseSequence, serializer) },
            { PseudoPeriodStartName, JToken.FromObject(curve.PseudoPeriodStart, serializer) },
            { PseudoPeriodLengthName, JToken.FromObject(curve.PseudoPeriodLength, serializer) },
            { PseudoPeriodHeightName, JToken.FromObject(curve.PseudoPeriodHeight, serializer) }
        };

        jo.WriteTo(writer);
    }
}