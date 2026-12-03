using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Numerics;
using Xunit;

namespace Unipi.Nancy.Tests;

// NancyJsonSerializerContext went from internal to public.
// These pin that it is reachable from outside the assembly, and that going through it round-trips correctly.
public class PublicSerializerContextTests
{
    [Fact]
    public void RationalRoundTripsThroughTheContext()
    {
        var value = new Rational(3, 4);

        var serialization = JsonSerializer.Serialize(value, NancyJsonSerializerContext.Default.Rational);
        var deserialized = JsonSerializer.Deserialize(serialization, NancyJsonSerializerContext.Default.Rational);

        Assert.Equal(value, deserialized);
    }

    [Fact]
    public void CurveRoundTripsThroughTheContext()
    {
        Curve value = new RateLatencyServiceCurve(rate: 20, latency: 10);

        var serialization = JsonSerializer.Serialize(value, NancyJsonSerializerContext.Default.Curve);
        var deserialized = JsonSerializer.Deserialize(serialization, NancyJsonSerializerContext.Default.Curve);

        Assert.Equal(value, deserialized);
    }

    [Fact]
    public void RateLatencyServiceCurveRoundTripsThroughItsOwnContextEntry()
    {
        var value = new RateLatencyServiceCurve(rate: 20, latency: 10);

        var serialization = JsonSerializer.Serialize(value, NancyJsonSerializerContext.Default.RateLatencyServiceCurve);
        var deserialized = JsonSerializer.Deserialize(serialization, NancyJsonSerializerContext.Default.RateLatencyServiceCurve);

        Assert.Equal(value, deserialized);
    }

    /// <summary>
    /// The type information the context gives, by the name of its property, as in Nancy 1.6.1.
    /// </summary>
    [Theory]
    [InlineData("BigInteger")]
    [InlineData("BigRational")]
    [InlineData("Boolean")]
    [InlineData("ConcaveCurve")]
    [InlineData("ConstantCurve")]
    [InlineData("ConvexCurve")]
    [InlineData("Curve")]
    [InlineData("DelayServiceCurve")]
    [InlineData("Element")]
    [InlineData("FlowControlCurve")]
    [InlineData("IReadOnlyListElement")]
    [InlineData("Int32")]
    [InlineData("Int64")]
    [InlineData("Interval")]
    [InlineData("LongRational")]
    [InlineData("PlainBigRational")]
    [InlineData("PlainConstantCurve")]
    [InlineData("PlainCurve")]
    [InlineData("PlainDelayServiceCurve")]
    [InlineData("PlainFlowControlCurve")]
    [InlineData("PlainLongRational")]
    [InlineData("PlainRaisedRateLatencyServiceCurve")]
    [InlineData("PlainRateLatencyServiceCurve")]
    [InlineData("PlainRational")]
    [InlineData("PlainSigmaRhoArrivalCurve")]
    [InlineData("PlainStairCurve")]
    [InlineData("PlainStepCurve")]
    [InlineData("PlainTwoRatesServiceCurve")]
    [InlineData("Point")]
    [InlineData("RaisedRateLatencyServiceCurve")]
    [InlineData("RateLatencyServiceCurve")]
    [InlineData("Rational")]
    [InlineData("Segment")]
    [InlineData("Sequence")]
    [InlineData("SigmaRhoArrivalCurve")]
    [InlineData("StairCurve")]
    [InlineData("StepCurve")]
    [InlineData("String")]
    [InlineData("SubAdditiveCurve")]
    [InlineData("SuperAdditiveCurve")]
    [InlineData("TwoRatesServiceCurve")]
    public void TheContextGivesTheTypeInformationOf(string propertyName)
    {
        var property = typeof(NancyJsonSerializerContext).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.IsAssignableFrom<JsonTypeInfo>(property.GetValue(NancyJsonSerializerContext.Default));
    }
}
