using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Numerics;
using Newtonsoft.Json;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.NetworkCalculus.Json;
using Unipi.Nancy.Numerics;
using Xunit;

namespace Unipi.Nancy.Tests.Numerics;

/// <summary>
/// Checks that both serializers write the same document for rationals beyond the range of <see cref="int"/> and <see cref="long"/>, and read it back.
/// </summary>
public class RationalJsonRange
{
    /// <summary>
    /// Numerator and denominator of rationals that fit in <see cref="long"/> but not all in <see cref="int"/>.
    /// </summary>
    public static IEnumerable<object[]> LongCases() =>
    [
        ["5000000000", "1"],
        ["-5000000000", "1"],
        ["9223372036854775807", "1"],
        ["-9223372036854775807", "1"],
        ["5000000001", "3"],
        ["1", "5000000001"],
    ];

    /// <summary>
    /// Numerator and denominator of rationals that do not fit in <see cref="long"/>.
    /// </summary>
    public static IEnumerable<object[]> BigCases() =>
    [
        ["10000000000000000000000001", "1"],
        ["-10000000000000000000000001", "1"],
        ["10000000000000000000000001", "7"],
        ["1", "10000000000000000000000003"],
    ];

    public static IEnumerable<object[]> AllCases()
    {
        foreach (var c in LongCases())
            yield return c;
        foreach (var c in BigCases())
            yield return c;
    }

    private static BigRational Big(string num, string den)
        => new BigRational(BigInteger.Parse(num), BigInteger.Parse(den));

    private static Rational Of(string num, string den)
    {
        #if BIG_RATIONAL
        return new Rational(BigInteger.Parse(num), BigInteger.Parse(den));
        #else
        return new Rational(long.Parse(num), long.Parse(den));
        #endif
    }

    #if BIG_RATIONAL
    [Theory]
    [MemberData(nameof(AllCases))]
    #else
    [Theory]
    [MemberData(nameof(LongCases))]
    #endif
    public void NewtonsoftJsonReadsBackARational(string num, string den)
    {
        var value = Of(num, den);
        Assert.Equal(value, JsonConvert.DeserializeObject<Rational>(JsonConvert.SerializeObject(value)));
    }

