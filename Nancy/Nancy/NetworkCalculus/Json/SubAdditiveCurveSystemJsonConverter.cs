using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.NetworkCalculus.Json;

/// <exclude />
/// <summary>
/// Custom System.Text.Json JsonConverter for <see cref="SubAdditiveCurve"/>.
/// </summary>
public class SubAdditiveCurveSystemJsonConverter : JsonConverter<SubAdditiveCurve>
{
    /// <summary>
    /// Whether a curve read as <see cref="SubAdditiveCurve"/> is tested to be sub-additive with $f(0) = 0$.
    /// </summary>
    public bool TestSubAdditivity { get; }

    /// <summary>
    /// Constructs a converter that tests that a curve read as <see cref="SubAdditiveCurve"/> is sub-additive with $f(0) = 0$.
    /// </summary>
    public SubAdditiveCurveSystemJsonConverter() : this(testSubAdditivity: true)
    {
    }

    /// <summary>
    /// Constructs a converter.
    /// </summary>
    /// <param name="testSubAdditivity">
    /// Whether a curve read as <see cref="SubAdditiveCurve"/> is tested to be sub-additive with $f(0) = 0$, which costs a convolution of the curve with itself.
    /// Skip the test only for documents known to hold such curves: the optimizations of <see cref="SubAdditiveCurve"/> rely on it, and give wrong results for any other curve.
    /// </param>
    public SubAdditiveCurveSystemJsonConverter(bool testSubAdditivity)
    {
        TestSubAdditivity = testSubAdditivity;
    }

    /// <inheritdoc cref="JsonConverter{T}.Read"/>
    /// <exception cref="InvalidOperationException">The curve is tested, and is not sub-additive with $f(0) = 0$.</exception>
    public override SubAdditiveCurve Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var plain = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.PlainCurve);
        if (plain?.type != SubAdditiveCurve.TypeCode)
            throw new JsonException();
        if (plain.baseSequence == null)
            throw new JsonException("SubAdditiveCurve cannot be deserialized: baseSequence cannot be null.");
        return new SubAdditiveCurve(plain.baseSequence, plain.pseudoPeriodStart, plain.pseudoPeriodLength, plain.pseudoPeriodHeight, doTest: TestSubAdditivity);
    }

    /// <inheritdoc cref="JsonConverter{T}.Write"/>
    public override void Write(
        Utf8JsonWriter writer,
        SubAdditiveCurve value,
        JsonSerializerOptions options)
    {
        var plain = new GenericCurveSystemJsonConverter.PlainCurve(
            SubAdditiveCurve.TypeCode, 
            value.BaseSequence, 
            value.PseudoPeriodStart, 
            value.PseudoPeriodLength, 
            value.PseudoPeriodHeight
        );
        JsonSerializer.Serialize(writer, plain, NancyJsonSerializerContext.Default.PlainCurve);
    }
}