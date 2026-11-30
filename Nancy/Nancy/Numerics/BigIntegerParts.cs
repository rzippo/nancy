using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Unipi.Nancy.Numerics;

// Reads small values out of a BigInteger: through its private fields _sign and _bits when their layout is one known here, and through public members otherwise.
// _bits is null exactly when the value is an Int32 other than Int32.MinValue, which _sign then holds; otherwise _sign holds the sign and _bits the magnitude, least significant limb first.
// The limbs are UInt32 up to .NET 10 and nuint from .NET 11.
internal static class BigIntegerParts
{
    internal enum Layout { UInt32Limbs, NativeLimbs, Unknown }

    // Declared before CurrentLayout, which reads it in its initializer: static fields initialize in textual order.
    private static readonly BigInteger[] Samples =
    [
        0, 1, -1, Int32.MaxValue, -(BigInteger)Int32.MaxValue, Int32.MinValue,
        (BigInteger)Int32.MaxValue + 1, -(BigInteger)Int32.MaxValue - 2, (BigInteger)UInt32.MaxValue + 1,
        Int64.MaxValue, -(BigInteger)Int64.MaxValue, Int64.MinValue,
        (BigInteger)UInt64.MaxValue + 1, -((BigInteger)UInt64.MaxValue + 1),
    ];

    // The layout chosen on this runtime; the JIT folds the tests on it, since it is static readonly.
    internal static readonly Layout CurrentLayout = DetectLayout();

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_sign")]
    private static extern ref Int32 SignField(ref BigInteger value);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_bits")]
    private static extern ref UInt32[]? UInt32LimbsField(ref BigInteger value);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_bits")]
    private static extern ref nuint[]? NativeLimbsField(ref BigInteger value);

    // Whether the value is an Int32 other than Int32.MinValue, and that value.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetInt32(BigInteger value, out Int32 result)
    {
        if (CurrentLayout == Layout.UInt32Limbs)
            return TryGetInt32ByUInt32Limbs(value, out result);
        else if (CurrentLayout == Layout.NativeLimbs)
            return TryGetInt32ByNativeLimbs(value, out result);
        else
            return TryGetInt32ByComparison(value, out result);
    }

    // Whether the value is an Int64 other than Int64.MinValue, and that value.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetInt64(BigInteger value, out Int64 result)
    {
        if (CurrentLayout == Layout.UInt32Limbs)
            return TryGetInt64ByUInt32Limbs(value, out result);
        else if (CurrentLayout == Layout.NativeLimbs)
            return TryGetInt64ByNativeLimbs(value, out result);
        else
            return TryGetInt64ByComparison(value, out result);
    }

    // TryGetInt32, read from _sign and _bits as UInt32 limbs; throws MissingFieldException where _bits has another type.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetInt32ByUInt32Limbs(BigInteger value, out Int32 result)
    {
        if (UInt32LimbsField(ref value) is null)
        {
            result = SignField(ref value);
            return true;
        }
        else
        {
            result = 0;
            return false;
        }
    }

    // TryGetInt32, read from _sign and _bits as nuint limbs; throws MissingFieldException where _bits has another type.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetInt32ByNativeLimbs(BigInteger value, out Int32 result)
    {
        if (NativeLimbsField(ref value) is null)
        {
            result = SignField(ref value);
            return true;
        }
        else
        {
            result = 0;
            return false;
        }
    }

    // TryGetInt32, by comparing the value with ±Int32.MaxValue and converting it.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetInt32ByComparison(BigInteger value, out Int32 result)
    {
        if (value.CompareTo((Int64)Int32.MaxValue) <= 0 && value.CompareTo(-(Int64)Int32.MaxValue) >= 0)
        {
            result = (Int32)value;
            return true;
        }
        else
        {
            result = 0;
            return false;
        }
    }

    // TryGetInt64, read from _sign and _bits as UInt32 limbs; throws MissingFieldException where _bits has another type.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetInt64ByUInt32Limbs(BigInteger value, out Int64 result)
    {
        UInt32[]? bits = UInt32LimbsField(ref value);
        Int32 signField = SignField(ref value);
        if (bits is null)
        {
            result = signField;
            return true;
        }
        else if (bits.Length == 1)
        {
            result = signField * (Int64)bits[0];
            return true;
        }
        else if (bits.Length == 2 && bits[1] <= Int32.MaxValue)
        {
            result = signField * (Int64)(((UInt64)bits[1] << 32) | bits[0]);
            return true;
        }
        else
        {
            result = 0;
            return false;
        }
    }

    // TryGetInt64, read from _sign and _bits as 64-bit nuint limbs; throws MissingFieldException where _bits has another type.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetInt64ByNativeLimbs(BigInteger value, out Int64 result)
    {
        nuint[]? bits = NativeLimbsField(ref value);
        Int32 signField = SignField(ref value);
        if (bits is null)
        {
            result = signField;
            return true;
        }
        else if (bits.Length == 1 && (UInt64)bits[0] <= Int64.MaxValue)
        {
            result = signField * (Int64)bits[0];
            return true;
        }
        else
        {
            result = 0;
            return false;
        }
    }

    // TryGetInt64, by comparing the value with ±Int64.MaxValue and converting it.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryGetInt64ByComparison(BigInteger value, out Int64 result)
    {
        if (value.CompareTo(Int64.MaxValue) <= 0 && value.CompareTo(-Int64.MaxValue) >= 0)
        {
            result = (Int64)value;
            return true;
        }
        else
        {
            result = 0;
            return false;
        }
    }

    // The first layout whose reads agree with the comparisons on Samples: UInt32 limbs, then nuint limbs on 64-bit platforms, otherwise Unknown.
    private static Layout DetectLayout()
    {
        if (AgreesByUInt32Limbs())
            return Layout.UInt32Limbs;
        else if (IntPtr.Size == 8 && AgreesByNativeLimbs())
            return Layout.NativeLimbs;
        else
            return Layout.Unknown;
    }

    // Whether the reads as UInt32 limbs bind, and agree with the comparisons on Samples.
    private static bool AgreesByUInt32Limbs()
    {
        try
        {
            foreach (var value in Samples)
            {
                if (TryGetInt32ByUInt32Limbs(value, out var fromLimbs32) != TryGetInt32ByComparison(value, out var fromComparison32) || fromLimbs32 != fromComparison32)
                    return false;
                if (TryGetInt64ByUInt32Limbs(value, out var fromLimbs64) != TryGetInt64ByComparison(value, out var fromComparison64) || fromLimbs64 != fromComparison64)
                    return false;
            }
            return true;
        }
        catch (MissingFieldException)
        {
            return false;
        }
    }

    // Whether the reads as nuint limbs bind, and agree with the comparisons on Samples.
    private static bool AgreesByNativeLimbs()
    {
        try
        {
            foreach (var value in Samples)
            {
                if (TryGetInt32ByNativeLimbs(value, out var fromLimbs32) != TryGetInt32ByComparison(value, out var fromComparison32) || fromLimbs32 != fromComparison32)
                    return false;
                if (TryGetInt64ByNativeLimbs(value, out var fromLimbs64) != TryGetInt64ByComparison(value, out var fromComparison64) || fromLimbs64 != fromComparison64)
                    return false;
            }
            return true;
        }
        catch (MissingFieldException)
        {
            return false;
        }
    }
}
