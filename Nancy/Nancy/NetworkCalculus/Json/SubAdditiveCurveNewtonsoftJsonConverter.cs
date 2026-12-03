using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.MinPlusAlgebra.Json;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.NetworkCalculus.Json;

/// <exclude />
/// <summary>
/// Custom Newtonsoft.Json JsonConverter for <see cref="SubAdditiveCurve"/>.
/// </summary>
public class SubAdditiveCurveNewtonsoftJsonConverter : JsonConverter
{
    private const string TypeName = "type";

    /// <summary>
    /// Whether a curve read as <see cref="SubAdditiveCurve"/> is tested to be sub-additive with $f(0) = 0$.
    /// </summary>
    public bool TestSubAdditivity { get; }

    /// <summary>
    /// Constructs a converter that tests that a curve read as <see cref="SubAdditiveCurve"/> is sub-additive with $f(0) = 0$.
    /// </summary>
    public SubAdditiveCurveNewtonsoftJsonConverter() : this(testSubAdditivity: true)
    {
    }

    /// <summary>
    /// Constructs a converter.
    /// </summary>
    /// <param name="testSubAdditivity">
    /// Whether a curve read as <see cref="SubAdditiveCurve"/> is tested to be sub-additive with $f(0) = 0$, which costs a convolution of the curve with itself.
    /// Skip the test only for documents known to hold such curves: the optimizations of <see cref="SubAdditiveCurve"/> rely on it, and give wrong results for any other curve.
    /// </param>
    public SubAdditiveCurveNewtonsoftJsonConverter(bool testSubAdditivity)
    {
        TestSubAdditivity = testSubAdditivity;
    }

    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return (objectType == typeof(SubAdditiveCurve));
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The curve is tested, and is not sub-additive with $f(0) = 0$.</exception>
    public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        JObject jo = JObject.Load(reader);
        jo.RequireType(SubAdditiveCurve.TypeCode, "SubAdditiveCurve");

        serializer.Converters.Add(new RationalNewtonsoftJsonConverter());

        Sequence sequence = jo.RequireNonNull<Sequence>(CurveNewtonsoftJsonConverter.BaseSequenceName, "SubAdditiveCurve", serializer);
        Rational periodStart = jo.RequireNonNull<Rational>(CurveNewtonsoftJsonConverter.PseudoPeriodStartName, "SubAdditiveCurve", serializer);
        Rational periodLength = jo.RequireNonNull<Rational>(CurveNewtonsoftJsonConverter.PseudoPeriodLengthName, "SubAdditiveCurve", serializer);
        Rational periodHeight = jo.RequireNonNull<Rational>(CurveNewtonsoftJsonConverter.PseudoPeriodHeightName, "SubAdditiveCurve", serializer);

        SubAdditiveCurve curve = new SubAdditiveCurve(
            baseSequence: sequence,
            pseudoPeriodStart: periodStart,
            pseudoPeriodLength: periodLength,
            pseudoPeriodHeight: periodHeight,
            doTest: TestSubAdditivity
        );
        return curve;
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));
        SubAdditiveCurve curve = (SubAdditiveCurve) value;

        serializer.Converters.Add(new RationalNewtonsoftJsonConverter());

        JObject jo = new JObject
        {
            { TypeName, JToken.FromObject(SubAdditiveCurve.TypeCode, serializer) },
            { CurveNewtonsoftJsonConverter.BaseSequenceName, JToken.FromObject(curve.BaseSequence, serializer) },
            { CurveNewtonsoftJsonConverter.PseudoPeriodStartName, JToken.FromObject(curve.PseudoPeriodStart, serializer) },
            { CurveNewtonsoftJsonConverter.PseudoPeriodLengthName, JToken.FromObject(curve.PseudoPeriodLength, serializer) },
            { CurveNewtonsoftJsonConverter.PseudoPeriodHeightName, JToken.FromObject(curve.PseudoPeriodHeight, serializer) }
        };

        jo.WriteTo(writer);
    }
}