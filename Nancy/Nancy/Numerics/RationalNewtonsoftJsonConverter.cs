using System;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Unipi.Nancy.Numerics;

/// <exclude />
/// <summary>
/// Custom Newtonsoft.Json JsonConverter for <see cref="Rational"/>.
/// </summary>
public class RationalNewtonsoftJsonConverter : JsonConverter
{
    private static readonly string NumeratorName = "num";
    private static readonly string DenominatorName = "den";

    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return (objectType == typeof(Rational));
    }

    /// <inheritdoc />
    public override object ReadJson(JsonReader reader, Type objectType, object? existingValue,
        JsonSerializer serializer)
    {
        var jt = JToken.Load(reader);
        switch (jt.Type)
        {
            case JTokenType.Null:
                throw new JsonSerializationException("Rational cannot be deserialized: JSON value is null.");

            case JTokenType.Integer:
            #if BIG_RATIONAL
            case JTokenType.String:
                return new Rational(jt.ToBigInteger("the value", "Rational"));
            #else
                return new Rational(jt.ToInt64("the value", "Rational"));
            #endif

            case JTokenType.Float:
                return jt.ToRational("Rational", d => new Rational(d), x => new Rational(x));

            case JTokenType.Object:
            {
                var numTkn = jt.RequireNonNull(NumeratorName, "Rational");
                var denTkn = jt.RequireNonNull(DenominatorName, "Rational");
                #if BIG_RATIONAL
                return new Rational(numTkn.ToBigInteger(NumeratorName, "Rational"), denTkn.ToBigInteger(DenominatorName, "Rational"));
                #else
                return new Rational(numTkn.ToInt64(NumeratorName, "Rational"), denTkn.ToInt64(DenominatorName, "Rational"));
                #endif
            }

            default:
                throw new JsonSerializationException($"Rational cannot be deserialized: expected a number or an object, found {jt.Type}.");
        }
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        Rational rational = (Rational) value;

        #if BIG_RATIONAL
        if (rational.Denominator == 1)
        {
            JsonExtensions.ToJsonInteger(rational.Numerator).WriteTo(writer);
        }
        else
        {
            JObject jo = new JObject
            {
                {NumeratorName, JsonExtensions.ToJsonInteger(rational.Numerator)},
                {DenominatorName, JsonExtensions.ToJsonInteger(rational.Denominator)},
            };
            jo.WriteTo(writer);
        }
        #else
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
        #endif
    }
}