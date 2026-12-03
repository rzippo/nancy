using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.MinPlusAlgebra.Json;
using Unipi.Nancy.NetworkCalculus.Json;
using Unipi.Nancy.Tests.NetworkCalculus.JsonTests;
using Xunit;

namespace Unipi.Nancy.Tests.MinPlusAlgebra.Json;

/// <summary>
/// Checks that both serializers reject a document read as its own type whose <c>type</c> field is missing, names another type, or is not a string.
/// </summary>
public class TypeFields
{
    /// <summary>
    /// Nancy's Newtonsoft.Json converters for each curve type, among which the serializer picks the one for the type it reads.
    /// </summary>
    private static readonly JsonConverter[] CurveConverters =
    [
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
    ];

    /// <summary>
    /// The document with its <c>type</c> field set to <paramref name="type"/>, or removed if <paramref name="type"/> is <see langword="null"/>.
    /// </summary>
    private static string WithType(string document, JToken? type)
    {
        var changed = JObject.Parse(document);
        if (type is null)
            changed.Remove("type");
        else
            changed["type"] = type;
        return changed.ToString(Formatting.None);
    }

    /// <summary>
    /// Values of <c>type</c> that name no type of Nancy, or are not a string.
    /// </summary>
    private static IEnumerable<JToken> WrongTypes() =>
    [
        new JValue("x"),
        new JValue(5),
        JValue.CreateNull(),
        new JObject(),
        new JArray(),
    ];

    public static IEnumerable<object[]> CurveCases()
    {
        foreach (var (curve, serialization) in CurvePolimorphicNewtonsoftJson.CurveSerializationPairs)
        {
            var type = curve.GetType();
            var other = JObject.Parse(serialization)["type"]!.ToString() == "curve" ? "stepCurve" : "curve";
            yield return [type, WithType(serialization, null)];
            yield return [type, WithType(serialization, other)];
            foreach (var wrong in WrongTypes())
                yield return [type, WithType(serialization, wrong)];
        }
    }

    [Theory]
    [MemberData(nameof(CurveCases))]
    public void NewtonsoftJsonRejectsACurveOfAnotherTypeReadAsItsOwnType(Type curveType, string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject(serialization, curveType, CurveConverters));
    }

    [Theory]
    [MemberData(nameof(CurveCases))]
    public void SystemTextJsonRejectsACurveOfAnotherTypeReadAsItsOwnType(Type curveType, string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize(serialization, curveType));
    }

    public static IEnumerable<object[]> CurveOfAnotherTypeCases()
        => CurveCases().Where(c => (Type)c[0] != typeof(Curve));

    [Theory]
    [MemberData(nameof(CurveOfAnotherTypeCases))]
    public void NewtonsoftJsonRejectsACurveOfAnotherTypeReadAsItsOwnTypeThroughTheGenericConverter(Type curveType, string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject(serialization, curveType, new GenericCurveNewtonsoftJsonConverter()));
    }

    public static IEnumerable<object[]> CurveWrongTypeCases()
    {
        foreach (var (curve, serialization) in CurvePolimorphicNewtonsoftJson.CurveSerializationPairs)
            foreach (var wrong in WrongTypes())
                yield return [curve.GetType(), WithType(serialization, wrong)];
    }

    [Theory]
    [MemberData(nameof(CurveWrongTypeCases))]
    public void NewtonsoftJsonRejectsACurveOfNoTypeReadAsCurve(Type _, string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject<Curve>(serialization, new GenericCurveNewtonsoftJsonConverter()));
    }

    [Theory]
    [MemberData(nameof(CurveWrongTypeCases))]
    public void SystemTextJsonRejectsACurveOfNoTypeReadAsCurve(Type _, string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Curve>(serialization));
    }

    public static IEnumerable<object[]> ElementCases()
    {
        var pairs = PointNewtonsoftJson.PointSerializationPairs.Select(pair => ((Element)pair.p, pair.serialization, "segment"))
            .Concat(SegmentNewtonsoftJson.SegmentSerializationPairs.Select(pair => ((Element)pair.s, pair.serialization, "point")));
        foreach (var (element, serialization, other) in pairs)
        {
            yield return [element.GetType(), WithType(serialization, null)];
            yield return [element.GetType(), WithType(serialization, other)];
            foreach (var wrong in WrongTypes())
                yield return [element.GetType(), WithType(serialization, wrong)];
        }
    }

    [Theory]
    [MemberData(nameof(ElementCases))]
    public void NewtonsoftJsonRejectsAnElementOfAnotherTypeReadAsItsOwnType(Type elementType, string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject(serialization, elementType));
    }

    [Theory]
    [MemberData(nameof(ElementCases))]
    public void SystemTextJsonRejectsAnElementOfAnotherTypeReadAsItsOwnType(Type elementType, string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize(serialization, elementType));
    }
}
