using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Numerics;
using Xunit;

namespace Unipi.Nancy.Tests.Numerics;

/// <summary>
/// Checks that both serializers read a rational written as a decimal number, and reject a malformed one with their JSON exception.
/// </summary>
public class RationalJsonMalformed
{
    private static readonly Type[] RationalTypes = [typeof(Rational), typeof(BigRational), typeof(LongRational)];

    private static IEnumerable<object[]> ForEachType(IEnumerable<string> documents)
    {
        foreach (var type in RationalTypes)
            foreach (var document in documents)
                yield return [type, document];
    }

    public static IEnumerable<object[]> MalformedCases() => ForEachType(
    [
        "true",
        "[]",
        "\"x\"",
        "{\"num\":\"x\",\"den\":1}",
        "{\"num\":1,\"den\":\"x\"}",
        "{\"num\":true,\"den\":1}",
        "{\"num\":[],\"den\":1}",
        "{\"num\":{},\"den\":1}",
        "{\"num\":1.5,\"den\":2}",
        "{\"num\":1,\"den\":2.5}",
    ]);

    [Theory]
    [MemberData(nameof(MalformedCases))]
    public void NewtonsoftJsonRejectsAMalformedRational(Type rationalType, string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject(serialization, rationalType));
    }

    [Theory]
    [MemberData(nameof(MalformedCases))]
    public void SystemTextJsonRejectsAMalformedRational(Type rationalType, string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize(serialization, rationalType));
    }

    /// <summary>
    /// Integers a <see cref="LongRational"/> cannot hold.
    /// </summary>
    public static IEnumerable<object[]> OutOfRangeCases()
    {
        string[] documents =
        [
            "100000000000000000000",
            "1e20",
            "1e30",
            "{\"num\":100000000000000000000,\"den\":1}",
            "{\"num\":1,\"den\":100000000000000000000}",
        ];
        foreach (var document in documents)
        {
            yield return [typeof(LongRational), document];
            #if !BIG_RATIONAL
            yield return [typeof(Rational), document];
            #endif
        }
    }

    [Theory]
    [MemberData(nameof(OutOfRangeCases))]
    public void NewtonsoftJsonRejectsARationalOutOfRange(Type rationalType, string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject(serialization, rationalType));
    }

    [Theory]
    [MemberData(nameof(OutOfRangeCases))]
    public void SystemTextJsonRejectsARationalOutOfRange(Type rationalType, string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize(serialization, rationalType));
    }

    /// <summary>
    /// Decimal numbers, with the numerator and denominator of the rational each one is.
    /// </summary>
    public static IEnumerable<object[]> DecimalCases()
    {
        (string document, long num, long den)[] cases =
        [
            ("1.5", 3, 2),
            ("-2.25", -9, 4),
            ("0.1", 1, 10),
            ("2.0", 2, 1),
            ("1e3", 1000, 1),
            ("1E-2", 1, 100),
        ];
        foreach (var type in RationalTypes)
            foreach (var (document, num, den) in cases)
                yield return [type, document, num, den];
    }

    private static object Of(Type rationalType, long num, long den)
    {
        if (rationalType == typeof(BigRational))
            return new BigRational(num, den);
        if (rationalType == typeof(LongRational))
            return new LongRational(num, den);
        return new Rational(num, den);
    }

    [Theory]
    [MemberData(nameof(DecimalCases))]
    public void NewtonsoftJsonReadsADecimalNumber(Type rationalType, string serialization, long num, long den)
    {
        Assert.Equal(Of(rationalType, num, den), JsonConvert.DeserializeObject(serialization, rationalType));
    }

    [Theory]
    [MemberData(nameof(DecimalCases))]
    public void SystemTextJsonReadsADecimalNumber(Type rationalType, string serialization, long num, long den)
    {
        Assert.Equal(Of(rationalType, num, den), System.Text.Json.JsonSerializer.Deserialize(serialization, rationalType));
    }

    /// <summary>
    /// A decimal with more digits than a <see cref="double"/> keeps, read exactly by Newtonsoft.Json when it parses floats as decimals, as System.Text.Json reads it.
    /// </summary>
    [Fact]
    public void NewtonsoftJsonReadsALongDecimalExactlyWhenAskedTo()
    {
        const string serialization = "0.123456789012345678";
        var expected = new Rational(123456789012345678L, 1000000000000000000L);
        var settings = new JsonSerializerSettings { FloatParseHandling = FloatParseHandling.Decimal };
        Assert.Equal(expected, JsonConvert.DeserializeObject<Rational>(serialization, settings));
        Assert.Equal(expected, System.Text.Json.JsonSerializer.Deserialize<Rational>(serialization));
    }

    public static IEnumerable<object[]> MalformedPointCases() =>
    [
        ["{\"type\":\"point\",\"time\":\"x\",\"value\":1}"],
        ["{\"type\":\"point\",\"time\":true,\"value\":1}"],
        ["{\"type\":\"point\",\"time\":[],\"value\":1}"],
        ["{\"type\":\"point\",\"time\":1,\"value\":{\"num\":1.5,\"den\":2}}"],
    ];

    [Theory]
    [MemberData(nameof(MalformedPointCases))]
    public void NewtonsoftJsonRejectsAPointWithAMalformedRational(string serialization)
    {
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject<Point>(serialization));
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject<Element>(serialization));
    }

    [Theory]
    [MemberData(nameof(MalformedPointCases))]
    public void SystemTextJsonRejectsAPointWithAMalformedRational(string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Point>(serialization));
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<Element>(serialization));
    }
}
