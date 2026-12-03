using System;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Unipi.Nancy.Numerics;

/// <exclude />
/// <summary>
/// Custom Newtonsoft.Json JsonConverter for <see cref="BigRational"/>.
/// </summary>
public class BigRationalNewtonsoftJsonConverter : JsonConverter
{
    private static readonly string NumeratorName = "num";
    private static readonly string DenominatorName = "den";

    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return (objectType == typeof(BigRational));
    }

    /// <inheritdoc />
    public override object ReadJson(JsonReader reader, Type objectType, object? existingValue,
        JsonSerializer serializer)
    {
        var jt = JToken.Load(reader);
        switch (jt.Type)
        {
            case JTokenType.Null:
                throw new JsonSerializationException("BigRational cannot be deserialized: JSON value is null.");

            case JTokenType.Integer:
            case JTokenType.String:
                return new BigRational(jt.ToBigInteger("the value", "BigRational"));

            case JTokenType.Float:
                return jt.ToRational("BigRational", d => new BigRational(d), x => new BigRational(x));

            case JTokenType.Object:
            {
                var numTkn = jt.RequireNonNull(NumeratorName, "BigRational");
                var denTkn = jt.RequireNonNull(DenominatorName, "BigRational");
                return new BigRational(numTkn.ToBigInteger(NumeratorName, "BigRational"), denTkn.ToBigInteger(DenominatorName, "BigRational"));
            }

            default:
                throw new JsonSerializationException($"BigRational cannot be deserialized: expected a number or an object, found {jt.Type}.");
        }
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        BigRational rational = (BigRational) value;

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
    }
}