using System.Collections.Generic;
using Newtonsoft.Json;
using Unipi.Nancy.Numerics;
using Xunit;

namespace Unipi.Nancy.Tests.Numerics;

/// <summary>
/// Checks the JSON format of <see cref="Interval"/>, its type and its four defining fields, in Newtonsoft.Json and System.Text.Json.
/// </summary>
public class IntervalJson
{
    public static List<(Interval Interval, string Serialization)> IntervalSerializationPairs =
    [
        (Interval.ClosedOpen(0, 3), "{\"type\":\"interval\",\"lower\":0,\"upper\":3,\"isLowerIncluded\":true,\"isUpperIncluded\":false}"),
        (Interval.OpenClosed(1, 3), "{\"type\":\"interval\",\"lower\":1,\"upper\":3,\"isLowerIncluded\":false,\"isUpperIncluded\":true}"),
        (Interval.Closed(2, 2), "{\"type\":\"interval\",\"lower\":2,\"upper\":2,\"isLowerIncluded\":true,\"isUpperIncluded\":true}"),
        (Interval.Open(new Rational(1, 3), new Rational(5, 2)), "{\"type\":\"interval\",\"lower\":{\"num\":1,\"den\":3},\"upper\":{\"num\":5,\"den\":2},\"isLowerIncluded\":false,\"isUpperIncluded\":false}"),
        (Interval.UnboundedAbove(0, isLowerIncluded: false), "{\"type\":\"interval\",\"lower\":0,\"upper\":{\"num\":1,\"den\":0},\"isLowerIncluded\":false,\"isUpperIncluded\":false}"),
        (Interval.UnboundedBelow(5), "{\"type\":\"interval\",\"lower\":{\"num\":-1,\"den\":0},\"upper\":5,\"isLowerIncluded\":false,\"isUpperIncluded\":true}"),
    ];

