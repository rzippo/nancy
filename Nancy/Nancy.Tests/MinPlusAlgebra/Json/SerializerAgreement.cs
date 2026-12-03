using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.NetworkCalculus.Json;
using Unipi.Nancy.Numerics;
using Xunit;

namespace Unipi.Nancy.Tests.MinPlusAlgebra.Json;

/// <summary>
/// Checks that Newtonsoft.Json and System.Text.Json write the same document for the same value.
/// </summary>
public class SerializerAgreement
{
    private readonly ITestOutputHelper output;

    public SerializerAgreement(ITestOutputHelper output)
    {
        this.output = output;
    }

    public static IEnumerable<Sequence> Sequences()
    {
        foreach (var (sequence, _) in SequenceNewtonsoftJson.SequenceSerializationPairs)
            yield return sequence;
        foreach (var (sequence, _) in SequenceSystemJson.SequenceSerializationPairs)
            yield return sequence;
        // left-open, and infinite over its last segment
        yield return new Sequence(new Element[]
        {
            new Segment(startTime: 0, endTime: 2, rightLimitAtStartTime: 1, slope: 1),
            new Point(time: 2, value: 3),
            new Segment(startTime: 2, endTime: 4, rightLimitAtStartTime: Rational.PlusInfinity, slope: 0)
        });
    }

    public static IEnumerable<object[]> SequenceTestCases()
        => Sequences().ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(SequenceTestCases))]
    public void ASequenceIsWrittenAlikeByBothSerializers(Sequence sequence)
    {
        var newtonsoft = JsonConvert.SerializeObject(sequence, new RationalNewtonsoftJsonConverter());
        var system = System.Text.Json.JsonSerializer.Serialize(sequence);
        AssertSameDocument(newtonsoft, system);
    }

    public static IEnumerable<Curve> Curves()
    {
        foreach (var (curve, _) in CurveSystemJson.CurveSerializationPairs)
            yield return curve;
        yield return new RateLatencyServiceCurve(rate: 3, latency: 2);
        yield return Curve.Minimum(new RateLatencyServiceCurve(rate: 3, latency: 2), new SigmaRhoArrivalCurve(sigma: 4, rho: 1));
    }

    public static IEnumerable<object[]> CurveTestCases()
        => Curves().ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(CurveTestCases))]
    public void ACurveIsWrittenAlikeByBothSerializers(Curve curve)
    {
        var newtonsoft = JsonConvert.SerializeObject(curve, new GenericCurveNewtonsoftJsonConverter());
        var system = System.Text.Json.JsonSerializer.Serialize(curve);
        AssertSameDocument(newtonsoft, system);
    }

    public static IEnumerable<object[]> PointTestCases()
        => PointSystemJson.PointSerializationPairs.Select(pair => pair.p).ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(PointTestCases))]
    public void APointIsWrittenAlikeByBothSerializers(Point point)
    {
        var newtonsoft = JsonConvert.SerializeObject(point);
        var system = System.Text.Json.JsonSerializer.Serialize(point);
        AssertSameDocument(newtonsoft, system);
    }

    public static IEnumerable<object[]> SegmentTestCases()
        => SegmentSystemJson.SegmentSerializationPairs.Select(pair => pair.s).ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(SegmentTestCases))]
    public void ASegmentIsWrittenAlikeByBothSerializers(Segment segment)
    {
        var newtonsoft = JsonConvert.SerializeObject(segment);
        var system = System.Text.Json.JsonSerializer.Serialize(segment);
        AssertSameDocument(newtonsoft, system);
    }

    public static IEnumerable<object[]> ElementTestCases()
        => ElementSystemJson.ElementSerializationPairs.Select(pair => pair.e).ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(ElementTestCases))]
    public void NewtonsoftJsonReadsAnElementThatSystemTextJsonWroteAsItsOwnType(Element element)
    {
        var system = System.Text.Json.JsonSerializer.Serialize(element, element.GetType());
        output.WriteLine(system);
        Assert.Equal(element, JsonConvert.DeserializeObject<Element>(system));
    }

    private void AssertSameDocument(string newtonsoft, string system)
    {
        output.WriteLine($"Newtonsoft.Json:  {newtonsoft}");
        output.WriteLine($"System.Text.Json: {system}");
        Assert.Equal(
            JToken.Parse(newtonsoft).ToString(Formatting.None),
            JToken.Parse(system).ToString(Formatting.None));
    }
}
