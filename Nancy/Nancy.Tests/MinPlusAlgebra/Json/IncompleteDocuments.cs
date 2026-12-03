using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus.Json;
using Unipi.Nancy.Numerics;
using Unipi.Nancy.Tests.NetworkCalculus.JsonTests;
using Xunit;

namespace Unipi.Nancy.Tests.MinPlusAlgebra.Json;

/// <summary>
/// Checks that both serializers reject a document that lacks one of the fields of its type, rather than reading a default in its place.
/// </summary>
public class IncompleteDocuments
{
    /// <summary>
    /// The document with each of its top-level fields removed in turn, <c>type</c> included only if <paramref name="withoutType"/>.
    /// </summary>
    private static IEnumerable<string> WithoutOneField(string document, bool withoutType)
    {
        var names = JObject.Parse(document).Properties().Select(property => property.Name).ToList();
        foreach (var name in names.Where(name => withoutType || name != "type"))
        {
            var incomplete = JObject.Parse(document);
            incomplete.Remove(name);
            yield return incomplete.ToString(Formatting.None);
        }
    }

    public static IEnumerable<object[]> ElementCases()
    {
        var pairs = PointNewtonsoftJson.PointSerializationPairs.Select(pair => ((Element)pair.p, pair.serialization))
            .Concat(SegmentNewtonsoftJson.SegmentSerializationPairs.Select(pair => ((Element)pair.s, pair.serialization)));
        foreach (var (element, serialization) in pairs)
            foreach (var incomplete in WithoutOneField(serialization, withoutType: false))
                yield return [element.GetType(), incomplete];
    }

    [Theory]
    [MemberData(nameof(ElementCases))]
    public void NewtonsoftJsonRejectsAnElementWithoutAField(Type elementType, string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject(serialization, elementType));
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject<Element>(serialization));
    }

    [Theory]
    [MemberData(nameof(ElementCases))]
    public void SystemTextJsonRejectsAnElementWithoutAField(Type elementType, string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize(serialization, elementType));
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Element>(serialization));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"elements\":null}")]
    public void NewtonsoftJsonRejectsASequenceWithoutItsElements(string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject<Sequence>(serialization));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"elements\":null}")]
    public void SystemTextJsonRejectsASequenceWithoutItsElements(string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Sequence>(serialization));
    }

    public static IEnumerable<object[]> RationalCases()
    {
        foreach (var rationalType in new[] { typeof(Rational), typeof(BigRational), typeof(LongRational) })
            foreach (var incomplete in WithoutOneField("{\"num\":1,\"den\":3}", withoutType: false))
                yield return [rationalType, incomplete];
    }

    [Theory]
    [MemberData(nameof(RationalCases))]
    public void NewtonsoftJsonRejectsARationalWithoutAField(Type rationalType, string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject(serialization, rationalType));
    }

    [Theory]
    [MemberData(nameof(RationalCases))]
    public void SystemTextJsonRejectsARationalWithoutAField(Type rationalType, string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize(serialization, rationalType));
    }

    public static IEnumerable<object[]> CurveCases()
    {
        foreach (var (curve, serialization) in CurvePolimorphicNewtonsoftJson.CurveSerializationPairs)
            foreach (var incomplete in WithoutOneField(serialization, withoutType: true))
                yield return [curve.GetType(), incomplete];
    }

    [Theory]
    [MemberData(nameof(CurveCases))]
    public void NewtonsoftJsonRejectsACurveWithoutAField(Type _, string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject<Curve>(serialization, new GenericCurveNewtonsoftJsonConverter()));
    }

    [Theory]
    [MemberData(nameof(CurveCases))]
    public void SystemTextJsonRejectsACurveWithoutAField(Type _, string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Curve>(serialization));
    }

    [Theory]
    [MemberData(nameof(CurveCases))]
    public void SystemTextJsonRejectsACurveWithoutAFieldReadAsItsOwnType(Type curveType, string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize(serialization, curveType));
    }

    public static IEnumerable<object[]> CurveWithNullSequenceCases()
    {
        foreach (var (curve, serialization) in CurvePolimorphicNewtonsoftJson.CurveSerializationPairs)
        {
            var document = JObject.Parse(serialization);
            if (document.ContainsKey("baseSequence"))
            {
                document["baseSequence"] = JValue.CreateNull();
                yield return [curve.GetType(), document.ToString(Formatting.None)];
            }
        }
    }

    [Theory]
    [MemberData(nameof(CurveWithNullSequenceCases))]
    public void NewtonsoftJsonRejectsACurveWithANullSequence(Type _, string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject<Curve>(serialization, new GenericCurveNewtonsoftJsonConverter()));
    }

    [Theory]
    [MemberData(nameof(CurveWithNullSequenceCases))]
    public void SystemTextJsonRejectsACurveWithANullSequence(Type curveType, string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Curve>(serialization));
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize(serialization, curveType));
    }
}
