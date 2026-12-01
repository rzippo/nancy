using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

using Newtonsoft.Json;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Utility;
using Unipi.Nancy.UncheckedInternals;

namespace Unipi.Nancy.Numerics;

/// <summary>
/// Represents a rational number with finite precision, 
/// using <see cref="long"/> for both numerator and denominator.
/// </summary>
/// <remarks>
/// Adapted from <see cref="BigRational"/> with the aim of reducing perfomance impact from the use of <see cref="BigInteger"/>.
/// </remarks>
[Serializable]
[ComVisible(false)]
[JsonObject(MemberSerialization.OptIn)]
[Newtonsoft.Json.JsonConverter(typeof(LongRationalNewtonsoftJsonConverter))]
[System.Text.Json.Serialization.JsonConverter(typeof(LongRationalSystemJsonConverter))]
public struct LongRational : IComparable, IComparable<LongRational>, IEquatable<LongRational>, IToCodeString, IStableHashCode, IToMppgString
{
    #region Static public values

    /// <summary>
    /// A value representing the number 0.
    /// </summary>
    public static LongRational Zero { get; } = new LongRational(0);

    /// <summary>
    /// A value representing the number 1.
    /// </summary>
    public static LongRational One { get; } = new LongRational(1);

    /// <summary>
    /// A value representing the number -1.
    /// </summary>
    public static LongRational MinusOne { get; } = new LongRational(-1);

    /// <summary>
    /// A value representing the number $+\infty$.
    /// </summary>
    public static LongRational PlusInfinity { get; } = new LongRational
    {
        Numerator = 1,
        Denominator = 0
    };

    /// <summary>
    /// A value representing the number $-\infty$.
    /// </summary>
    public static LongRational MinusInfinity { get; } = new LongRational
    {
        Numerator = -1,
        Denominator = 0
    };

    #endregion Static values

    #region Public Properties

    /// <summary>
    /// Returns an integer that indicates the sign of the rational
    /// </summary> 
    /// <returns>
    /// A number that indicates the sign of the rational, as shown in the following table.
    /// <list type="table">
    /// <listheader>
    ///     <term>Number</term>
    ///     <description>Description</description>
    /// </listheader>
    /// <item>
    ///     <term>-1</term>
    ///     <description>The value of this object is negative.</description>
    /// </item>
    /// <item>
    ///     <term>0</term>
    ///     <description>The value of this object is 0 (zero).</description>
    /// </item>
    /// <item>
    ///     <term>1</term>
    ///     <description>The value of this object is positive.</description>
    /// </item>
    /// </list>
    /// </returns>
    public readonly int Sign => Math.Sign(Numerator);

    /// <summary>
    /// The numerator of the rational.
    /// </summary>
    /// <remarks>
    /// This property encodes infinity as well as finite values: check <see cref="IsPlusInfinite"/>/<see cref="IsMinusInfinite"/> before using it, or read the pair through <see cref="TryGetFinite"/>, which forces the check.
    /// </remarks>
    [JsonProperty(PropertyName = "num")]
    public long Numerator { get; private set; }

    /// <summary>
    /// The denominator of the rational.
    /// </summary>
    /// <remarks>
    /// This property encodes infinity as well as finite values: check <see cref="IsPlusInfinite"/>/<see cref="IsMinusInfinite"/> before using it, or read the pair through <see cref="TryGetFinite"/>, which forces the check.
    /// </remarks>
    [JsonProperty(PropertyName = "den")]
    public long Denominator { get; private set; }

    /// <summary>
    /// True if the number is finite.
    /// </summary>
    public readonly bool IsFinite => Denominator != 0;

    /// <summary>
    /// True if the number is infinite.
    /// </summary>
    public readonly bool IsInfinite => Denominator == 0;

    /// <summary>
    /// True if the number is $+\infty$.
    /// </summary>
    public readonly bool IsPlusInfinite => Denominator == 0 && Numerator == 1;

    /// <summary>
    /// True if the number is $-\infty$.
    /// </summary>
    public readonly bool IsMinusInfinite => Denominator == 0 && Numerator == -1;

    /// <summary>
    /// The numerator and denominator, if this value is finite.
    /// </summary>
    /// <returns>
    /// <see langword="false"/> for either infinity, with both <paramref name="numerator"/> and <paramref name="denominator"/> left at their default; <see langword="true"/> otherwise.
    /// </returns>
    public readonly bool TryGetFinite(out long numerator, out long denominator)
    {
        if (IsInfinite)
        {
            numerator = default;
            denominator = default;
            return false;
        }
        numerator = Numerator;
        denominator = Denominator;
        return true;
    }

    /// <summary>
    /// True if the number is 0.
    /// </summary>
    public readonly bool IsZero => this == Zero;

    /// <summary>
    /// True if the number is 1.
    /// </summary>
    public readonly bool IsOne => Denominator == 1 && Numerator == 1;

    /// <summary>
    /// True if the number is $> 0$.
    /// </summary>
    public readonly bool IsPositive => this.Sign > 0;

    /// <summary>
    /// True if the number is $&lt; 0$.
    /// </summary>
    public readonly bool IsNegative => this.Sign < 0;

    /// <summary>
    /// True if the number is an integer.
    /// </summary>
    public readonly bool IsInteger => Denominator == 1;

    #endregion Public Properties