    #if BIG_RATIONAL
    [Theory]
    [MemberData(nameof(AllCases))]
    #else
    [Theory]
    [MemberData(nameof(LongCases))]
    #endif
    public void BothSerializersWriteARationalAlike(string num, string den)
    {
        var value = Of(num, den);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(value), JsonConvert.SerializeObject(value));
    }

    [Theory]
    [MemberData(nameof(AllCases))]
    public void NewtonsoftJsonReadsBackABigRational(string num, string den)
    {
        var value = Big(num, den);
        Assert.Equal(value, JsonConvert.DeserializeObject<BigRational>(JsonConvert.SerializeObject(value)));
    }

    [Theory]
    [MemberData(nameof(AllCases))]
    public void BothSerializersWriteABigRationalAlike(string num, string den)
    {
        var value = Big(num, den);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(value), JsonConvert.SerializeObject(value));
    }

    [Theory]
    [MemberData(nameof(LongCases))]
    public void NewtonsoftJsonReadsBackALongRational(string num, string den)
    {
        var value = new LongRational(long.Parse(num), long.Parse(den));
        Assert.Equal(value, JsonConvert.DeserializeObject<LongRational>(JsonConvert.SerializeObject(value)));
    }

    [Theory]
    [MemberData(nameof(LongCases))]
    public void BothSerializersWriteALongRationalAlike(string num, string den)
    {
        var value = new LongRational(long.Parse(num), long.Parse(den));
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(value), JsonConvert.SerializeObject(value));
    }

    /// <summary>
    /// Integers beyond <see cref="long"/> written as JSON numbers, as Newtonsoft.Json wrote them before it wrote them as strings.
    /// </summary>
    [Theory]
    [InlineData("10000000000000000000000001", "10000000000000000000000001", "1")]
    [InlineData("-10000000000000000000000001", "-10000000000000000000000001", "1")]
    [InlineData("{\"num\":10000000000000000000000001,\"den\":7}", "10000000000000000000000001", "7")]
    [InlineData("{\"num\":1,\"den\":10000000000000000000000003}", "1", "10000000000000000000000003")]
    public void BothSerializersReadABigRationalWrittenAsNumbers(string serialization, string num, string den)
    {
        var value = Big(num, den);
        Assert.Equal(value, JsonConvert.DeserializeObject<BigRational>(serialization));
        Assert.Equal(value, System.Text.Json.JsonSerializer.Deserialize<BigRational>(serialization));
        #if BIG_RATIONAL
        Assert.Equal(Of(num, den), JsonConvert.DeserializeObject<Rational>(serialization));
        Assert.Equal(Of(num, den), System.Text.Json.JsonSerializer.Deserialize<Rational>(serialization));
        #endif
    }

    /// <summary>
    /// Cultures whose negative sign is not the ASCII hyphen-minus.
    /// </summary>
    public static IEnumerable<object[]> CultureCases() =>
    [
        ["fa-IR"],
        ["ar-SA"],
        ["sv-SE"],
    ];

    private static T InCulture<T>(string culture, Func<T> action)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        try
        {
            return action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [MemberData(nameof(CultureCases))]
    public void BothSerializersWriteANegativeBigRationalAlikeInAnyCulture(string culture)
    {
        foreach (var value in new[] { Big("-10000000000000000000000000000001", "1"), Big("-10000000000000000000000000000001", "7") })
        {
            var system = InCulture(culture, () => System.Text.Json.JsonSerializer.Serialize(value));
            Assert.Equal(JsonConvert.SerializeObject(value), system);
            Assert.Equal(value, InCulture(culture, () => System.Text.Json.JsonSerializer.Deserialize<BigRational>(system)));
            Assert.Equal(value, InCulture(culture, () => JsonConvert.DeserializeObject<BigRational>(system)));
        }
    }

    #if BIG_RATIONAL
    [Theory]
    [MemberData(nameof(CultureCases))]
    public void BothSerializersWriteANegativeRationalAlikeInAnyCulture(string culture)
    {
        foreach (var value in new[] { Of("-10000000000000000000000000000001", "1"), Of("-10000000000000000000000000000001", "7") })
        {
            var system = InCulture(culture, () => System.Text.Json.JsonSerializer.Serialize(value));
            Assert.Equal(JsonConvert.SerializeObject(value, new RationalNewtonsoftJsonConverter()), system);
            Assert.Equal(value, InCulture(culture, () => System.Text.Json.JsonSerializer.Deserialize<Rational>(system)));
            Assert.Equal(value, InCulture(culture, () => JsonConvert.DeserializeObject<Rational>(system, new RationalNewtonsoftJsonConverter())));
        }
    }
    #endif

    /// <summary>
    /// Rational types that read an integer written as a string.
    /// </summary>
    public static IEnumerable<Type> StringRationalTypes()
    {
        yield return typeof(BigRational);
        #if BIG_RATIONAL
        yield return typeof(Rational);
        #endif
    }

    public static IEnumerable<object[]> IntegerInAStringCases()
    {
        foreach (var type in StringRationalTypes())
            foreach (var culture in new[] { "en-US", "fa-IR", "ar-SA" })
                foreach (var number in new[] { "-5", "+5", "-10000000000000000000000000000001" })
                    yield return [type, culture, $"\"{number}\"", number.TrimStart('+')];
    }

    /// <summary>
    /// An integer in a string, read as the same integer written as a JSON number.
    /// </summary>
    [Theory]
    [MemberData(nameof(IntegerInAStringCases))]
    public void BothSerializersReadAnIntegerInAStringInAnyCulture(Type rationalType, string culture, string serialization, string number)
    {
        var expected = JsonConvert.DeserializeObject(number, rationalType);
        Assert.Equal(expected, InCulture(culture, () => System.Text.Json.JsonSerializer.Deserialize(serialization, rationalType)));
        Assert.Equal(expected, InCulture(culture, () => JsonConvert.DeserializeObject(serialization, rationalType)));
    }

    public static IEnumerable<object[]> PaddedIntegerInAStringCases()
    {
        foreach (var type in StringRationalTypes())
            foreach (var document in new[] { "\" 5\"", "\"5 \"", "\"\\t5\"", "\"- 5\"" })
                yield return [type, document];
    }

    [Theory]
    [MemberData(nameof(PaddedIntegerInAStringCases))]
    public void BothSerializersRejectAnIntegerInAStringWithWhiteSpace(Type rationalType, string serialization)
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize(serialization, rationalType));
        Assert.ThrowsAny<JsonException>(() => JsonConvert.DeserializeObject(serialization, rationalType));
    }

    /// <summary>
    /// An integer beyond <see cref="decimal"/>, which System.Text.Json reads only from its digits.
    /// </summary>
    private const string BeyondDecimal = "123456789012345678901234567890";

    public static IEnumerable<object[]> SplitCases()
    {
        foreach (var document in new[] { BeyondDecimal, $"{{\"num\":{BeyondDecimal},\"den\":7}}", $"{{\"num\":1,\"den\":{BeyondDecimal}}}" })
            for (var split = 1; split < document.Length; split++)
                yield return [document, split];
    }

    /// <summary>
    /// A document a reader holds in two segments, split at every position.
    /// </summary>
    [Theory]
    [MemberData(nameof(SplitCases))]
    public void SystemTextJsonReadsABigRationalSplitAcrossSegments(string serialization, int split)
    {
        Assert.Equal(System.Text.Json.JsonSerializer.Deserialize<BigRational>(serialization), ReadSplit<BigRational>(serialization, split));
        #if BIG_RATIONAL
        Assert.Equal(System.Text.Json.JsonSerializer.Deserialize<Rational>(serialization), ReadSplit<Rational>(serialization, split));
        #endif
    }

    private static T? ReadSplit<T>(string serialization, int split)
    {
        var bytes = Encoding.UTF8.GetBytes(serialization);
        var first = new Segment(bytes.AsMemory(0, split));
        var last = first.Append(bytes.AsMemory(split));
        var reader = new System.Text.Json.Utf8JsonReader(new ReadOnlySequence<byte>(first, 0, last, last.Memory.Length));
        return System.Text.Json.JsonSerializer.Deserialize<T>(ref reader);
    }

    private class Segment : ReadOnlySequenceSegment<byte>
    {
        public Segment(ReadOnlyMemory<byte> memory)
        {
            Memory = memory;
        }

        public Segment Append(ReadOnlyMemory<byte> memory)
        {
            var next = new Segment(memory) { RunningIndex = RunningIndex + Memory.Length };
            Next = next;
            return next;
        }
    }

    [Fact]
    public void NewtonsoftJsonReadsBackAPointBeyondInt32()
    {
        var point = new Point(5_000_000_000L, 1);
        var read = JsonConvert.DeserializeObject<Point>(JsonConvert.SerializeObject(point))!;
        Assert.Equal(point.Time, read.Time);
        Assert.Equal(point.Value, read.Value);
    }

    [Fact]
    public void NewtonsoftJsonReadsBackACurveBeyondInt32()
    {
        var curve = new RateLatencyServiceCurve(5_000_000_000L, 3);
        var converter = new GenericCurveNewtonsoftJsonConverter();
        var read = JsonConvert.DeserializeObject<Curve>(JsonConvert.SerializeObject(curve, converter), converter);
        Assert.True(curve.Equivalent(read!));
    }
}
