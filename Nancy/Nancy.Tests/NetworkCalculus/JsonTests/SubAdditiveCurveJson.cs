using System;
using Newtonsoft.Json;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.NetworkCalculus.Json;
using Xunit;

namespace Unipi.Nancy.Tests.NetworkCalculus.JsonTests;

/// <summary>
/// Checks that both serializers test that a curve read as <see cref="SubAdditiveCurve"/> is sub-additive, unless their converter is built not to.
/// </summary>
public class SubAdditiveCurveJson
{
    /// <summary>
    /// A step curve, which is not sub-additive, in a document that names it a sub-additive curve.
    /// </summary>
    private static readonly string NotSubAdditive = JsonConvert
        .SerializeObject(new Curve(new StepCurve(5, 2)), new GenericCurveNewtonsoftJsonConverter())
        .Replace("\"type\":\"curve\"", "\"type\":\"subAdditiveCurve\"");

    [Fact]
    public void NewtonsoftJsonRejectsACurveThatIsNotSubAdditive()
    {
        Assert.Throws<InvalidOperationException>(() => JsonConvert.DeserializeObject<Curve>(NotSubAdditive, new GenericCurveNewtonsoftJsonConverter()));
        Assert.Throws<InvalidOperationException>(() => JsonConvert.DeserializeObject<SubAdditiveCurve>(NotSubAdditive, new SubAdditiveCurveNewtonsoftJsonConverter()));
    }

    [Fact]
    public void SystemTextJsonRejectsACurveThatIsNotSubAdditive()
    {
        Assert.Throws<InvalidOperationException>(() => System.Text.Json.JsonSerializer.Deserialize<Curve>(NotSubAdditive));
        Assert.Throws<InvalidOperationException>(() => System.Text.Json.JsonSerializer.Deserialize<SubAdditiveCurve>(NotSubAdditive));
    }

    [Fact]
    public void NewtonsoftJsonReadsItWithoutTheTestWhenAskedTo()
    {
        var asCurve = JsonConvert.DeserializeObject<Curve>(NotSubAdditive, new GenericCurveNewtonsoftJsonConverter(testSubAdditivity: false));
        var asItself = JsonConvert.DeserializeObject<SubAdditiveCurve>(NotSubAdditive, new SubAdditiveCurveNewtonsoftJsonConverter(testSubAdditivity: false));
        Assert.IsType<SubAdditiveCurve>(asCurve);
        Assert.NotNull(asItself);
    }

    [Fact]
    public void SystemTextJsonReadsItWithoutTheTestWhenAskedTo()
    {
        var curveOptions = new System.Text.Json.JsonSerializerOptions { Converters = { new GenericCurveSystemJsonConverter(testSubAdditivity: false) } };
        var itselfOptions = new System.Text.Json.JsonSerializerOptions { Converters = { new SubAdditiveCurveSystemJsonConverter(testSubAdditivity: false) } };
        var asCurve = System.Text.Json.JsonSerializer.Deserialize<Curve>(NotSubAdditive, curveOptions);
        var asItself = System.Text.Json.JsonSerializer.Deserialize<SubAdditiveCurve>(NotSubAdditive, itselfOptions);
        Assert.IsType<SubAdditiveCurve>(asCurve);
        Assert.NotNull(asItself);
    }
}
