using System;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Unipi.Nancy.Numerics;

/// <exclude />
/// <summary>
/// Custom Newtonsoft.Json JsonConverter for <see cref="LongRational"/>.
/// </summary>
public class LongRationalNewtonsoftJsonConverter : JsonConverter
{
    private static readonly string NumeratorName = "num";
    private static readonly string DenominatorName = "den";

    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return (objectType == typeof(LongRational));
    }

    /// <inheritdoc />
    public override object ReadJson(JsonReader reader, Type objectType, object? existingValue,
        JsonSerializer serializer)
    {
        var jt = JToken.Load(reader);
        switch (jt.Type)
        {
            case JTokenType.Null:
                throw new JsonSerializationException("LongRational cannot be deserialized: JSON value is null.");

            case JTokenType.Integer:
                return new LongRational(jt.ToInt64("the value", "LongRational"));

            case JTokenType.Float:
                return jt.ToRational("LongRational", d => new LongRational(d), x => new LongRational(x));

            case JTokenType.Object:
            {
                var numTkn = jt.RequireNonNull(NumeratorName, "LongRational");
                var denTkn = jt.RequireNonNull(DenominatorName, "LongRational");
                return new LongRational(numTkn.ToInt64(NumeratorName, "LongRational"), denTkn.ToInt64(DenominatorName, "LongRational"));
            }

            default:
                throw new JsonSerializationException($"LongRational cannot be deserialized: expected a number or an object, found {jt.Type}.");
        }
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        LongRational rational = (LongRational) value;

        if (rational.Denominator == 1)
        {
            writer.WriteValue(rational.Numerator);
        }
        else
        {
            JObject jo = new JObject
            {
                {NumeratorName, JToken.FromObject(rational.Numerator, serializer)},
                {DenominatorName, JToken.FromObject(rational.Denominator, serializer)},
            };
            jo.WriteTo(writer);
        }
    }
}