    #region Static members for Internal Support
    [StructLayout(LayoutKind.Explicit)]
    internal struct DoubleUlong
    {
        [FieldOffset(0)]
        public double dbl;
        [FieldOffset(0)]
        public ulong uu;
    }
    private const int DoubleMaxScale = 308;
    private static readonly BigInteger s_bnDoublePrecision = BigInteger.Pow(10, DoubleMaxScale);
    private static readonly BigInteger s_bnDoubleMaxValue = (BigInteger)Double.MaxValue;
    private static readonly BigInteger s_bnDoubleMinValue = (BigInteger)Double.MinValue;

    [StructLayout(LayoutKind.Explicit)]
    internal struct DecimalUInt32
    {
        [FieldOffset(0)]
        public Decimal dec;
        [FieldOffset(0)]
        public int flags;
    }
    private const int DecimalScaleMask = 0x00FF0000;
    private const int DecimalSignMask = unchecked((int)0x80000000);
    private const int DecimalMaxScale = 28;
    private static readonly BigInteger s_bnDecimalPrecision = BigInteger.Pow(10, DecimalMaxScale);
    private static readonly BigInteger s_bnDecimalMaxValue = (BigInteger)Decimal.MaxValue;
    private static readonly BigInteger s_bnDecimalMinValue = (BigInteger)Decimal.MinValue;

    private const String c_solidus = @"/";
    #endregion Static members for Internal Support

    #region Public Instance Methods

    // GetWholePart() and GetFractionPart()
    // 
    // Rational == Whole, Fraction
    //  0/2        ==     0,  0/2
    //  1/2        ==     0,  1/2
    // -1/2        ==     0, -1/2
    //  1/1        ==     1,  0/1
    // -1/1        ==    -1,  0/1
    // -3/2        ==    -1, -1/2
    //  3/2        ==     1,  1/2
    /// <summary>
    /// Divides the rational into its integer and fractional parts. Returns the integer part.
    /// </summary>
    public readonly long GetWholePart()
    {
        if (IsInfinite)
            throw new UndeterminedResultException("Cannot get whole part of an infinite value");
        return Numerator / Denominator;
    }

    /// <summary>
    /// Divides the rational into its integer and fractional parts. Returns the fractional part.
    /// </summary>
    public readonly LongRational GetFractionPart()
    {
        if (IsInfinite)
            throw new UndeterminedResultException("Cannot get fraction part of an infinite value");
        return new LongRational(Numerator % Denominator, Denominator);
    }

    /// <summary>
    /// Returns the largest integer less than or equal to the current rational.
    /// </summary>
    public readonly long Floor()
    {
        var wholePart = GetWholePart();
        var fractionPart = GetFractionPart();

        if (wholePart > 0 || wholePart == 0 && fractionPart >= 0)
        {
            return wholePart;
        }
        else
        {
            if (fractionPart < 0)
                return wholePart - 1;
            else
                return wholePart;
        }
    }

    /// <summary>
    /// Returns the smallest integer greater than or equal to the current rational.
    /// </summary>
    public readonly long Ceil()
    {
        var wholePart = GetWholePart();
        var fractionPart = GetFractionPart();

        if (wholePart > 0 || wholePart == 0 && fractionPart >= 0)
        {
            if (fractionPart > 0)
                return wholePart + 1;
            else
                return wholePart;
        }
        else
        {
            return wholePart;
        }
    }

    /// <summary>
    /// Indicates whether the current instance equals a specified object.
    /// </summary>
    /// <param name="obj">The object to compare with the current instance.</param>
    public override readonly bool Equals(object? obj)
    {
        if (obj == null)
            return false;

        if (!(obj is LongRational))
            return false;
        return this.Equals((LongRational)obj);
    }

    /// <summary>
    /// Returns a hash code for this rational number.
    /// </summary>
    public override readonly int GetHashCode()
    {
        return (Numerator, Denominator).GetHashCode();
    }
    
    /// <summary>
    /// A stable hashcode.
    /// </summary>
    public readonly int GetStableHashCode()
    {
        return (Numerator, Denominator).GetStableHashCode();
    }

    // IComparable
    /// <inheritdoc cref="CompareTo(LongRational)" path="/remarks"/>
    readonly int IComparable.CompareTo(object? obj)
    {
        if (obj == null)
            return 1;
        if (!(obj is LongRational))
            throw new ArgumentException("Argument must be of type LongRational", nameof(obj));
        return Compare(this, (LongRational)obj);
    }

    // IComparable<Rational>
    /// <summary>
    /// Compares this instance to a specified <see cref="LongRational"/> and returns an indication of their relative values.
    /// </summary>
    /// <param name="other">The rational to compare with this instance.</param>
    /// <remarks>
    /// Stronger than the interface requires: the result is exactly $-1$, $0$ or $1$, never another value of the same sign.
    /// Callers may therefore use it as a sign, rather than only testing it against zero.
    /// </remarks>
    public readonly int CompareTo(LongRational other)
    {
        return Compare(this, other);
    }

    // Object.ToString
    /// <summary>
    /// Converts the value of this instance to its equivalent string representation.
    /// </summary>
    public override readonly String ToString()
    {
        StringBuilder ret = new StringBuilder();
        ret.Append(Numerator.ToString("R", CultureInfo.InvariantCulture));
        if (Denominator != 1)
        {
            ret.Append(c_solidus);
            ret.Append(Denominator.ToString("R", CultureInfo.InvariantCulture));
        }

        return ret.ToString();
    }

