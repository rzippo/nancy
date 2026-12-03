using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.MinPlusAlgebra.Json;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.NetworkCalculus.Json;

/// <exclude />
/// <summary>
/// Custom Newtonsoft.Json JsonConverter for <see cref="Curve"/> and its subclasses.
/// Should be safely usable for (de)serialization of any curve.
/// </summary>
public class GenericCurveNewtonsoftJsonConverter : JsonConverter
{
    private const string TypeName = "type";

    /// <summary>
    /// Whether a curve read as <see cref="SubAdditiveCurve"/> is tested to be sub-additive with $f(0) = 0$.
    /// </summary>
    public bool TestSubAdditivity { get; }

    /// <summary>
    /// Constructs a converter that tests that a curve read as <see cref="SubAdditiveCurve"/> is sub-additive with $f(0) = 0$.
    /// </summary>
    public GenericCurveNewtonsoftJsonConverter() : this(testSubAdditivity: true)
    {
    }

    /// <summary>
    /// Constructs a converter.
    /// </summary>
    /// <param name="testSubAdditivity">
    /// Whether a curve read as <see cref="SubAdditiveCurve"/> is tested to be sub-additive with $f(0) = 0$, which costs a convolution of the curve with itself.
    /// Skip the test only for documents known to hold such curves: the optimizations of <see cref="SubAdditiveCurve"/> rely on it, and give wrong results for any other curve.
    /// </param>
    public GenericCurveNewtonsoftJsonConverter(bool testSubAdditivity)
    {
        TestSubAdditivity = testSubAdditivity;
    }

    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
    {
        return typeof(Curve).IsAssignableFrom(objectType);
    }

    private static readonly JsonSerializerSettings jsonSerializerSettings = new JsonSerializerSettings() {
            Converters = new JsonConverter[] {
                new CurveNewtonsoftJsonConverter(),
                new RateLatencyServiceCurveNewtonsoftJsonConverter(),
                new ConvexCurveNewtonsoftJsonConverter(),
                new DelayServiceCurveNewtonsoftJsonConverter(),
                new SuperAdditiveCurveNewtonsoftJsonConverter(),
                new ConstantCurveNewtonsoftJsonConverter(),
                new SigmaRhoArrivalCurveNewtonsoftJsonConverter(),
                new ConcaveCurveNewtonsoftJsonConverter(),
                new SubAdditiveCurveNewtonsoftJsonConverter(),
                new FlowControlCurveNewtonsoftJsonConverter(),
                new StairCurveNewtonsoftJsonConverter(),
                new StepCurveNewtonsoftJsonConverter(),
                new RaisedRateLatencyServiceCurveNewtonsoftJsonConverter(),
                new TwoRatesServiceCurveNewtonsoftJsonConverter(),
            }
        }; 

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">A curve read as <see cref="SubAdditiveCurve"/> is tested, and is not sub-additive with $f(0) = 0$.</exception>
    public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        JObject jo = JObject.Load(reader);

        var curveSerializer = JsonSerializer.Create(jsonSerializerSettings);

        // todo: can we move this check to each individual converter, skipping this switch?
        var typename = jo[TypeName]?.ToObject<string>(serializer);
        if (typename == null)
            throw new JsonSerializationException("Curve cannot be deserialized: missing type.");
        Curve? result;
        switch(typename)
        {
            case Curve.TypeCode:
                result = jo.ToObject<Curve>(curveSerializer);
                break;

            case RateLatencyServiceCurve.TypeCode:
                result = jo.ToObject<RateLatencyServiceCurve>(curveSerializer);
                break;

            case ConvexCurve.TypeCode:
                result = jo.ToObject<ConvexCurve>(curveSerializer);
                break;
            
            case DelayServiceCurve.TypeCode:
                result = jo.ToObject<DelayServiceCurve>(curveSerializer);
                break;

            case SuperAdditiveCurve.TypeCode:
                result = jo.ToObject<SuperAdditiveCurve>(curveSerializer);
                break;

            case ConstantCurve.TypeCode:
                result = jo.ToObject<ConstantCurve>(curveSerializer);
                break;

            case SigmaRhoArrivalCurve.TypeCode:
                result = jo.ToObject<SigmaRhoArrivalCurve>(curveSerializer);
                break;

            case ConcaveCurve.TypeCode:
                result = jo.ToObject<ConcaveCurve>(curveSerializer);
                break;

            case FlowControlCurve.TypeCode:
                result = jo.ToObject<FlowControlCurve>(curveSerializer);
                break;

            case SubAdditiveCurve.TypeCode:
                result = (Curve)new SubAdditiveCurveNewtonsoftJsonConverter(TestSubAdditivity).ReadJson(jo.CreateReader(), typeof(SubAdditiveCurve), null, curveSerializer);
                break;

            case StairCurve.TypeCode:
                result = jo.ToObject<StairCurve>(curveSerializer);
                break;

            case StepCurve.TypeCode:
                result = jo.ToObject<StepCurve>(curveSerializer);
                break;

            case RaisedRateLatencyServiceCurve.TypeCode:
                result = jo.ToObject<RaisedRateLatencyServiceCurve>(curveSerializer);
                break;
            
            case TwoRatesServiceCurve.TypeCode:
                result = jo.ToObject<TwoRatesServiceCurve>(curveSerializer);
                break;

            default:
                throw new JsonSerializationException("Invalid Curve format");
        }

        if (result == null)
            throw new InvalidOperationException("Invalid JSON format.");
        if (!objectType.IsInstanceOfType(result))
            throw new JsonSerializationException($"{objectType.Name} cannot be deserialized: unexpected type {jo[TypeName]!.ToString(Formatting.None)}.");
        return result;
    }

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value == null)
            throw new ArgumentNullException(nameof(value));

        var curveSerializer = JsonSerializer.Create(jsonSerializerSettings);

        JObject jo = JObject.FromObject(value, curveSerializer);
        jo.WriteTo(writer);
    }
}