    public static IEnumerable<object[]> IntervalSerializationTestCases()
        => IntervalSerializationPairs.ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(IntervalSerializationTestCases))]
    public void NewtonsoftJsonWritesTheDefiningFields(Interval interval, string serialization)
    {
        Assert.Equal(serialization, JsonConvert.SerializeObject(interval));
    }

    [Theory]
    [MemberData(nameof(IntervalSerializationTestCases))]
    public void SystemTextJsonWritesTheDefiningFields(Interval interval, string serialization)
    {
        Assert.Equal(serialization, System.Text.Json.JsonSerializer.Serialize(interval));
    }

    [Theory]
    [MemberData(nameof(IntervalSerializationTestCases))]
    public void NewtonsoftJsonReadsTheDefiningFields(Interval interval, string serialization)
    {
        Assert.Equal(interval, JsonConvert.DeserializeObject<Interval>(serialization));
    }

    [Theory]
    [MemberData(nameof(IntervalSerializationTestCases))]
    public void SystemTextJsonReadsTheDefiningFields(Interval interval, string serialization)
    {
        Assert.Equal(interval, System.Text.Json.JsonSerializer.Deserialize<Interval>(serialization));
    }

    [Theory]
    [InlineData("{\"type\":\"interval\",\"upper\":3,\"isLowerIncluded\":true,\"isUpperIncluded\":false}")]
    [InlineData("{\"type\":\"interval\",\"lower\":0,\"isLowerIncluded\":true,\"isUpperIncluded\":false}")]
    [InlineData("{\"type\":\"interval\",\"lower\":0,\"upper\":3,\"isUpperIncluded\":false}")]
    [InlineData("{\"type\":\"interval\",\"lower\":0,\"upper\":3,\"isLowerIncluded\":true}")]
    [InlineData("{\"type\":\"interval\",\"lower\":{\"num\":1,\"den\":0},\"isLowerIncluded\":true,\"isUpperIncluded\":true}")]
    [InlineData("{\"type\":\"interval\",\"upper\":{\"num\":-1,\"den\":0},\"isLowerIncluded\":true,\"isUpperIncluded\":true}")]
    [InlineData("{\"lower\":0,\"upper\":3,\"isLowerIncluded\":true,\"isUpperIncluded\":false}")]
    public void NewtonsoftJsonRejectsAMissingField(string serialization)
    {
        Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<Interval>(serialization));
    }

    [Theory]
    [InlineData("{\"type\":\"interval\",\"upper\":3,\"isLowerIncluded\":true,\"isUpperIncluded\":false}")]
    [InlineData("{\"type\":\"interval\",\"lower\":0,\"isLowerIncluded\":true,\"isUpperIncluded\":false}")]
    [InlineData("{\"type\":\"interval\",\"lower\":0,\"upper\":3,\"isUpperIncluded\":false}")]
    [InlineData("{\"type\":\"interval\",\"lower\":0,\"upper\":3,\"isLowerIncluded\":true}")]
    [InlineData("{\"type\":\"interval\",\"lower\":{\"num\":1,\"den\":0},\"isLowerIncluded\":true,\"isUpperIncluded\":true}")]
    [InlineData("{\"type\":\"interval\",\"upper\":{\"num\":-1,\"den\":0},\"isLowerIncluded\":true,\"isUpperIncluded\":true}")]
    [InlineData("{\"lower\":0,\"upper\":3,\"isLowerIncluded\":true,\"isUpperIncluded\":false}")]
    public void SystemTextJsonRejectsAMissingField(string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Interval>(serialization));
    }

    /// <summary>
    /// Values of <c>type</c> other than the type of an interval.
    /// </summary>
    public static IEnumerable<object[]> OtherTypeCases() =>
    [
        ["\"point\""],
        ["\"x\""],
        ["5"],
        ["null"],
        ["{}"],
        ["[]"],
    ];

    private static string WithType(string type)
        => "{\"type\":" + type + ",\"lower\":0,\"upper\":3,\"isLowerIncluded\":true,\"isUpperIncluded\":false}";

    [Theory]
    [MemberData(nameof(OtherTypeCases))]
    public void NewtonsoftJsonRejectsAnotherType(string type)
    {
        Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<Interval>(WithType(type)));
    }

    [Theory]
    [MemberData(nameof(OtherTypeCases))]
    public void SystemTextJsonRejectsAnotherType(string type)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Interval>(WithType(type)));
    }

    [Fact]
    public void NewtonsoftJsonReadsNullAsANullableInterval()
    {
        Assert.Null(JsonConvert.DeserializeObject<Interval?>("null"));
        Assert.Throws<JsonSerializationException>(() => JsonConvert.DeserializeObject<Interval>("null"));
    }

    [Fact]
    public void SystemTextJsonReadsNullAsANullableInterval()
    {
        Assert.Null(System.Text.Json.JsonSerializer.Deserialize<Interval?>("null"));
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Interval>("null"));
    }

    [Fact]
    public void NewtonsoftJsonReadsThroughTheConstructor()
    {
        Assert.Throws<System.ArgumentException>(() => JsonConvert.DeserializeObject<Interval>("{\"type\":\"interval\",\"lower\":3,\"upper\":0,\"isLowerIncluded\":true,\"isUpperIncluded\":true}"));
    }

    [Fact]
    public void SystemTextJsonReadsThroughTheConstructor()
    {
        Assert.Throws<System.ArgumentException>(() => System.Text.Json.JsonSerializer.Deserialize<Interval>("{\"type\":\"interval\",\"lower\":3,\"upper\":0,\"isLowerIncluded\":true,\"isUpperIncluded\":true}"));
    }

    [Fact]
    public void SystemTextJsonReadsThroughTheConstructorWhenPopulating()
    {
        var options = new System.Text.Json.JsonSerializerOptions
        {
            PreferredObjectCreationHandling = System.Text.Json.Serialization.JsonObjectCreationHandling.Populate
        };
        Assert.Throws<System.ArgumentException>(() => System.Text.Json.JsonSerializer.Deserialize<IntervalHolder>("{\"Interval\":{\"type\":\"interval\",\"lower\":3,\"upper\":0,\"isLowerIncluded\":true,\"isUpperIncluded\":true}}", options));
    }

    /// <summary>
    /// An object holding an interval, which System.Text.Json can populate in place.
    /// </summary>
    public class IntervalHolder
    {
        public Interval Interval { get; set; } = Interval.Closed(0, 1);
    }
}