    /// <summary>
    /// Returns a string containing C# code to create this LongRational.
    /// Useful to copy and paste from a debugger into another test or notebook for further investigation.
    /// </summary>
    public readonly string ToCodeString(bool formatted = false, int indentation = 0)
    {
        if (Denominator == 1)
            return Numerator.ToString();

        var sb = new StringBuilder();
        sb.Append("new LongRational(");
        sb.Append(Numerator.ToString());
        sb.Append(", ");
        sb.Append(Denominator.ToString());
        sb.Append(")");

        return sb.ToString();
    }

    /// <summary>
    /// Return a string containing code to create an equivalent of this LongRational in a (min,+) playground.
    /// </summary>
    public readonly string ToMppgString()
    {
        if (IsPlusInfinite)
            return "+inf";
        else if (IsMinusInfinite)
            return "-inf";
        else if (IsInteger)
            return Numerator.ToString();
        else
            return $"{Numerator.ToString()}/{Denominator.ToString()}";
    }

    // IEquatable<Rational>
    // a/b = c/d, iff ad = bc
    /// <summary>
    /// Indicates whether the current instance equals a specified <see cref="LongRational"/>
    /// </summary>
    /// <param name="other">The rational to compare with the current instance.</param>
    public readonly Boolean Equals(LongRational other)
    {
        // values are normalized, so equal values have the same numerator and denominator
        return Numerator == other.Numerator && Denominator == other.Denominator;
    }

    #endregion Public Instance Methods

