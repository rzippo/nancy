using System;
using System.Collections.Generic;
using System.Numerics;
using Unipi.Nancy.Numerics;
using Xunit;

namespace Unipi.Nancy.Tests.Numerics;

public class BigIntegerPartsTests
{
    // Values around the bounds of Int32, UInt32, Int64 and UInt64, with both signs, and a few beyond.
    public static IEnumerable<object[]> BoundaryValues()
    {
        BigInteger[] magnitudes =
        [
            0, 1, 2,
            (BigInteger)Int32.MaxValue - 1, Int32.MaxValue, (BigInteger)Int32.MaxValue + 1, (BigInteger)Int32.MaxValue + 2,
            (BigInteger)UInt32.MaxValue - 1, UInt32.MaxValue, (BigInteger)UInt32.MaxValue + 1, (BigInteger)UInt32.MaxValue + 2,
            (BigInteger)Int64.MaxValue - 1, Int64.MaxValue, (BigInteger)Int64.MaxValue + 1, (BigInteger)Int64.MaxValue + 2,
            (BigInteger)UInt64.MaxValue - 1, UInt64.MaxValue, (BigInteger)UInt64.MaxValue + 1, (BigInteger)UInt64.MaxValue + 2,
            BigInteger.Pow(2, 96) + 5, BigInteger.Pow(2, 128) - 1,
        ];
        foreach (var magnitude in magnitudes)
        {
            yield return [magnitude];
            if (!magnitude.IsZero)
                yield return [-magnitude];
        }
    }

    [Fact]
    public void LayoutIsTheOneOfThisRuntime()
    {
        var expected = Environment.Version.Major <= 10
            ? BigIntegerParts.Layout.UInt32Limbs
            : IntPtr.Size == 8 ? BigIntegerParts.Layout.NativeLimbs : BigIntegerParts.Layout.Unknown;
        Assert.Equal(expected, BigIntegerParts.CurrentLayout);
    }

    [Theory]
    [MemberData(nameof(BoundaryValues))]
    public void TryGetInt32IsTheInt32OtherThanMinValue(BigInteger value)
    {
        bool expected = BigInteger.Abs(value) <= Int32.MaxValue;

        Assert.Equal(expected, BigIntegerParts.TryGetInt32ByComparison(value, out var fromComparison));
        Assert.Equal(expected, BigIntegerParts.TryGetInt32(value, out var fromCurrent));
        if (expected)
        {
            Assert.Equal(value, fromComparison);
            Assert.Equal(value, fromCurrent);
        }

        if (BigIntegerParts.CurrentLayout == BigIntegerParts.Layout.UInt32Limbs)
        {
            Assert.Equal(expected, BigIntegerParts.TryGetInt32ByUInt32Limbs(value, out var fromLimbs));
            if (expected)
                Assert.Equal(value, fromLimbs);
            Assert.Throws<MissingFieldException>(() => BigIntegerParts.TryGetInt32ByNativeLimbs(value, out _));
        }
        else if (BigIntegerParts.CurrentLayout == BigIntegerParts.Layout.NativeLimbs)
        {
            Assert.Equal(expected, BigIntegerParts.TryGetInt32ByNativeLimbs(value, out var fromLimbs));
            if (expected)
                Assert.Equal(value, fromLimbs);
            Assert.Throws<MissingFieldException>(() => BigIntegerParts.TryGetInt32ByUInt32Limbs(value, out _));
        }
    }

    [Theory]
    [MemberData(nameof(BoundaryValues))]
    public void TryGetInt64IsTheInt64OtherThanMinValue(BigInteger value)
    {
        bool expected = BigInteger.Abs(value) <= Int64.MaxValue;

        Assert.Equal(expected, BigIntegerParts.TryGetInt64ByComparison(value, out var fromComparison));
        Assert.Equal(expected, BigIntegerParts.TryGetInt64(value, out var fromCurrent));
        if (expected)
        {
            Assert.Equal(value, fromComparison);
            Assert.Equal(value, fromCurrent);
        }

        if (BigIntegerParts.CurrentLayout == BigIntegerParts.Layout.UInt32Limbs)
        {
            Assert.Equal(expected, BigIntegerParts.TryGetInt64ByUInt32Limbs(value, out var fromLimbs));
            if (expected)
                Assert.Equal(value, fromLimbs);
            Assert.Throws<MissingFieldException>(() => BigIntegerParts.TryGetInt64ByNativeLimbs(value, out _));
        }
        else if (BigIntegerParts.CurrentLayout == BigIntegerParts.Layout.NativeLimbs)
        {
            Assert.Equal(expected, BigIntegerParts.TryGetInt64ByNativeLimbs(value, out var fromLimbs));
            if (expected)
                Assert.Equal(value, fromLimbs);
            Assert.Throws<MissingFieldException>(() => BigIntegerParts.TryGetInt64ByUInt32Limbs(value, out _));
        }
    }
}
