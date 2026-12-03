using System.Collections.Generic;
using System.Text.Json;
using Unipi.Nancy.Numerics;
using Xunit;

namespace Unipi.Nancy.Tests.Numerics.BigRationalTests;

/// <summary>
/// Checks that BigRational serializes with System.Text.Json as Rational does, see <see cref="Unipi.Nancy.Tests.Numerics.RationalTests.SystemJsonTests"/>.
/// </summary>
public class SystemJsonTests
{
    public static List<(int numerator, int denominator, string serialization)> SerializeFinitePairs = new()
    {
        (1, 2, "{\"num\":1,\"den\":2}"),
        (2, 1, "2"),
        (-1, 2, "{\"num\":-1,\"den\":2}"),
        (-2, 1, "-2"),
    };

    public static IEnumerable<object[]> CoherencyTestCases()
    {
        foreach (var (numerator, denominator, _) in SerializeFinitePairs)
        {
            yield return new object[] { new BigRational(numerator, denominator) };
        }
    }

    [Theory]
    [MemberData(nameof(CoherencyTestCases))]
    public void Coherency(BigRational rational)
    {
        string serialization = JsonSerializer.Serialize(rational);
        var deserialized = JsonSerializer.Deserialize<BigRational>(serialization);

        Assert.Equal(rational, deserialized);
    }
    
    public static IEnumerable<object[]> SerializeFiniteTestCases()
    {
        foreach (var (numerator, denominator, serialization) in SerializeFinitePairs)
        {
            yield return new object[] { numerator, denominator, serialization };
        }
    }
    
    [Theory]
    [MemberData(nameof(SerializeFiniteTestCases))]
    public void SerializeFinite(int numerator, int denominator, string expected)
    {
        BigRational value = new BigRational(numerator, denominator);
        string serialization = JsonSerializer.Serialize(value);

        Assert.Equal(expected, serialization);
    }

    public static List<(int numerator, int denominator, string serialization)> DeserializeFinitePairs = new()
    {
        (1, 2, "{\"num\":1,\"den\":2}"),
        (2, 1, "{\"num\":2,\"den\":1}"),
        (2, 1, "2"),
        (-1, 2, "{\"num\":-1,\"den\":2}"),
        (-2, 1, "{\"num\":-2,\"den\":1}"),
        (-2, 1, "-2"),
    };

    public static IEnumerable<object[]> DeserializeFiniteTestCases()
    {
        foreach (var (numerator, denominator, serialization) in DeserializeFinitePairs)
        {
            yield return new object[] { numerator, denominator, serialization };
        }
    }
    
    [Theory]
    [MemberData(nameof(DeserializeFiniteTestCases))]
    public void DeserializeFinite(int expectedNum, int expectedDen, string serialization)
    {
        BigRational deserialized = JsonSerializer.Deserialize<BigRational>(serialization);

        Assert.True(deserialized.IsFinite);
        Assert.Equal(expectedNum, deserialized.Numerator);
        Assert.Equal(expectedDen, deserialized.Denominator);
    }

    [Fact]
    public void SerializePlusInfinite()
    {
        BigRational value = BigRational.PlusInfinity;
        string expected = "{\"num\":1,\"den\":0}";

        string serialization = JsonSerializer.Serialize(value);

        Assert.Equal(expected, serialization);
    }

    [Fact]
    public void DeserializePlusInfinite()
    {
        string serialization = "{\"num\":1,\"den\":0}";

        BigRational deserialized = JsonSerializer.Deserialize<BigRational>(serialization);

        Assert.True(deserialized.IsInfinite);
        Assert.Equal(BigRational.PlusInfinity, deserialized);
    }

    [Fact]
    public void SerializeMinusInfinite()
    {
        BigRational value = BigRational.MinusInfinity;
        string expected = "{\"num\":-1,\"den\":0}";

        string serialization = JsonSerializer.Serialize(value);

        Assert.Equal(expected, serialization);
    }

    [Fact]
    public void DeserializeMinusInfinite()
    {
        string serialization = "{\"num\":-1,\"den\":0}";

        BigRational deserialized = JsonSerializer.Deserialize<BigRational>(serialization);

        Assert.True(deserialized.IsInfinite);
        Assert.Equal(BigRational.MinusInfinity, deserialized);
    }

    public static IEnumerable<object[]> SimplifiedSerializationCases()
    {
        var testCases = new (object value, string expected)[]
        {
            (new BigRational(4, 1), "4"),
            (
                new []{new BigRational(4, 1), new BigRational(5, 1)},
                "[4, 5]"
            ),
            (
                new []{new BigRational(4, 1), new BigRational(5, 2)},
                "[4, {\"num\":5, \"den\":2}]"
            ),
            (
                new { a = new BigRational(4, 1), b = new BigRational(5, 2)},
                "{\"a\": 4, \"b\": {\"num\":5, \"den\":2} }"
            )
        };

        foreach (var (value, expected) in testCases)
        {
            yield return new object[] {value, expected.Replace(" ","")};
        }
    }

    [Theory]
    [MemberData(nameof(SimplifiedSerializationCases))]
    public void SimplifiedSerialization(object value, string expected)
    {
        var serialization = JsonSerializer.Serialize(value);
        Assert.Equal(expected, serialization);
    }

    [Fact]
    public void DeserializeExplicitNullThrowsWithName()
    {
        var ex = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<BigRational>("null"));
        Assert.Equal("BigRational cannot be deserialized: JSON value is null.", ex.Message);
    }

    [Fact]
    public void DeserializeNumberBeyondDecimalRangeThrowsJsonException()
    {
        // 400 significant digits and a fraction, too large for int/long/decimal and not an integer, so every parse in the Number branch fails and the fallback message path is what is under test here.
        var overflowing = "1" + new string('0', 400) + ".5";

        var ex = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<BigRational>(overflowing));

        Assert.Contains("Could not parse BigRational from:", ex.Message);
        Assert.Contains(overflowing, ex.Message);
    }
}