    #region Constructors

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="numerator">The numerator.</param>
    /// <param name="denominator">The denominator.</param>
    /// <exception cref="UndeterminedResultException">Thrown when the operation cannot be completed.</exception>
    public LongRational(int numerator, int denominator = 1)
    {
        if (denominator == 0)
        {
            if (numerator < 0)
                Numerator = -1;
            else if (numerator > 0)
                Numerator = 1;
            else
                throw new UndeterminedResultException("Zero over zero");

            Denominator = 0;
        }
        else if (numerator == 0)
        {
            // 0/m -> 0/1
            Numerator = 0;
            Denominator = 1;
        }
        else if (denominator < 0)
        {
            Numerator = -numerator;
            Denominator = -denominator;
        }
        else
        {
            Numerator = numerator;
            Denominator = denominator;
        }

        Simplify();
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="numerator">The numerator.</param>
    /// <param name="denominator">The denominator.</param>
    /// <exception cref="UndeterminedResultException">Thrown when the operation cannot be completed.</exception>
    public LongRational(long numerator, long denominator = 1)
    {
        if (denominator == 0)
        {
            if (numerator < 0)
                Numerator = -1;
            else if (numerator > 0)
                Numerator = 1;
            else
                throw new UndeterminedResultException("Zero over zero");

            Denominator = 0;
        }
        else if (numerator == 0)
        {
            // 0/m -> 0/1
            Numerator = 0;
            Denominator = 1;
        }
        else if (denominator < 0)
        {
            Numerator = -numerator;
            Denominator = -denominator;
        }
        else
        {
            Numerator = numerator;
            Denominator = denominator;
        }

        Simplify();
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="numerator">The numerator.</param>
    public LongRational(long numerator)
    {
        Numerator = numerator;
        Denominator = 1;
    }

    /// <summary>
    /// Constructs a rational from the shortest round-trippable decimal representation of the given double.
    /// </summary>
    public LongRational(Double value)
    {
        var (numerator, denominator) = value.GetRationalParts();
        AssignRationalParts(
            numerator,
            denominator,
            nameof(Double),
            value.ToString("G", CultureInfo.InvariantCulture)
        );
    }

    /// <summary>
    /// Constructs a rational from the shortest round-trippable decimal representation of the given float.
    /// </summary>
    public LongRational(Single value)
    {
        var (numerator, denominator) = value.GetRationalParts();
        AssignRationalParts(
            numerator,
            denominator,
            nameof(Single),
            value.ToString("G", CultureInfo.InvariantCulture)
        );
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <remarks>
    /// The Decimal type represents floating point numbers exactly, with no rounding error.
    /// Values such as <c>0.1</c> in Decimal are actually representable, and convert cleanly to LongRational as <c>1/10</c>.
    /// </remarks>
    public LongRational(decimal value)
    {
        var (numerator, denominator) = value.GetRationalParts();
        var gcd = BigInteger.GreatestCommonDivisor(numerator, denominator);
        if (gcd > 1) {
            numerator /= gcd;
            denominator /= gcd;
        }
        
        if(numerator.GetByteCount() > sizeof(long) ||  denominator.GetByteCount() > sizeof(long))
            throw new OverflowException($"Decimal {value} cannot be represented exactly as LongRational.");
        
        Numerator = (long) numerator;
        Denominator = (long) denominator;
    }

    /// <summary>
    /// Constructs the rational $whole + numerator / denominator$, reduced and with a positive denominator.
    /// </summary>
    /// <param name="whole">The whole part.</param>
    /// <param name="numerator">The numerator.</param>
    /// <param name="denominator">The denominator.</param>
    /// <remarks>
    /// The value is that sum whatever the sign of each part: a negative denominator changes the sign of the fraction alone, so <c>new LongRational(1, 1, -2)</c> is $1/2$.
    /// </remarks>
    /// <exception cref="DivideByZeroException">The denominator is zero.</exception>
    /// <exception cref="OverflowException">$whole \cdot denominator + numerator$ is outside the Int64 range, or the denominator is negative and that sum or the denominator has no Int64 opposite.</exception>
    public LongRational(long whole, long numerator, long denominator)
    {
        if (denominator == 0)
            throw new DivideByZeroException();
        else
        {
            // whole + n/d = (whole·d + n)/d, with the sign moved to the numerator before normalizing.
            var sum = whole * denominator + numerator;
            if (denominator < 0)
                this = new LongRational(-sum, -denominator);
            else
                this = new LongRational(sum, denominator);
        }
    }

    #endregion Constructors

    #region Public Static Methods

    /// <summary>
    /// The absolute value of the number.
    /// </summary>
    public static LongRational Abs(LongRational r)
    {
        return (r.Numerator < 0 ? new LongRational(Math.Abs(r.Numerator), r.Denominator) : r);
    }

    /// <summary>
    /// The opposite of the number.
    /// </summary>
    public static LongRational Negate(LongRational r)
    {
        return new LongRational(-r.Numerator, r.Denominator);
    }

    /// <summary>
    /// The inverse of the number.
    /// </summary>
    public static LongRational Invert(LongRational r)
    {
        return new LongRational(r.Denominator, r.Numerator);
    }

    /// <summary>
    /// The sum of the two numbers.
    /// </summary>
    public static LongRational Add(LongRational x, LongRational y)
    {
        return x + y;
    }

    /// <summary>
    /// The difference of the two numbers.
    /// </summary>
    public static LongRational Subtract(LongRational x, LongRational y)
    {
        return x - y;
    }


    /// <summary>
    /// The product of the two numbers.
    /// </summary>
    public static LongRational Multiply(LongRational x, LongRational y)
    {
        return x * y;
    }

    /// <summary>
    /// The division of the two numbers.
    /// </summary>
    public static LongRational Divide(LongRational dividend, LongRational divisor)
    {
        return dividend / divisor;
    }

    /// <summary>
    /// The remainder of the two numbers.
    /// </summary>
    public static LongRational Remainder(LongRational dividend, LongRational divisor)
    {
        return dividend % divisor;
    }

    /// <summary>
    /// Performs a division with remainder.
    /// </summary>
    /// <param name="dividend">The dividend.</param>
    /// <param name="divisor">The divisor.</param>
    /// <param name="remainder">The remainder resulting from the division.</param>
    /// <returns>The integer quotient, as a rational.</returns>
    /// <exception cref="UndeterminedResultException">Either operand is infinite.</exception>
    /// <exception cref="DivideByZeroException">The divisor is zero.</exception>
    public static LongRational DivRem(LongRational dividend, LongRational divisor, out LongRational remainder)
    {
        if (dividend.IsInfinite || divisor.IsInfinite)
            throw new UndeterminedResultException("Modulus with an infinite rational involved is undetermined.");
        if (divisor == LongRational.Zero)
            throw new DivideByZeroException("Divisor must be non-zero.");

        // a/b / c/d  == (ad)/(bc)
        // a/b % c/d  == (ad % bc)/bd

        // (ad) and (bc) need to be calculated for both the division and the remainder operations.
        long ad = dividend.Numerator * divisor.Denominator;
        long bc = dividend.Denominator * divisor.Numerator;
        long bd = dividend.Denominator * divisor.Denominator;

        remainder = new LongRational(ad % bc, bd);
        return new LongRational(ad / bc);
    }

    /// <summary>
    /// Computes the power <paramref name="baseValue"/>^<paramref name="exponent"/>
    /// </summary>
    /// <param name="baseValue">The base value.</param>
    /// <param name="exponent">The exponent.</param>
    /// <exception cref="ArgumentException">Thrown when the operation cannot be completed.</exception>
    public static LongRational Pow(LongRational baseValue, long exponent)
    {
        if (exponent == 0)
        {
            // 0^0 -> 1
            // n^0 -> 1
            return LongRational.One;
        }
        else if (exponent < 0)
        {
            if (baseValue == LongRational.Zero)
            {
                throw new ArgumentException("cannot raise zero to a negative power", nameof(baseValue));
            }
            // n^(-e) -> (1/n)^e
            baseValue = LongRational.Invert(baseValue);
            exponent = -exponent;
        }

        LongRational result = baseValue;
        while (exponent > 1)
        {
            result = result * baseValue;
            exponent--;
        }

        return result;
    }

    /// <summary>
    /// The LCD is the least common multiple of the two denominators.  
    /// For instance, the LCD of $\frac{1}{2}, \frac{1}{4}$ is 4 because the least common multiple of 2 and 4 is 4.  
    /// Likewise, the LCD of $\frac{1}{2}, \frac{1}{3}$ is 6.
    /// </summary>
    /// <remarks>
    /// To find the LCD:
    /// <list type="number">
    ///     <item> Find the Greatest Common Divisor (GCD) of the denominators </item>
    ///     <item> Multiply the denominators together </item>
    ///     <item> Divide the product of the denominators by the GCD </item>
    /// </list>
    /// </remarks>
    /// <returns>The least common denominator, as a <see cref="BigInteger"/>, since it can be beyond the range of a long.</returns>
    public static BigInteger LeastCommonDenominator(LongRational x, LongRational y)
    {
        // LCD( a/b, c/d ) == (bd) / gcd(b,d)
        return (x.Denominator / GreatestCommonDivisor(x.Denominator, y.Denominator)) * (BigInteger)y.Denominator;
    }

    /// <summary>
    /// Greatest Common Divisor of the two numbers.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    public static LongRational GreatestCommonDivisor(LongRational a, LongRational b)
    {
        a = Abs(a);
        b = Abs(b);
        while (b != 0)
        {
            LongRational temp = b;
            b = a % b;
            a = temp;
        }
        return a;
    }

    /// <summary>
    /// Greatest Common Divisor of the two numbers.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    public static long GreatestCommonDivisor(long a, long b)
    {
        a = Math.Abs(a);
        b = Math.Abs(b);
        while (b != 0)
        {
            long temp = b;
            b = a % b;
            a = temp;
        }
        return a;
    }

    /// <summary>
    /// Least Common Multiple of the two numbers.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    public static LongRational LeastCommonMultiple(LongRational a, LongRational b)
    {
        a = Abs(a);
        b = Abs(b);
        return (a / LongRational.GreatestCommonDivisor(a, b)) * b;
    }

    /// <summary>
    /// Compares two values and returns an integer that indicates
    /// whether the first value is less than, equal to, or greater than the second value.
    /// </summary>
    /// <param name="left">The first value to compare.</param>
    /// <param name="right">The second value to compare.</param>
    /// <returns>
    /// A signed integer that indicates the relative values of <paramref name="left"/> and <paramref name="right"/>, 
    /// as shown in the following table.
    /// <list type="table">
    /// <listheader>
    ///     <term>Value</term>
    ///     <description>Condition</description>
    /// </listheader>
    /// <item>
    ///     <term>Less than zero</term>
    ///     <description><paramref name="left"/> is less than <paramref name="right"/>.</description>
    /// </item>
    /// <item>
    ///     <term>Zero</term>
    ///     <description><paramref name="left"/> equals <paramref name="right"/>.</description>
    /// </item>
    /// <item>
    ///     <term>Greater than zero</term>
    ///     <description><paramref name="left"/> is greater than <paramref name="right"/>.</description>
    /// </item>
    /// </list>
    /// The result is exactly $-1$, $0$ or $1$.
    /// </returns>
    public static int Compare(LongRational left, LongRational right)
    {
        if (left.IsInfinite || right.IsInfinite)
        {
            //I will call int.CompareTo with adapted parameters to delegate knowledge about return values
            if (left.IsInfinite && right.IsInfinite)
                return Math.Sign(left.Sign.CompareTo(right.Sign));
            else
            {
                //An infinite value is always bigger in absolute value
                if (left.IsInfinite)
                {
                    return left.Sign;                        
                }
                else
                {
                    return -right.Sign;
                }
            }
        }
        else
        {
            // a/b = c/d, iff ad = bc
            return Math.Sign((left.Numerator * right.Denominator).CompareTo(right.Numerator * left.Denominator));
        }
    }

    /// <summary>
    /// Max of the two numbers.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    public static LongRational Max(LongRational a, LongRational b) => a > b ? a : b;

    /// <summary>
    /// Max of the three numbers.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <param name="c">The third operand.</param>
    public static LongRational Max(LongRational a, LongRational b, LongRational c) => Max(a, Max(b, c));    //good enough

    /// <summary>
    /// Max of a set of numbers.
    /// </summary>
    public static LongRational Max(params LongRational[] values) => values.Aggregate(Max);

    /// <summary>
    /// Max of a set of numbers.
    /// </summary>
    public static LongRational Max(IEnumerable<LongRational> values) => values.Aggregate(Max);

    /// <summary>
    /// Min of the two numbers.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    public static LongRational Min(LongRational a, LongRational b) => a > b ? b : a;

    /// <summary>
    /// Min of the three numbers.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <param name="c">The third operand.</param>
    public static LongRational Min(LongRational a, LongRational b, LongRational c) => Min(a, Min(b, c));

    /// <summary>
    /// Min of a set of numbers.
    /// </summary>
    public static LongRational Min(params LongRational[] values) => values.Aggregate(Min);

    /// <summary>
    /// Min of a set of numbers.
    /// </summary>
    public static LongRational Min(IEnumerable<LongRational> values) => values.Aggregate(Min);

    #endregion Public Static Methods

    #region Operator Overloads

    /// <inheritdoc />
    public static bool operator ==(LongRational x, LongRational y)
    {
        // Shortcut common comparisons to infinite
        if (y.IsPlusInfinite)
            return x.IsPlusInfinite;
        if (y.IsMinusInfinite)
            return x.IsMinusInfinite;

        // values are normalized, so equal values have the same numerator and denominator
        return x.Numerator == y.Numerator && x.Denominator == y.Denominator;
    }

    /// <inheritdoc />
    public static bool operator !=(LongRational x, LongRational y)
    {
        return x.Numerator != y.Numerator || x.Denominator != y.Denominator;
    }

    /// <inheritdoc />
    public static bool operator <(LongRational x, LongRational y)
    {
        return Compare(x, y) < 0;
    }

    /// <inheritdoc />
    public static bool operator <=(LongRational x, LongRational y)
    {
        return Compare(x, y) <= 0;
    }

    /// <inheritdoc />
    public static bool operator >(LongRational x, LongRational y)
    {
        return Compare(x, y) > 0;
    }

    /// <inheritdoc />
    public static bool operator >=(LongRational x, LongRational y)
    {
        return Compare(x, y) >= 0;
    }

    /// <inheritdoc />
    public static LongRational operator +(LongRational r)
    {
        return r;
    }

    /// <inheritdoc cref="Negate(LongRational)"/>
    public static LongRational operator -(LongRational r)
    {
        if (r == PlusInfinity)
            return MinusInfinity;
        if (r == MinusInfinity)
            return PlusInfinity;

        return new LongRational(-r.Numerator, r.Denominator);
    }

    /// <inheritdoc />
    public static LongRational operator ++(LongRational r)
    {
        if (r.IsInfinite)
            return r;

        return r + LongRational.One;
    }

    /// <inheritdoc />
    public static LongRational operator --(LongRational r)
    {
        if (r.IsInfinite)
            return r;

        return r - LongRational.One;
    }

    /// <inheritdoc cref="Add(LongRational, LongRational)"/>
    public static LongRational operator +(LongRational r1, LongRational r2)
    {
        if (r1.IsInfinite || r2.IsInfinite)
        {
            if (r1.IsInfinite && r2.IsInfinite)
            {
                if (r1.Sign == r2.Sign)
                    return r1;
                else
                    throw new UndeterminedResultException("Cannot sum opposite infinities");
            }
            else
            {
                return r1.IsInfinite ? r1 : r2;
            }
        }
        else
        {
            // a/b + c/d  == (ad + bc)/bd
            return new LongRational((r1.Numerator * r2.Denominator) + (r1.Denominator * r2.Numerator), (r1.Denominator * r2.Denominator));
        }
    }

    /// <inheritdoc cref="Subtract(LongRational, LongRational)"/>
    public static LongRational operator -(LongRational r1, LongRational r2)
    {
        return r1 + (-r2);
    }

    /// <inheritdoc cref="Multiply(LongRational, LongRational)"/>
    public static LongRational operator *(LongRational r1, LongRational r2)
    {
        if (r1.IsZero || r2.IsZero)
        {
            return Zero;
        }
        else if (r1.IsInfinite || r2.IsInfinite)
        {
            return r1.Sign == r2.Sign ? PlusInfinity : MinusInfinity;
        }
        else
        {
            // a/b * c/d  == (ac)/(bd)
            return new LongRational((r1.Numerator * r2.Numerator), (r1.Denominator * r2.Denominator));
        }
    }

    /// <inheritdoc cref="Divide(LongRational, LongRational)"/>
    public static LongRational operator /(LongRational r1, LongRational r2)
    {
        if (r1.IsZero || r2.IsZero)
        {
            if (r1.IsZero && r2.IsZero)
            {
                throw new UndeterminedResultException("Zero over zero");
            }
            else if (r1.IsZero)
            {
                return Zero;
            }
            else
            {
                throw new DivideByZeroException();
            }
        }
        else if (r1.IsInfinite || r2.IsInfinite)
        {
            if (r1.IsInfinite && r2.IsInfinite)
            {
                throw new UndeterminedResultException("Infinity over infinity");
            }
            else if (r1.IsInfinite)
            {
                return r1 * r2.Sign;
            }
            else
            {
                return Zero;
            }
        }
        else
        {
            // a/b / c/d  == (ad)/(bc)
            return new LongRational((r1.Numerator * r2.Denominator), (r1.Denominator * r2.Numerator));
        }
    }

    /// <inheritdoc cref="Remainder(LongRational, LongRational)"/>
    public static LongRational operator %(LongRational r1, LongRational r2)
    {
        if (r1.IsInfinite || r2.IsInfinite)
            throw new UndeterminedResultException("Modulus with an infinite rational involved is undetermined.");

        // a/b % c/d  == (ad % bc)/bd
        return new LongRational((r1.Numerator * r2.Denominator) % (r1.Denominator * r2.Numerator), (r1.Denominator * r2.Denominator));
    }
    #endregion Operator Overloads

    #region explicit conversions from Rational

    /// <summary>
    /// Truncates the rational to a <see cref="SByte"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator SByte(LongRational value)
    {
        return (SByte)(value.Numerator / value.Denominator);
    }

    /// <summary>
    /// Truncates the rational to a <see cref="UInt16"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator UInt16(LongRational value)
    {
        return (UInt16)(value.Numerator / value.Denominator);
    }

    /// <summary>
    /// Truncates the rational to a <see cref="UInt32"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator UInt32(LongRational value)
    {
        return (UInt32)(value.Numerator / value.Denominator);
    }

    /// <summary>
    /// Truncates the rational to a <see cref="UInt64"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator UInt64(LongRational value)
    {
        return (UInt64)(value.Numerator / value.Denominator);
    }

    /// <summary>
    /// Truncates the rational to a <see cref="Byte"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator Byte(LongRational value)
    {
        return (Byte)(value.Numerator / value.Denominator);
    }

    /// <summary>
    /// Truncates the rational to a <see cref="Int16"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator Int16(LongRational value)
    {
        return (Int16)(value.Numerator / value.Denominator);
    }

    /// <summary>
    /// Truncates the rational to a <see cref="Int32"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator Int32(LongRational value)
    {
        return (Int32)(value.Numerator / value.Denominator);
    }

    /// <summary>
    /// Truncates the rational to a <see cref="Int64"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator Int64(LongRational value)
    {
        return (Int64)(value.Numerator / value.Denominator);
    }

    /// <summary>
    /// Truncates the rational to a <see cref="BigInteger"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator BigInteger(LongRational value)
    {
        return (BigInteger)(value.Numerator / value.Denominator);
    }

    /// <summary>
    /// Converts the rational to a <see cref="Single"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator Single(LongRational value)
    {
        // The Single value type represents a single-precision 32-bit number with
        // values ranging from negative 3.402823e38 to positive 3.402823e38      
        // values that do not fit into this range are returned as Infinity
        return (Single)((Double)value);
    }

    /// <summary>
    /// Converts the rational to a <see cref="Double"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator Double(LongRational value)
    {
        // The Double value type represents a double-precision 64-bit number with
        // values ranging from -1.79769313486232e308 to +1.79769313486232e308
        // values that do not fit into this range are returned as +/-Infinity
        if (SafeCastToDouble(value.Numerator) && SafeCastToDouble(value.Denominator))
        {
            return (Double)value.Numerator / (Double)value.Denominator;
        }

        // scale the numerator to preseve the fraction part through the integer division
        BigInteger denormalized = (value.Numerator * s_bnDoublePrecision) / value.Denominator;
        if (denormalized.IsZero)
            return (value.Sign < 0) ? BitConverter.Int64BitsToDouble(unchecked((long)0x8000000000000000)) : 0d; // underflow to -+0

        Double result = 0;
        bool isDouble = false;
        int scale = DoubleMaxScale;

        while (scale > 0)
        {
            if (!isDouble)
            {
                if (SafeCastToDouble(denormalized))
                {
                    result = (Double)denormalized;
                    isDouble = true;
                }
                else
                {
                    denormalized = denormalized / 10;
                }
            }
            result = result / 10;
            scale--;
        }

        if (!isDouble)
            return (value.Sign < 0) ? Double.NegativeInfinity : Double.PositiveInfinity;
        else
            return result;
    }

    /// <summary>
    /// Converts the rational to a <see cref="Decimal"/>
    /// </summary>
    /// <param name="value">The rational to convert.</param>
    public static explicit operator Decimal(LongRational value)
    {
        if (value.IsInfinite)
        {
            if (value.IsPositive)
                throw new InvalidConversionException("Attempt to convert +infinity to decimal");
            else
                throw new InvalidConversionException("Attempt to convert -infinity to decimal");
        }

        // The Decimal value type represents decimal numbers ranging
        // from +79,228,162,514,264,337,593,543,950,335 to -79,228,162,514,264,337,593,543,950,335
        // the binary representation of a Decimal value is of the form, ((-2^96 to 2^96) / 10^(0 to 28))
        if (SafeCastToDecimal(value.Numerator) && SafeCastToDecimal(value.Denominator))
        {
            return (Decimal)value.Numerator / (Decimal)value.Denominator;
        }

        // scale the numerator to preseve the fraction part through the integer division
        BigInteger denormalized = (value.Numerator * s_bnDecimalPrecision) / value.Denominator;
        if (denormalized.IsZero)
        {
            return Decimal.Zero; // underflow - fraction is too small to fit in a decimal
        }
        for (int scale = DecimalMaxScale; scale >= 0; scale--)
        {
            if (!SafeCastToDecimal(denormalized))
            {
                denormalized = denormalized / 10;
            }
            else
            {
                DecimalUInt32 dec = new DecimalUInt32();
                dec.dec = (Decimal)denormalized;
                dec.flags = (dec.flags & ~DecimalScaleMask) | (scale << 16);
                return dec.dec;
            }
        }
        throw new OverflowException("Value was either too large or too small for a Decimal.");
    }
    #endregion explicit conversions from Rational

    #region implicit conversions to Rational

    /// <summary>
    /// Converts a <see cref="SByte"/> to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The integer value to convert.</param>
    public static implicit operator LongRational(SByte value)
    {
        return new LongRational((long)value);
    }

    /// <summary>
    /// Converts a <see cref="UInt16"/> to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The integer value to convert.</param>
    public static implicit operator LongRational(UInt16 value)
    {
        return new LongRational((long)value);
    }

    /// <summary>
    /// Converts a <see cref="UInt32"/> to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The integer value to convert.</param>
    public static implicit operator LongRational(UInt32 value)
    {
        return new LongRational((long)value);
    }

    /// <summary>
    /// Converts a <see cref="UInt64"/> to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The integer value to convert.</param>
    public static implicit operator LongRational(UInt64 value)
    {
        return new LongRational((long)value);
    }

    /// <summary>
    /// Converts a <see cref="Byte"/> to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The integer value to convert.</param>
    public static implicit operator LongRational(Byte value)
    {
        return new LongRational((long)value);
    }

    /// <summary>
    /// Converts a <see cref="Int16"/> to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The integer value to convert.</param>
    public static implicit operator LongRational(Int16 value)
    {
        return new LongRational((long)value);
    }

    /// <summary>
    /// Converts a <see cref="Int32"/> to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The integer value to convert.</param>
    public static implicit operator LongRational(Int32 value)
    {
        return new LongRational((long)value);
    }

    /// <summary>
    /// Converts a <see cref="Int64"/> to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The integer value to convert.</param>
    public static implicit operator LongRational(Int64 value)
    {
        return new LongRational((long)value);
    }

    /// <summary>
    /// Converts a <see cref="BigInteger"/> to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The integer value to convert.</param>
    public static implicit operator LongRational(BigInteger value)
    {
        return new LongRational((long)value);
    }

    /// <summary>
    /// Converts a single-precision floating-point number to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The floating-point value to convert.</param>
    public static implicit operator LongRational(Single value)
    {
        return new LongRational((Double)value);
    }

    /// <summary>
    /// Converts a double-precision floating-point number to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The floating-point value to convert.</param>
    public static implicit operator LongRational(Double value)
    {
        return new LongRational(value);
    }

    /// <summary>
    /// Converts a decimal number to a <see cref="LongRational"/>
    /// </summary>
    /// <param name="value">The decimal value to convert.</param>
    public static implicit operator LongRational(Decimal value)
    {
        return new LongRational(value);
    }

    #endregion implicit conversions to Rational

    #region instance helper methods

    /// <summary>
    /// Simplifies the rational, making it irreducible.
    /// This should be called during construction, existing Rational are assumed to be irreducible.
    /// </summary>
    private void Simplify()
    {
        // * if the numerator is {0, +1, -1} then the fraction is already reduced
        // * if the denominator is {+1} then the fraction is already reduced
        if (Numerator == 0)
            Denominator = 1;
        else if (Numerator is 1 or -1)
            return;
        else if (Denominator == 1)
            return;
        // early exit for identical parts
        else if (Math.Abs(Numerator) == Denominator)
        {
            Numerator = Numerator > 0 ? 1 : -1;
            Denominator = 1;
        }
        else
        {
            var gcd = GreatestCommonDivisor(Numerator, Denominator);
            if (gcd > BigInteger.One)
            {
                Numerator /= gcd;
                Denominator /= gcd;
            }
        }
    }

    private void AssignRationalParts(BigInteger numerator, BigInteger denominator, string valueType, string valueText)
    {
        if (!SafeCastToInt64(numerator) || !SafeCastToInt64(denominator))
            throw new OverflowException($"{valueType} {valueText} cannot be represented exactly as LongRational.");

        Numerator = (long) numerator;
        Denominator = (long) denominator;
        Simplify();
    }

    #endregion instance helper methods

    #region static helper methods
    private static bool SafeCastToDouble(BigInteger value)
    {
        return s_bnDoubleMinValue <= value && value <= s_bnDoubleMaxValue;
    }

    private static bool SafeCastToDecimal(BigInteger value)
    {
        return s_bnDecimalMinValue <= value && value <= s_bnDecimalMaxValue;
    }

    private static bool SafeCastToInt64(BigInteger value)
    {
        return long.MinValue <= value && value <= long.MaxValue;
    }

    private static void SplitDoubleIntoParts(double dbl, out int sign, out int exp, out ulong man, out bool isFinite)
    {
        DoubleUlong du;
        du.uu = 0;
        du.dbl = dbl;

        sign = 1 - ((int)(du.uu >> 62) & 2);
        man = du.uu & 0x000FFFFFFFFFFFFF;
        exp = (int)(du.uu >> 52) & 0x7FF;
        if (exp == 0)
        {
            // Denormalized number.
            isFinite = true;
            if (man != 0)
                exp = -1074;
        }
        else if (exp == 0x7FF)
        {
            // NaN or Infinite.
            isFinite = false;
            exp = Int32.MaxValue;
        }
        else
        {
            isFinite = true;
            man |= 0x0010000000000000; // mask in the implied leading 53rd significand bit
            exp -= 1075;
        }
    }

    private static double GetDoubleFromParts(int sign, int exp, ulong man)
    {
        DoubleUlong du;
        du.dbl = 0;

        if (man == 0)
        {
            du.uu = 0;
        }
        else
        {
            // Normalize so that 0x0010 0000 0000 0000 is the highest bit set
            int cbitShift = CbitHighZero(man) - 11;
            if (cbitShift < 0)
                man >>= -cbitShift;
            else
                man <<= cbitShift;

            // Move the point to just behind the leading 1: 0x001.0 0000 0000 0000
            // (52 bits) and skew the exponent (by 0x3FF == 1023)
            exp += 1075;

            if (exp >= 0x7FF)
            {
                // Infinity
                du.uu = 0x7FF0000000000000;
            }
            else if (exp <= 0)
            {
                // Denormalized
                exp--;
                if (exp < -52)
                {
                    // Underflow to zero
                    du.uu = 0;
                }
                else
                {
                    du.uu = man >> -exp;
                }
            }
            else
            {
                // Mask off the implicit high bit
                du.uu = (man & 0x000FFFFFFFFFFFFF) | ((ulong)exp << 52);
            }
        }

        if (sign < 0)
        {
            du.uu |= 0x8000000000000000;
        }

        return du.dbl;
    }

    private static int CbitHighZero(ulong uu)
    {
        if ((uu & 0xFFFFFFFF00000000) == 0)
            return 32 + CbitHighZero((uint)uu);
        return CbitHighZero((uint)(uu >> 32));
    }

    private static int CbitHighZero(uint u)
    {
        if (u == 0)
            return 32;

        int cbit = 0;
        if ((u & 0xFFFF0000) == 0)
        {
            cbit += 16;
            u <<= 16;
        }
        if ((u & 0xFF000000) == 0)
        {
            cbit += 8;
            u <<= 8;
        }
        if ((u & 0xF0000000) == 0)
        {
            cbit += 4;
            u <<= 4;
        }
        if ((u & 0xC0000000) == 0)
        {
            cbit += 2;
            u <<= 2;
        }
        if ((u & 0x80000000) == 0)
            cbit += 1;
        return cbit;
    }

    #endregion static helper methods
}
