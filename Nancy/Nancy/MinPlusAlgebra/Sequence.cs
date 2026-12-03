using System.Threading;
using System.Threading.Tasks;
using System.Runtime.ExceptionServices;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using Newtonsoft.Json;
using Unipi.Nancy.MinPlusAlgebra.Json;
using Unipi.Nancy.Numerics;
using Unipi.Nancy.Utility;

#if DO_LOG
using NLog;
using System.Diagnostics;
#endif

namespace Unipi.Nancy.MinPlusAlgebra;

/// <summary>
/// A piecewise affine function with a limited support, defined between <see cref="DefinedFrom"/> and <see cref="DefinedUntil"/>.
/// Both ends can be either inclusive or exclusive.
/// </summary>
/// <docs position="2"/>
[JsonObject(MemberSerialization = MemberSerialization.OptIn)]
[Newtonsoft.Json.JsonConverter(typeof(SequenceNewtonsoftJsonConverter))]
[System.Text.Json.Serialization.JsonConverter(typeof(SequenceSystemJsonConverter))]
public sealed class Sequence : IEquatable<Sequence>, IStableHashCode, IToCodeString, IToMppgString
{
    #if DO_LOG
    private static Logger logger = LogManager.GetCurrentClassLogger();
    #endif

    #region Properties

    /// <summary>
    /// Elements representing the sequence in uninterrupted time order.
    /// Points and open segments alternate, and each element begins where the preceding one ends.
    /// Either kind may occur first or last, determining whether that endpoint is included.
    /// </summary>
    [JsonProperty(PropertyName = "elements")]
    [JsonPropertyName("elements")]
    public IReadOnlyList<Element> Elements => _elements;

    /// <summary>The storage of <see cref="Elements"/>.</summary>
    private readonly ReadOnlyElementList _elements;

    /// <summary>
    /// The elements of <see cref="Elements"/> as a span, without copying.
    /// </summary>
    public ReadOnlySpan<Element> AsSpan() => _elements.AsSpan();

    /// <summary>
    /// The elements of <see cref="Elements"/> as a read-only memory region, without copying.
    /// </summary>
    /// <remarks>Unlike the span of <see cref="AsSpan"/>, it can be kept in a field, captured by a lambda or held across an await.</remarks>
    public ReadOnlyMemory<Element> AsMemory() => _elements.AsMemory();

    /// <summary>
    /// <see cref="Elements"/> with its own type, whose indexer reads the array without an interface call.
    /// </summary>
    internal ReadOnlyElementList ElementList => _elements;

    /// <summary>
    /// Left endpoint of the support of the sequence.
    /// Can be either inclusive or exclusive, see <see cref="IsLeftClosed"/> or <see cref="IsLeftOpen"/>.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Rational DefinedFrom => Elements.First().StartTime;

    /// <summary>
    /// Right endpoint of the support of the sequence.
    /// Can be either inclusive or exclusive, see <see cref="IsRightClosed"/> or <see cref="IsRightOpen"/>.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Rational DefinedUntil => Elements.Last().EndTime;

    /// <summary>
    /// Length of the support of the sequence.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Rational Length => DefinedUntil - DefinedFrom;

    /// <summary>
    /// Number of points and segments composing the sequence.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int Count => Elements.Count;

    /// <summary>
    /// True if all elements of the sequence are finite.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsFinite => KnownProperties.Get(ref _isFinite, this, static self => self.ComputeIsFinite());

    /// <summary>Computes <see cref="IsFinite"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsFinite() => AsSpan().IsFinite();

    /// <summary>Cached value of <see cref="IsFinite"/>.</summary>
    internal Lazy<bool>? _isFinite;

    /// <summary>
    /// True if all elements of the sequence are infinite.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsInfinite => KnownProperties.Get(ref _isInfinite, this, static self => self.ComputeIsInfinite());

    /// <summary>Computes <see cref="IsInfinite"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsInfinite() => AsSpan().IsInfinite();

    /// <summary>Cached value of <see cref="IsInfinite"/>.</summary>
    internal Lazy<bool>? _isInfinite;

    /// <summary>
    /// True if all elements of the sequence are plus infinite.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsPlusInfinite => KnownProperties.Get(ref _isPlusInfinite, this, static self => self.ComputeIsPlusInfinite());

    /// <summary>Computes <see cref="IsPlusInfinite"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsPlusInfinite() => AsSpan().IsPlusInfinite();

    /// <summary>Cached value of <see cref="IsPlusInfinite"/>.</summary>
    internal Lazy<bool>? _isPlusInfinite;

    /// <summary>
    /// True if all elements of the sequence are minus infinite.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsMinusInfinite => KnownProperties.Get(ref _isMinusInfinite, this, static self => self.ComputeIsMinusInfinite());

    /// <summary>Computes <see cref="IsMinusInfinite"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsMinusInfinite() => AsSpan().IsMinusInfinite();

    /// <summary>Cached value of <see cref="IsMinusInfinite"/>.</summary>
    internal Lazy<bool>? _isMinusInfinite;

    /// <summary>
    /// True if any element of the sequence is plus infinite.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasPlusInfinity => KnownProperties.Get(ref _hasPlusInfinity, this, static self => self.ComputeHasPlusInfinity());

    /// <summary>Computes <see cref="HasPlusInfinity"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeHasPlusInfinity() => AsSpan().HasPlusInfinity();

    /// <summary>Cached value of <see cref="HasPlusInfinity"/>.</summary>
    internal Lazy<bool>? _hasPlusInfinity;

    /// <summary>
    /// True if any element of the sequence is minus infinite.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasMinusInfinity => KnownProperties.Get(ref _hasMinusInfinity, this, static self => self.ComputeHasMinusInfinity());

    /// <summary>Computes <see cref="HasMinusInfinity"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeHasMinusInfinity() => AsSpan().HasMinusInfinity();

    /// <summary>Cached value of <see cref="HasMinusInfinity"/>.</summary>
    internal Lazy<bool>? _hasMinusInfinity;

    /// <summary>
    /// The first instant around which the sequence is not infinite.
    /// Does not specify whether it's inclusive or not, i.e. if $f(t)$ is finite.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Rational FirstFiniteTime => 
        Elements.FirstOrDefault(e => e.IsFinite)?.StartTime ?? Rational.PlusInfinity;

    /// <summary>
    /// The first instant after which the sequence is not infinite, starting from the right of <paramref name="time"/>.
    /// </summary>
    public Rational FirstFiniteTimeAfter(Rational time) => 
        Elements.FirstOrDefault(e => 
            (e.StartTime > time || (e.StartTime == time && e is not Point)) && e.IsFinite
        )?.StartTime ?? Rational.PlusInfinity;

    /// <summary>
    /// The first instant around which the sequence is not finite.
    /// Does not specify whether it's inclusive or not, i.e. if $f(t)$ is infinite.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Rational FirstInfiniteTime =>
        Elements.FirstOrDefault(e => e.IsInfinite)?.StartTime ?? Rational.PlusInfinity;

    /// <summary>
    /// The first instant around which the curve is not 0.
    /// Does not specify whether it's inclusive or not, i.e. if $f(t)$ is 0.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Rational FirstNonZeroTime =>
        Elements.FirstOrDefault(e => !e.IsZero)?.StartTime ?? Rational.PlusInfinity;

    /// <summary>
    /// True if the sequence is 0 for all $t$.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsZero => KnownProperties.Get(ref _isZero, this, static self => self.ComputeIsZero());

    /// <summary>Computes <see cref="IsZero"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsZero() => AsSpan().IsZero();

    /// <summary>Cached value of <see cref="IsZero"/>.</summary>
    internal Lazy<bool>? _isZero;

    /// <summary>
    /// True if no two consecutive elements of the sequence can be merged.
    /// </summary>
    /// <remarks>
    /// A normalized sequence uses one element per stretch over which the graph is a single line, whatever breakpoints the operands it came from had.
    /// This is what lets a caller read a maximal run off the elements: a run that arrived split would be indistinguishable from two runs with a gap between them.
    /// Results of operations are not guaranteed to be normalized, and <see cref="Curve.BaseSequence"/> is not, since a breakpoint is forced at the pseudo-period start.
    /// Use <see cref="SequenceExtensions.Merge"/> to normalize a set of elements.
    /// </remarks>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsNormalized => KnownProperties.Get(ref _isNormalized, this, static self => self.ComputeIsNormalized());

    /// <summary>Computes <see cref="IsNormalized"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsNormalized()
    {
        for (var i = 0; i + 2 < Count; i++)
        {
            if (Elements[i] is Segment left &&
                Elements[i + 1] is Point point &&
                Elements[i + 2] is Segment right &&
                SequenceExtensions.CanMergeTriplet(left, point, right))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Cached value of <see cref="IsNormalized"/>.</summary>
    internal Lazy<bool>? _isNormalized;

    /// <summary>
    /// True if there is no discontinuity within the sequence.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsContinuous => KnownProperties.Get(ref _isContinuous, this, static self => self.ComputeIsContinuous());

    /// <summary>Computes <see cref="IsContinuous"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsContinuous() => AsSpan().IsContinuous();

    /// <summary>Cached value of <see cref="IsContinuous"/>.</summary>
    internal Lazy<bool>? _isContinuous;

    /// <summary>
    /// True if there is no left-discontinuity within the sequence.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsLeftContinuous => KnownProperties.Get(ref _isLeftContinuous, this, static self => self.ComputeIsLeftContinuous());

    /// <summary>Computes <see cref="IsLeftContinuous"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsLeftContinuous() => AsSpan().IsLeftContinuous();

    /// <summary>
    /// Private cache field for <see cref="IsLeftContinuous"/>
    /// </summary>
    // Lazy publishes a complete value and serializes its computation within each holder.
    internal Lazy<bool>? _isLeftContinuous;

    /// <summary>
    /// True if there is no right-discontinuity within the sequence.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsRightContinuous => KnownProperties.Get(ref _isRightContinuous, this, static self => self.ComputeIsRightContinuous());

    /// <summary>Computes <see cref="IsRightContinuous"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsRightContinuous() => AsSpan().IsRightContinuous();

    /// <summary>
    /// Private cache field for <see cref="IsRightContinuous"/>
    /// </summary>
    internal Lazy<bool>? _isRightContinuous;

    /// <summary>
    /// True if the sequence is continuous at <paramref name="time"/>.
    /// </summary>
    public bool IsContinuousAt(Rational time)
    {
        if (time == DefinedFrom)
        {
            if (IsLeftClosed)
                return RightLimitAt(time) == ValueAt(time);
            else
                return true;
        }
        else if (time == DefinedUntil)
        {
            if (IsRightClosed)
                return LeftLimitAt(time) == ValueAt(time);
            else
                return true;
        }
        else
        {
            return LeftLimitAt(time) == ValueAt(time) &&
                   RightLimitAt(time) == ValueAt(time);
        }
    }

    /// <summary>
    /// True if the sequence is continuous at <paramref name="time"/>.
    /// </summary>
    public bool IsLeftContinuousAt(Rational time)
    {
        if(time == DefinedUntil && !IsRightClosed)
            return true;
        else
            return LeftLimitAt(time) == ValueAt(time);
    }

    /// <summary>
    /// True if the sequence is continuous at <paramref name="time"/>.
    /// </summary>
    public bool IsRightContinuousAt(Rational time)
    { 
        if(time == DefinedFrom && !IsLeftClosed)
            return true;
        else
            return RightLimitAt(time) == ValueAt(time);
    } 

    /// <summary>
    /// True if the sequence is non-negative, i.e. $f(t) \ge 0$ for any $t$.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsNonNegative => KnownProperties.Get(ref _isNonNegative, this, static self => self.ComputeIsNonNegative());

    /// <summary>Computes <see cref="IsNonNegative"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsNonNegative() => InfValue() >= 0;

    /// <summary>Cached value of <see cref="IsNonNegative"/>.</summary>
    internal Lazy<bool>? _isNonNegative;

    /// <summary>True if every defined value is non-positive.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsNonPositive => KnownProperties.Get(ref _isNonPositive, this, static self => self.ComputeIsNonPositive());

    /// <summary>Computes <see cref="IsNonPositive"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsNonPositive() => AsSpan().IsNonPositive();

    /// <summary>Cached value of <see cref="IsNonPositive"/>.</summary>
    internal Lazy<bool>? _isNonPositive;

    /// <summary>True if every defined value is strictly positive.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsPositive => KnownProperties.Get(ref _isPositive, this, static self => self.ComputeIsPositive());

    /// <summary>Computes <see cref="IsPositive"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsPositive() => AsSpan().IsPositive();

    /// <summary>Cached value of <see cref="IsPositive"/>.</summary>
    internal Lazy<bool>? _isPositive;

    /// <summary>True if every defined value is strictly negative.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsNegative => KnownProperties.Get(ref _isNegative, this, static self => self.ComputeIsNegative());

    /// <summary>Computes <see cref="IsNegative"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsNegative() => AsSpan().IsNegative();

    /// <summary>Cached value of <see cref="IsNegative"/>.</summary>
    internal Lazy<bool>? _isNegative;

    /// <summary>True if all defined values equal one constant, possibly infinite.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsConstant => KnownProperties.Get(ref _isConstant, this, static self => self.ComputeIsConstant());

    /// <summary>Computes <see cref="IsConstant"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsConstant() => AsSpan().IsConstant();

    /// <summary>Cached value of <see cref="IsConstant"/>.</summary>
    internal Lazy<bool>? _isConstant;

    /// <summary>True if finite coefficients $a$ and $b$ exist such that $f(t)=at+b$ throughout the support.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsAffine => KnownProperties.Get(ref _isAffine, this, static self => self.ComputeIsAffine());

    /// <summary>Computes <see cref="IsAffine"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsAffine() => AsSpan().IsAffine();

    /// <summary>Cached value of <see cref="IsAffine"/>.</summary>
    internal Lazy<bool>? _isAffine;

    /// <summary>
    /// True if for any $t > s$, $f(t) \ge f(s)$.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsNonDecreasing => KnownProperties.Get(ref _isNonDecreasing, this, static self => self.ComputeIsNonDecreasing());

    /// <summary>Computes <see cref="IsNonDecreasing"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsNonDecreasing() => AsSpan().IsNonDecreasing();

    /// <summary>
    /// Private cache field for <see cref="IsNonDecreasing"/>
    /// </summary>
    internal Lazy<bool>? _isNonDecreasing;

    /// <summary>
    /// True if for any $t > s$, $f(t) > f(s)$.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsIncreasing => KnownProperties.Get(ref _isIncreasing, this, static self => self.ComputeIsIncreasing());

    /// <summary>Computes <see cref="IsIncreasing"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsIncreasing() => AsSpan().IsIncreasing();

    /// <summary>
    /// Private cache field for <see cref="IsIncreasing"/>
    /// </summary>
    internal Lazy<bool>? _isIncreasing;

    /// <summary>
    /// True if for any $t > s$, $f(t) \le f(s)$.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsNonIncreasing => KnownProperties.Get(ref _isNonIncreasing, this, static self => self.ComputeIsNonIncreasing());

    /// <summary>Computes <see cref="IsNonIncreasing"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsNonIncreasing() => AsSpan().IsNonIncreasing();

    /// <summary>
    /// Private cache field for <see cref="IsNonIncreasing"/>.
    /// </summary>
    internal Lazy<bool>? _isNonIncreasing;

    /// <summary>
    /// True if for any $t > s$, $f(t) &lt; f(s)$.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsDecreasing => KnownProperties.Get(ref _isDecreasing, this, static self => self.ComputeIsDecreasing());

    /// <summary>Computes <see cref="IsDecreasing"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsDecreasing() => AsSpan().IsDecreasing();

    /// <summary>
    /// Private cache field for <see cref="IsDecreasing"/>.
    /// </summary>
    internal Lazy<bool>? _isDecreasing;

    /// <summary>
    /// True if <see cref="DefinedFrom"/> is exclusive.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsLeftOpen
        => Elements[0] is Segment;

    /// <summary>
    /// True if <see cref="DefinedFrom"/> is inclusive.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsLeftClosed
        => Elements[0] is Point;

    /// <summary>
    /// True if <see cref="DefinedUntil"/> is exclusive.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsRightOpen
        => Elements[^1] is Segment;

    /// <summary>
    /// True if <see cref="DefinedUntil"/> is inclusive.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsRightClosed
        => Elements[^1] is Point;

    /// <summary>
    /// True if the sequence consists of only a <see cref="Point"/>, meaning it has 0 time length.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsPoint => KnownProperties.Get(ref _isPoint, this, static self => self.ComputeIsPoint());

    /// <summary>Computes <see cref="IsPoint"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeIsPoint() => Elements.Count == 1 && Elements.Single() is Point;

    /// <summary>Cached value of <see cref="IsPoint"/>.</summary>
    internal Lazy<bool>? _isPoint;

    /// <summary>
    /// True if the sequence starts with a plateau.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool StartsWithPlateau => KnownProperties.Get(ref _startsWithPlateau, this, static self => self.ComputeStartsWithPlateau());

    /// <summary>Computes <see cref="StartsWithPlateau"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeStartsWithPlateau()
    {
        if (Elements.First() is Point p)
        {
            if (Count == 1)
                return false;
            var s = (Segment) Elements.First(e => e is Segment);
            return s.IsConstant && s.RightLimitAtStartTime == p.Value;
        }
        else if (Elements.First() is Segment s)
        {
            return s.IsConstant;
        }
        else
            throw new InvalidCastException();
    }

    /// <summary>Cached value of <see cref="StartsWithPlateau"/>.</summary>
    internal Lazy<bool>? _startsWithPlateau;

    /// <summary>
    /// True if the sequence ends with a plateau.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool EndsWithPlateau => KnownProperties.Get(ref _endsWithPlateau, this, static self => self.ComputeEndsWithPlateau());

    /// <summary>Computes <see cref="EndsWithPlateau"/> from the sequence, without reading or writing its cache.</summary>
    internal bool ComputeEndsWithPlateau()
    {
        if (Elements.Last() is Point p)
        {
            if (Count == 1)
                return false;
            var s = (Segment) Elements.Last(e => e is Segment);
            return s.IsConstant && s.LeftLimitAtEndTime == p.Value;
        }
        else if (Elements.Last() is Segment s)
        {
            return s.IsConstant;
        }
        else
            throw new InvalidCastException();
    }

    /// <summary>Cached value of <see cref="EndsWithPlateau"/>.</summary>
    internal Lazy<bool>? _endsWithPlateau;

    /// <summary>
    /// Returns the end time of the plateau at the start of the sequence,
    /// or the sequence start if there is no such plateau.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Rational FirstPlateauEnd
    {
        get 
        {
            if(StartsWithPlateau)
                return Elements
                    .MergeAsEnumerable()
                    .GetSegmentAfter(DefinedFrom, cutToTime: false)
                    .EndTime;
            else
                return DefinedFrom;
        }
    }

    /// <summary>
    /// Returns the start time of the plateau at the end of the sequence,
    /// or the sequence end if there is no such plateau.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Rational LastPlateauStart
    {
        get 
        {
            if(EndsWithPlateau)
                return Elements
                    .MergeAsEnumerable()
                    .GetSegmentBefore(DefinedUntil, cutToTime: false)
                    .StartTime;
            else
                return DefinedUntil;
        }
    }

    /// <summary>
    /// Returns the support interval of this sequence.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Interval Support =>
        new(
            DefinedFrom,
            DefinedUntil,
            IsLeftClosed,
            IsRightClosed
        );

    /// <summary>
    /// Returns the image interval of this sequence.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Interval Image
    {
        get
        {
            var inf = InfValue();
            var sup = SupValue();
            var isInfAttained = AttainsValue(inf);
            var isSupAttained = AttainsValue(sup);

            return new Interval(
                inf,
                sup,
                isInfAttained,
                isSupAttained
            );
        }
    }

    /// <summary>
    /// Forgets every property this sequence has cached, so that each is computed again when next asked for.
    /// </summary>
    /// <remarks>
    /// Clears retained exceptions from property computations so they can be retried.
    /// It also allows the cost of computing cached properties to be measured again.
    /// </remarks>
    public void ResetCachedProperties()
    {
        Interlocked.Exchange(ref _endsWithPlateau, null);
        Interlocked.Exchange(ref _startsWithPlateau, null);
        Interlocked.Exchange(ref _isPoint, null);
        Interlocked.Exchange(ref _isAffine, null);
        Interlocked.Exchange(ref _isConstant, null);
        Interlocked.Exchange(ref _isNegative, null);
        Interlocked.Exchange(ref _isPositive, null);
        Interlocked.Exchange(ref _isNonPositive, null);
        Interlocked.Exchange(ref _isNonNegative, null);
        Interlocked.Exchange(ref _isContinuous, null);
        Interlocked.Exchange(ref _isNormalized, null);
        Interlocked.Exchange(ref _isZero, null);
        Interlocked.Exchange(ref _hasMinusInfinity, null);
        Interlocked.Exchange(ref _hasPlusInfinity, null);
        Interlocked.Exchange(ref _isMinusInfinite, null);
        Interlocked.Exchange(ref _isPlusInfinite, null);
        Interlocked.Exchange(ref _isInfinite, null);
        Interlocked.Exchange(ref _isFinite, null);
        Interlocked.Exchange(ref _isLeftContinuous, null);
        Interlocked.Exchange(ref _isRightContinuous, null);
        Interlocked.Exchange(ref _isNonDecreasing, null);
        Interlocked.Exchange(ref _isIncreasing, null);
        Interlocked.Exchange(ref _isNonIncreasing, null);
        Interlocked.Exchange(ref _isDecreasing, null);
    }

    #endregion


    #region Known properties

    /// <summary>
    /// <see cref="IsLeftContinuous"/> if already cached, without forcing the check.
    /// </summary>
    private bool? LeftContinuousIfKnown
        => KnownProperties.GetIfKnown(ref _isLeftContinuous);

    /// <summary>
    /// <see cref="IsRightContinuous"/> if already cached, without forcing the check.
    /// </summary>
    private bool? RightContinuousIfKnown
        => KnownProperties.GetIfKnown(ref _isRightContinuous);

    /// <summary>
    /// <see cref="IsNonNegative"/> if already cached, without forcing the check.
    /// </summary>
    private bool? NonNegativeIfKnown
        => KnownProperties.GetIfKnown(ref _isNonNegative);

    /// <summary>
    /// <see cref="IsNormalized"/> if already cached, without forcing the check.
    /// </summary>
    private bool? NormalizedIfKnown
        => KnownProperties.GetIfKnown(ref _isNormalized);

    #endregion

    #region Constructors

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="elements">Set of elements composing the sequence. Must be in uninterrupted order.</param>
    /// <remarks>The elements are copied, so later changes to <paramref name="elements"/> do not affect the sequence.</remarks>
    [Newtonsoft.Json.JsonConstructor]
    [System.Text.Json.Serialization.JsonConstructor]
    public Sequence(IReadOnlyList<Element> elements)
    {
        _elements = ReadOnlyElementList.CopyOf(elements);
    }

    /// <summary>
    /// Wraps a list of elements, which is in uninterrupted time order by construction.
    /// </summary>
    private Sequence(ReadOnlyElementList elements)
    {
        _elements = elements;
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="elements">Set of elements composing the sequence. Must be in uninterrupted order.</param>
    public Sequence(IEnumerable<Element> elements)
    {
        _elements = ReadOnlyElementList.CopyOf(elements);
    }

    /// <summary>
    /// Constructor.
    /// Fills the gaps within [fillFrom, fillTo[ with the given value, defaults to $+\infty$.
    /// </summary>
    /// <param name="elements">Partial set of elements composing the sequence. Must be ordered, but can have gaps.</param>
    /// <param name="fillFrom">Left inclusive endpoint of the filling interval.</param>
    /// <param name="fillTo">Right exclusive endpoint of the filling interval.</param>
    /// <param name="fillWith">The value filled in. Defaults to $+\infty$</param>
    public Sequence(IEnumerable<Element> elements, Rational fillFrom, Rational fillTo, Rational? fillWith = null)
    {
        _elements = ReadOnlyElementList.CopyOf(elements
            .Fill(fillFrom, fillTo, true, false, fillWith));
    }

    /// <summary>
    /// Constructs a sequence that is 0 between <paramref name="from"/> and <paramref name="to"/>.
    /// </summary>
    /// <param name="from">Left endpoint of the sequence</param>
    /// <param name="to">Right endpoint of the sequence</param>
    /// <param name="isStartIncluded">Whether the start point is included.</param>
    /// <param name="isEndIncluded">Whether the end point is included.</param>
    /// <returns>The result.</returns>
    public static Sequence Zero(Rational from, Rational to, bool isStartIncluded = true, bool isEndIncluded = false)
    {
        if (from > to)
            throw new ArgumentException("Sequence start cannot be after end.");

        if (from == to)
        {
            if (!(isStartIncluded && isEndIncluded))
                throw new ArgumentException("Sequence endpoints, if equal, must be both inclusive.");

            var elements = new List<Element> { };
            elements.Add(Point.Zero(from));
            return new Sequence(elements);
        }
        else
        {
            var elements = new List<Element> { };
            if(isStartIncluded)
                elements.Add(Point.Zero(from));
            elements.Add(Segment.Zero(from, to));
            if(isEndIncluded)
                elements.Add(Point.Zero(to));

            return new Sequence(elements);
        }
    }

    /// <summary>
    /// Constructs a sequence that is $+\infty$ between <paramref name="from"/> and <paramref name="to"/>.
    /// </summary>
    /// <param name="from">Left endpoint of the sequence</param>
    /// <param name="to">Right endpoint of the sequence</param>
    /// <param name="isStartIncluded">Whether the start point is included.</param>
    /// <param name="isEndIncluded">Whether the end point is included.</param>
    public static Sequence PlusInfinite(Rational from, Rational to, bool isStartIncluded = true, bool isEndIncluded = false)
    {
        if (from > to)
            throw new ArgumentException("Sequence start cannot be after end.");

        if (from == to)
        {
            if (!(isStartIncluded && isEndIncluded))
                throw new ArgumentException("Sequence endpoints, if equal, must be both inclusive.");

            var elements = new List<Element> { };
            elements.Add(Point.PlusInfinite(from));
            return new Sequence(elements);
        }
        else
        {
            var elements = new List<Element> { };
            if (isStartIncluded)
                elements.Add(Point.PlusInfinite(from));
            elements.Add(Segment.PlusInfinite(from, to));
            if (isEndIncluded)
                elements.Add(Point.PlusInfinite(to));

            return new Sequence(elements);
        }
    }

    /// <summary>
    /// Constructs a sequence that is $-\infty$ between <paramref name="from"/> and <paramref name="to"/>.
    /// </summary>
    /// <param name="from">Left endpoint of the sequence</param>
    /// <param name="to">Right endpoint of the sequence</param>
    /// <param name="isStartIncluded">Whether the start point is included.</param>
    /// <param name="isEndIncluded">Whether the end point is included.</param>
    public static Sequence MinusInfinite(Rational from, Rational to, bool isStartIncluded = true, bool isEndIncluded = false)
    {
        if (from > to)
            throw new ArgumentException("Sequence start cannot be after end.");

        if (from == to)
        {
            if (!(isStartIncluded && isEndIncluded))
                throw new ArgumentException("Sequence endpoints, if equal, must be both inclusive.");

            var elements = new List<Element> { };
            elements.Add(Point.MinusInfinite(from));
            return new Sequence(elements);
        }
        else
        {
            var elements = new List<Element> { };
            if (isStartIncluded)
                elements.Add(Point.MinusInfinite(from));
            elements.Add(Segment.MinusInfinite(from, to));
            if (isEndIncluded)
                elements.Add(Point.MinusInfinite(to));

            return new Sequence(elements);
        }
    }

    /// <summary>
    /// Constructs a sequence that is <paramref name="value"/>> between <paramref name="from"/> and <paramref name="to"/>.
    /// </summary>
    /// <param name="value">Constant value of the sequence</param>
    /// <param name="from">Left endpoint of the sequence</param>
    /// <param name="to">Right endpoint of the sequence</param>
    /// <param name="isStartIncluded">Whether the start point is included.</param>
    /// <param name="isEndIncluded">Whether the end point is included.</param>
    /// <returns>The result.</returns>
    public static Sequence Constant(Rational value, Rational from, Rational to, bool isStartIncluded = true, bool isEndIncluded = false)
    {
        if (from > to)
            throw new ArgumentException("Sequence start cannot be after end.");

        if (from == to)
        {
            if (!(isStartIncluded && isEndIncluded))
                throw new ArgumentException("Sequence endpoints, if equal, must be both inclusive.");

            var elements = new List<Element> { };
            elements.Add(new Point(from, value));
            return new Sequence(elements);
        }
        else
        {
            var elements = new List<Element> { };
            if (isStartIncluded)
                elements.Add(new Point(from, value));
            elements.Add(Segment.Constant(from, to, value));
            if (isEndIncluded)
                elements.Add(new Point(to, value));

            return new Sequence(elements);
        }
    }

    #endregion

    #region Equality methods

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => (obj is Sequence sequence) && Equals(sequence);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        int hash = 0;
        foreach (var element in Elements)
            hash ^= element.GetHashCode();
        return hash;
    }

    /// A stable hashcode.
    public int GetStableHashCode()
    {
        var hashes = Elements
            .Select(e => e.GetStableHashCode());
        var hash = StableHashCodeExtensions.HashStableCombine(hashes);
        return hash;
    }

    /// <summary>
    /// Returns the hash code as hex string .
    /// </summary>
    public string GetHashString()
        => GetHashCode().ToString("X");

    /// <inheritdoc />
    public bool Equals(Sequence? other)
        => other is not null && AsSpan().SequenceEqual(other.AsSpan());

    /// <summary>
    /// Returns <c>true</c> if its operands are equal, <c>false</c> otherwise.
    /// </summary>
    public static bool operator ==(Sequence? a, Sequence? b) =>
        Equals(a, b);

    /// <summary>
    /// Returns <c>false</c> if its operands are equal, <c>true</c> otherwise.
    /// </summary>
    public static bool operator !=(Sequence? a, Sequence? b) =>
        !Equals(a, b);

    /// <summary>
    /// True if the sequences represent the same function.
    /// </summary>
    public bool Equivalent(Sequence sequence)
        => Equivalent(this, sequence);

    /// <summary>
    /// True if the sequences represent the same function.
    /// </summary>
    public static bool Equivalent(Sequence a, Sequence b)
        => a.Optimize() == b.Optimize();

    /// <summary>
    /// True if the <paramref name="a"/> and <paramref name="b"/> are ordered sequences of elements representing the same function, over the same interval. 
    /// </summary>
    /// <remarks>Optimized for minimal allocations</remarks>
    /// <exception cref="ArgumentException">If either stream is empty.</exception>
    public static bool Equivalent(IEnumerable<Element> a, IEnumerable<Element> b)
    {
        // the same function has one merged representation, which is compared element by element
        using var enA = a.MergeAsEnumerable().GetEnumerator();
        using var enB = b.MergeAsEnumerable().GetEnumerator();
        while (true)
        {
            var aNext = enA.MoveNext();
            var bNext = enB.MoveNext();
            if (aNext != bNext) // one ended, the other not
                return false;
            if (!aNext && !bNext) // both ended
                return true;
            if(!Equals(enA.Current, enB.Current))   // next elements are different
                return false;

            // may continue to next elements
        }
    }

    /// <summary>
    /// Returns the first time around which the functions represented by the sequences differ.
    /// Returns null if the two sequences represent the same function.
    /// Mostly useful to debug sequences that *should* be equivalent.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <returns>
    /// The earliest time $t$ such that the sequences differ at $t$ or right after it, where one being defined and the other not is a difference; null if they are the same function.
    /// </returns>
    /// <remarks>The result does not depend on how either sequence is split into elements.</remarks>
    public static Rational? FindFirstInequivalence(Sequence a, Sequence b)
    {
        // If the two start differently, they differ from the earlier start, where only one is defined.
        if (a.DefinedFrom != b.DefinedFrom || a.IsLeftClosed != b.IsLeftClosed)
            return Rational.Min(a.DefinedFrom, b.DefinedFrom);

        // Otherwise their supports share the start, and a difference where both are defined comes before any difference at the end.
        var firstInequivalence = SequenceExtensions.FirstInequivalenceOnOverlap(a.Elements, b.Elements);
        if (firstInequivalence is not null)
            return firstInequivalence;

        // If the two end differently, they differ from the earlier end, where only one is defined after it or at it.
        if (a.DefinedUntil != b.DefinedUntil || a.IsRightClosed != b.IsRightClosed)
            return Rational.Min(a.DefinedUntil, b.DefinedUntil);

        return null;
    }

    /// <summary>
    /// True if the first sequence is a lower bound for the second one, over their overlapping part.
    /// </summary>
    public static bool operator <=(Sequence a, Sequence b)
    {
        return LessOrEqual(a, b);
    }

    /// <summary>
    /// True if the first sequence is a lower bound for the second one, over their overlapping part.
    /// </summary>
    /// <exception cref="ArgumentException">If the two sequences do not overlap.</exception>
    public static bool LessOrEqual(Sequence a, Sequence b, ComputationSettings? settings = null)
    {
        return SequenceExtensions.LessOrEqualOnOverlap(a.Elements, b.Elements);
    }

    /// <summary>
    /// True if the first sequence is an upper bound for the second one, over their overlapping part.
    /// </summary>
    public static bool operator >=(Sequence a, Sequence b)
    {
        return GreaterOrEqual(a, b);
    }

    /// <summary>
    /// True if the first sequence is an upper bound for the second one, over their overlapping part.
    /// </summary>
    /// <exception cref="ArgumentException">If the two sequences do not overlap.</exception>
    public static bool GreaterOrEqual(Sequence a, Sequence b, ComputationSettings? settings = null)
    {
        return LessOrEqual(b, a, settings);
    }

    /// <summary>
    /// Returns the opposite function, $g(t) = -f(t)$.
    /// </summary>
    public Sequence Negate()
    {
        if (IsZero)
            return this;

        return Elements.Negate()
            .ToSequence();
    }

    /// <summary>
    /// Returns the opposite function, $g(t) = -f(t)$.
    /// </summary>
    public static Sequence operator -(Sequence s)
        => s.Negate();

    #endregion

    #region Methods

    /// <summary>
    /// True if the sequence is defined at the given time.
    /// </summary>
    public bool IsDefinedAt(Rational time) => 
        time > DefinedFrom && time < DefinedUntil ||
        time == DefinedFrom && IsLeftClosed ||
        time == DefinedUntil && IsRightClosed;

    /// <summary>
    /// True if the sequence is defined before the given time.
    /// </summary>
    public bool IsDefinedBefore(Rational time) => 
        time > DefinedFrom && time <= DefinedUntil;

    /// <summary>
    /// True if the sequence is defined after the given time.
    /// </summary>
    public bool IsDefinedAfter(Rational time) => 
        time >= DefinedFrom && time < DefinedUntil;

    /// <summary>
    /// True if, for some $t$ in the sequence's definition bounds, $s(t) = value$.
    /// </summary>
    public bool AttainsValue(Rational value) =>
        Elements.Any(e => e.AttainsValue(value));

    /// <summary>
    /// Computes the value of the sequence at the given <paramref name="time"/>.
    /// </summary>
    /// <param name="time">The time of sampling.</param>
    /// <returns>Value of the segment at the given time or 0 if outside definition bounds.</returns>
    public Rational ValueAt(Rational time)
    {
        return GetElementAt(time).ValueAt(time);
    }

    /// <summary>
    /// Computes the right limit of the sequence at given <paramref name="time"/>
    /// </summary>
    /// <param name="time">The target time of the limit</param>
    /// <returns>The value of $f(t^+)$</returns>
    public Rational RightLimitAt(Rational time)
    {
        Segment segment = GetSegmentAfter(time, cutToTime: false);
        return segment.RightLimitAt(time);
    }

    /// <summary>
    /// Computes the left limit of the sequence at given <paramref name="time"/>.
    /// </summary>
    /// <param name="time">The target time of the limit.</param>
    /// <returns>The value of $f(t^-)$</returns>
    public Rational LeftLimitAt(Rational time)
    {
        Segment segment = GetSegmentBefore(time, cutToTime: false);
        return segment.LeftLimitAt(time);
    }

    /// <summary>
    /// Returns the <see cref="Element"/> that describes the sequence in <paramref name="time"/>.
    /// </summary>
    /// <param name="time">Time of the sample.</param>
    /// <exception cref="ArgumentException">Thrown if the given <paramref name="time"/> is out of sequence support.</exception> 
    /// <returns>The <see cref="Element"/> describing the sequence at <paramref name="time"/>.</returns>
    /// <remarks>This method is implemented using a binary search, $O(\log(n))$</remarks>
    public Element GetElementAt(Rational time)
    {
        if(!IsDefinedAt(time))
            throw new ArgumentException("The given time is out of sequence support.");

        int firstIndex = FindFirstIndex(element => element.EndTime >= time);
        int lastIndex = FindLastIndex(element => element.StartTime <= time);

        return GetRange(firstIndex, lastIndex + 1)
            .Single(element => element.IsDefinedFor(time));
    }

    /// <summary>
    /// Returns the <see cref="Segment"/> that describes the sequence before <paramref name="time"/>.
    /// </summary>
    /// <param name="time">Time of the sample.</param>
    /// <exception cref="ArgumentException">Thrown if the given <paramref name="time"/> $-\epsilon$ is out of sequence support.</exception>
    /// <returns>The <see cref="Segment"/> describing the sequence before <paramref name="time"/>.</returns>
    /// <remarks>This method is implemented using a binary search, $O(\log n)$</remarks>
    /// <param name="cutToTime">If true, cut the selected segment's end to <paramref name="time"/>; otherwise retain its bounds.</param>
    /// <example>For a segment on $(2, 6)$ queried at $4$, the default returns $(2, 4)$; passing false retains $(2, 6)$.</example>
    public Segment GetSegmentBefore(Rational time, bool cutToTime = true)
    {
        if (!IsDefinedBefore(time))
            throw new ArgumentException("Sequence is not defined before given time");

        var targetIndex = FindFirstIndex(element => element.EndTime >= time);
        if (targetIndex == -1 || targetIndex >= Count || Elements[targetIndex] is Point)
            throw new ArgumentException("Sequence is not defined before given time");

        var segment = (Segment) Elements[targetIndex];
        return cutToTime ? segment.Cut(segment.StartTime, time) : segment;
    }

    /// <summary>
    /// Returns the <see cref="Segment"/> that describes the sequence after <paramref name="time"/>.
    /// </summary>
    /// <param name="time">Time of the sample.</param>
    /// <exception cref="ArgumentException">Thrown if the given time $+\epsilon$ is out of sequence support.</exception>
    /// <returns>The <see cref="Segment"/> describing the sequence after <paramref name="time"/>.</returns>
    /// <remarks>This method is implemented using a binary search, $O(\log n)$</remarks>
    /// <param name="cutToTime">If true, cut the selected segment's start to <paramref name="time"/>; otherwise retain its bounds.</param>
    /// <example>For a segment on $(2, 6)$ queried at $4$, the default returns $(4, 6)$; passing false retains $(2, 6)$.</example>
    public Segment GetSegmentAfter(Rational time, bool cutToTime = true)
    {
        if (!IsDefinedAfter(time))
            throw new ArgumentException("Sequence is not defined after given time");

        var targetIndex = FindLastIndex(element => element.StartTime <= time);
        if (targetIndex == -1 || targetIndex >= Count || Elements[targetIndex] is Point)
            throw new ArgumentException("Sequence is not defined after given time");
        
        var segment = (Segment) Elements[targetIndex];
        return cutToTime ? segment.Cut(time, segment.EndTime) : segment;
    }

    /// <summary>
    /// Returns the <see cref="Element"/> that describes the sequence in <paramref name="time"/>, and its index in the sequence.
    /// </summary>
    /// <param name="time">Time of the sample.</param>
    /// <param name="startingIndex">The index from which the search should start.</param>
    /// <exception cref="ArgumentException">Thrown if the given time is out of sequence support.</exception> 
    /// <returns>The <see cref="Element"/> describing the sequence at <paramref name="time"/>.</returns>
    /// <remarks>
    /// This method is implemented using a linear search, $O(n)$.
    /// It should be used in place of <see cref="GetElementAt"/> only for consecutive queries which traverse the sequence linearly, caching the index between calls.
    /// Thus, the overall cost will be $O(n) &lt; O(n log n)$.
    /// </remarks>
    public (Element element, int index) GetElementAt_Linear(Rational time, int startingIndex = 0)
    {
        if(!IsDefinedAt(time))
            throw new ArgumentException("The given time is out of sequence support.");

        if (startingIndex < 0 || startingIndex >= Count)
            throw new ArgumentException($"Invalid startingIndex: {startingIndex}");

        try
        {
            var targetIndex = Enumerable.Range(startingIndex, Count - startingIndex)
                .First(i => Elements[i].IsDefinedFor(time));
            return (element: Elements[targetIndex], index: targetIndex);
        }
        catch (InvalidOperationException)
        {
            throw new ArgumentException("The given time is out of sequence support.");
        }
    }

    /// <summary>
    /// Returns the <see cref="Segment"/> that describes the sequence before time t, and its index in the sequence.
    /// </summary>
    /// <param name="time">Time t of the sample.</param>
    /// <param name="startingIndex">The index from which the search should start.</param>
    /// <exception cref="ArgumentException">Thrown if the given time $-\epsilon$ is out of sequence support.</exception>
    /// <returns>The <see cref="Segment"/> describing the sequence before time t.</returns>
    /// <remarks>
    /// This method is implemented using a linear search, $O(n)$.
    /// It should be used in place of <see cref="GetSegmentBefore"/> only for consecutive queries which traverse the sequence linearly, caching the index between calls.
    /// Thus, the overall cost will be $O(n) &lt; O(n~\log~n)$.
    /// </remarks>
    /// <param name="cutToTime">If true, cut the selected segment's end to <paramref name="time"/>; otherwise retain its bounds.</param>
    /// <example>For a segment on $(2, 6)$ queried at $4$, the default returns $(2, 4)$; passing false retains $(2, 6)$.</example>
    internal (Segment segment, int index) GetSegmentBefore_Linear(Rational time, int startingIndex = 0, bool cutToTime = true)
    {
        if(!IsDefinedBefore(time))
            throw new ArgumentException("The sequence is not defined before the given time.");

        if (startingIndex < 0 || startingIndex >= Count)
            throw new ArgumentException($"Invalid startingIndex: {startingIndex}");

        try
        {
            var targetIndex = Enumerable.Range(startingIndex, Count - startingIndex)
                .First(i => Elements[i].EndTime >= time);
            var segment = (Segment) Elements[targetIndex];
            return (segment: cutToTime ? segment.Cut(segment.StartTime, time) : segment, index: targetIndex);
        }
        catch (InvalidCastException)
        {
            throw new ArgumentException("Sequence is not defined before given time");
        }
        catch (InvalidOperationException)
        {
            throw new ArgumentException("Sequence is not defined before given time");
        }
    }

    /// <summary>
    /// Returns the <see cref="Segment"/> that describes the sequence after <paramref name="time"/>, and its index in the sequence.
    /// </summary>
    /// <param name="time">Time $t$ of the sample.</param>
    /// <param name="startingIndex">The index from which the search should start.</param>
    /// <exception cref="ArgumentException">Thrown if <paramref name="startingIndex"/> is not a valid index.</exception>
    /// <exception cref="ArgumentException">Thrown if the given time $+\epsilon$ is out of sequence support.</exception>
    /// <returns>The <see cref="Segment"/> describing the sequence after time t.</returns>
    /// <remarks>
    /// This method is implemented using a linear search, $O(n)$.
    /// It should be used in place of <see cref="GetSegmentAfter"/> only for consecutive queries which traverse the sequence linearly, caching the index between calls.
    /// Thus, the overall cost will be $O(n) &lt; O(n \log n)$.
    /// </remarks>
    /// <param name="cutToTime">If true, cut the selected segment's start to <paramref name="time"/>; otherwise retain its bounds.</param>
    /// <example>For a segment on $(2, 6)$ queried at $4$, the default returns $(4, 6)$; passing false retains $(2, 6)$.</example>
    internal (Segment segment, int index) GetSegmentAfter_Linear(Rational time, int startingIndex = 0, bool cutToTime = true)
    {
        if(!IsDefinedAfter(time))
            throw new ArgumentException("The sequence is not defined after the given time.");

        if (startingIndex < 0 || startingIndex >= Count)
            throw new ArgumentException($"Invalid startingIndex: {startingIndex}");

        try
        {
            var targetIndex = Enumerable.Range(startingIndex, Count - startingIndex)
                .First(i => Elements[i] is Segment s && s.EndTime > time && s.StartTime <= time);
            var segment = (Segment) Elements[targetIndex];
            return (segment: cutToTime ? segment.Cut(time, segment.EndTime) : segment, index: targetIndex);
        }
        catch (InvalidOperationException)
        {
            throw new ArgumentException("Sequence is not defined after given time");
        }
    }

    /// <summary>
    /// Computes the overlap between two sequences.
    /// </summary>
    /// <returns>The endpoints of the overlap interval, including whether its left/right closed, or null if there is none.</returns>
    [Obsolete("Use Interval.Intersection of the two supports, which also keeps a single time both include.")]
    public static (Rational start, Rational end, bool isLeftClosed, bool isRightClosed)? GetOverlap(Sequence a, Sequence b)
    {
        Rational start = Rational.Max(a.DefinedFrom, b.DefinedFrom);
        Rational end = Rational.Min(a.DefinedUntil, b.DefinedUntil);

        if (start > end ||
            start == end && !(a.IsPoint || b.IsPoint))
        {
            return null;
        }
        else
        {
            bool isLeftClosed = a.IsDefinedAt(start) && b.IsDefinedAt(start);
            bool isRightClosed = a.IsDefinedAt(end) && b.IsDefinedAt(end);

            return (start, end, isLeftClosed, isRightClosed);
        }
    }

    /// <summary>
    /// Computes the overlap between two sequences.
    /// </summary>
    /// <returns>The endpoints of the overlap interval, or null if there is none.</returns>
    [Obsolete("Use Interval.Intersection of the two supports, which also keeps a single time both include.")]
    public (Rational start, Rational end, bool isLeftClosed, bool isRightClosed)? GetOverlap(Sequence secondOperand)
        => GetOverlap(this, secondOperand);

    /// <summary>
    /// Returns a cut of the sequence for a smaller support.
    /// </summary>
    /// <param name="cutStart">Left endpoint of the new support.</param>
    /// <param name="cutEnd">Right endpoint of the new support.</param>
    /// <param name="isStartIncluded">If true, the support is left-closed.</param>
    /// <param name="isEndIncluded">If true, the support is right-closed.</param>
    /// <param name="settings">Optional settings for the operation; <see cref="ComputationSettings.UseKnownPropertyPropagation"/> applies.</param>
    /// <returns>The cut; with <see cref="ComputationSettings.UseKnownPropertyPropagation"/>, this sequence if the new support is the current one, with the same endpoints included.</returns>
    /// <exception cref="ArgumentException">Thrown if the new support is not a subset of the current one.</exception>
    public Sequence Cut(
        Rational cutStart, 
        Rational cutEnd,
        bool isStartIncluded = true,
        bool isEndIncluded = false,
        ComputationSettings? settings = null
    )
    {
        if (cutStart > cutEnd)
            throw new ArgumentException("Cut start cannot be after end.");

        if(cutStart < DefinedFrom || cutEnd > DefinedUntil)
            throw new ArgumentException("Cut limits are out of the sequence support.");

        if(isStartIncluded && !IsDefinedAt(cutStart) || isEndIncluded && !IsDefinedAt(cutEnd))
            throw new ArgumentException("Cut includes endpoints that sequence does not.");

        if (cutStart == cutEnd)
        {
            if (!(isStartIncluded && isEndIncluded))
                throw new ArgumentException("Cut endpoints, if equal, must be both inclusive.");

            var e = GetElementAt(cutStart);
            Point p;
            if (e is Point p2)
                p = p2;
            else
                p = (e as Segment)!.Sample(cutStart);
            return new Sequence([p]);
        }

        // The cut of the whole support would copy every element unchanged, and carry the known properties over;
        // without that propagation, a cut must compute its properties anew, so it is still built.
        settings ??= ComputationSettings.Default();
        if (settings.UseKnownPropertyPropagation &&
            cutStart == DefinedFrom && cutEnd == DefinedUntil &&
            isStartIncluded == IsLeftClosed && isEndIncluded == IsRightClosed)
            return this;

        // binary search for cut start
        int cutStartIndex = FindFirstIndex(IsPastStart);
        bool IsPastStart(Element element)
        {
            switch (element)
            {
                case Point point:
                    return isStartIncluded ? point.Time >= cutStart : point.Time > cutStart;

                case Segment segment:
                    return segment.EndTime > cutStart;

                default:
                    throw new InvalidCastException();
            }
        }

        // binary search for cut end
        int cutEndIndex = FindLastIndex(IsBeforeEnd, cutStartIndex);
        bool IsBeforeEnd(Element element)
        {
            switch (element)
            {
                case Point point:
                    return isEndIncluded ? point.Time <= cutEnd : point.Time < cutEnd;

                case Segment segment:
                    return segment.StartTime < cutEnd;

                default:
                    throw new InvalidCastException();
            }
        }

        // The cut keeps the elements between the boundary ones as they are, and of each boundary segment only its part inside the cut.
        int runStart = cutStartIndex;
        int runEnd = cutEndIndex + 1;
        Element[] head = [];
        Element[] tail = [];
        if (cutStartIndex == cutEndIndex && Elements[cutStartIndex] is Segment only && only.StartTime < cutStart && only.EndTime > cutEnd)
        {
            //edge case: cut is all within one segment
            var (_, startPoint, right) = only.Split(cutStart);
            var (inside, endPoint, _) = right.Split(cutEnd);
            head = (isStartIncluded, isEndIncluded) switch
            {
                (true, true) => [startPoint, inside, endPoint],
                (true, false) => [startPoint, inside],
                (false, true) => [inside, endPoint],
                (false, false) => [inside]
            };
            runStart = runEnd;
        }
        else
        {
            if (Elements[cutStartIndex] is Segment first && first.StartTime < cutStart)
            {
                var (_, point, right) = first.Split(cutStart);
                head = isStartIncluded ? [point, right] : [right];
                runStart++;
            }
            if (Elements[cutEndIndex] is Segment last && last.EndTime > cutEnd)
            {
                var (left, point, _) = last.Split(cutEnd);
                tail = isEndIncluded ? [left, point] : [left];
                runEnd--;
            }
        }

        var headList = head.Length > 0 ? ReadOnlyElementList.CopyOf(head) : null;
        var runList = runStart < runEnd ? _elements.Slice(runStart, runEnd - runStart) : null;
        var tailList = tail.Length > 0 ? ReadOnlyElementList.CopyOf(tail) : null;
        // the run is copied, so that the cut does not keep this sequence's elements in memory
        var result = new Sequence((headList, runList, tailList) switch
        {
            ({ } h, { } r, { } t) => ReadOnlyElementList.Concat(h, r, t),
            ({ } h, { } r, null) => ReadOnlyElementList.Concat(h, r),
            (null, { } r, { } t) => ReadOnlyElementList.Concat(r, t),
            ({ } h, null, { } t) => ReadOnlyElementList.Concat(h, t),
            (null, { } r, null) => r.Copy(),
            ({ } h, null, null) => h,
            (null, null, { } t) => t,
            _ => throw new InvalidOperationException("A cut has at least one element.")
        });

        if (!settings.UseKnownPropertyPropagation)
            return result;

        // A cut keeps what the whole determines for every part: a property that holds everywhere, when true,
        // and one that holds somewhere, when false.
        KnownProperties.CopyIfKnown(ref _isFinite, ref result._isFinite, true);
        KnownProperties.CopyIfKnown(ref _isInfinite, ref result._isInfinite, true);
        KnownProperties.CopyIfKnown(ref _isPlusInfinite, ref result._isPlusInfinite, true);
        KnownProperties.CopyIfKnown(ref _isMinusInfinite, ref result._isMinusInfinite, true);
        KnownProperties.CopyIfKnown(ref _isZero, ref result._isZero, true);
        KnownProperties.CopyIfKnown(ref _isConstant, ref result._isConstant, true);
        KnownProperties.CopyIfKnown(ref _isAffine, ref result._isAffine, true);
        KnownProperties.CopyIfKnown(ref _isNormalized, ref result._isNormalized, true);
        KnownProperties.CopyIfKnown(ref _isContinuous, ref result._isContinuous, true);
        KnownProperties.CopyIfKnown(ref _isLeftContinuous, ref result._isLeftContinuous, true);
        KnownProperties.CopyIfKnown(ref _isRightContinuous, ref result._isRightContinuous, true);
        KnownProperties.CopyIfKnown(ref _isNonNegative, ref result._isNonNegative, true);
        KnownProperties.CopyIfKnown(ref _isNonPositive, ref result._isNonPositive, true);
        KnownProperties.CopyIfKnown(ref _isPositive, ref result._isPositive, true);
        KnownProperties.CopyIfKnown(ref _isNegative, ref result._isNegative, true);
        KnownProperties.CopyIfKnown(ref _isNonDecreasing, ref result._isNonDecreasing, true);
        KnownProperties.CopyIfKnown(ref _isIncreasing, ref result._isIncreasing, true);
        KnownProperties.CopyIfKnown(ref _isNonIncreasing, ref result._isNonIncreasing, true);
        KnownProperties.CopyIfKnown(ref _isDecreasing, ref result._isDecreasing, true);
        KnownProperties.CopyIfKnown(ref _hasPlusInfinity, ref result._hasPlusInfinity, false);
        KnownProperties.CopyIfKnown(ref _hasMinusInfinity, ref result._hasMinusInfinity, false);

        return result;
    }

    /// <summary>
    /// Returns a cut of the sequence for a smaller support.
    /// </summary>
    /// <param name="cutStart">Left endpoint of the new support.</param>
    /// <param name="cutEnd">Right endpoint of the new support.</param>
    /// <param name="isStartIncluded">If true, the support is left-closed.</param>
    /// <param name="isEndIncluded">If true, the support is right-closed.</param>
    /// <exception cref="ArgumentException">Thrown if the new support is not a subset of the current one.</exception>
    /// <remarks>
    /// Optimized for minimal allocations.
    /// A binary search skips the prefix; the streamed cut clips the boundaries and stops at the requested end without copying the interior.
    /// Bounds are validated before returning the enumerable.
    /// </remarks>
    public IEnumerable<Element> CutAsEnumerable(
        Rational cutStart,
        Rational cutEnd,
        bool isStartIncluded = true,
        bool isEndIncluded = false
    )
    {
        if (cutStart > cutEnd)
            throw new ArgumentException("Cut start cannot be after end.");

        if (cutStart < DefinedFrom || cutEnd > DefinedUntil)
            throw new ArgumentException("Cut limits are out of the sequence support.");

        if (isStartIncluded && !IsDefinedAt(cutStart) || isEndIncluded && !IsDefinedAt(cutEnd))
            throw new ArgumentException("Cut includes endpoints that sequence does not.");

        if (cutStart == cutEnd && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("Cut endpoints, if equal, must be both inclusive.");

        if (cutStart == DefinedFrom && cutEnd == DefinedUntil)
        {
            // Only endpoint points can be excluded when the time bounds are unchanged.
            var start = IsLeftClosed && !isStartIncluded ? 1 : 0;
            var count = Count - start - (IsRightClosed && !isEndIncluded ? 1 : 0);
            return count == Count ? _elements : _elements.Slice(start, count);
        }
        else
        {
            // Keep the element touching the start; the streamed cut handles inclusion and stops at the requested end.
            var start = cutStart == DefinedFrom ? 0 : FindFirstIndex(element => element.EndTime >= cutStart);
            var elements = start == 0 ? _elements : _elements.Slice(start);
            return elements.Cut(cutStart, cutEnd, isStartIncluded, isEndIncluded);
        }
    }

    /// <summary>
    /// Returns a cut of the sequence over a neighbourhood of $[a, b]$, i.e. one whose interior contains it.
    /// </summary>
    /// <param name="cutStart">Left endpoint $a$ of the new support.</param>
    /// <param name="cutEnd">Right endpoint $b$ of the new support.</param>
    /// <param name="leftNeighbourhood">If true, the cut extends before $a$.</param>
    /// <param name="rightNeighbourhood">If true, the cut extends past $b$.</param>
    /// <exception cref="ArgumentException">Thrown if the new support is not a subset of the current one.</exception>
    /// <remarks>
    /// The interval is closed, and the result contains it:
    /// a neighbourhood of a set is one whose interior contains that set, so there is nothing to decide about the endpoints.
    /// A plain <see cref="Cut(Rational, Rational, bool, bool, ComputationSettings?)"/> over $[a, b]$ cannot answer for the one-sided limits at $a$ and $b$, which lie outside it.
    /// This one extends by the element beyond each endpoint, so that <see cref="LeftLimitAt"/> and <see cref="RightLimitAt"/> are answerable there.
    /// The neighbourhood is relative to the sequence's own support:
    /// where the sequence is not defined beyond an endpoint there is nothing to add, and none is added.
    /// </remarks>
    public Sequence CutToNeighbourhood(
        Rational cutStart,
        Rational cutEnd,
        bool leftNeighbourhood = true,
        bool rightNeighbourhood = true
    )
    {
        var isStartIncluded = true;
        var isEndIncluded = true;

        if (leftNeighbourhood && IsDefinedBefore(cutStart))
        {
            cutStart = GetSegmentBefore(cutStart, cutToTime: false).StartTime;
            isStartIncluded = IsDefinedAt(cutStart);
        }

        if (rightNeighbourhood && IsDefinedAfter(cutEnd))
        {
            cutEnd = GetSegmentAfter(cutEnd, cutToTime: false).EndTime;
            isEndIncluded = IsDefinedAt(cutEnd);
        }

        return Cut(cutStart, cutEnd, isStartIncluded, isEndIncluded);
    }

    /// <summary>
    /// The elements from the point at <paramref name="start"/> on, sharing this sequence's storage without copying it,
    /// if the sequence has a point at <paramref name="start"/> and ends, excluded, at <paramref name="end"/>; null otherwise.
    /// </summary>
    /// <remarks>Where it is not null, it is the cut over $[start, end[$.</remarks>
    internal Sequence? SuffixFrom(Rational start, Rational end)
    {
        if (IsRightClosed || DefinedUntil != end || start < DefinedFrom || start >= end)
            return null;
        var index = FindFirstIndex(element => element.StartTime >= start);
        if (index < 0 || _elements[index] is not Point point || point.Time != start)
            return null;
        return new Sequence(_elements.Slice(index));
    }

    /// <summary>
    /// Returns a cut of the sequence for a smaller support.
    /// </summary>
    /// <param name="interval">The new support.</param>
    /// <param name="settings">Optional settings for the operation; <see cref="ComputationSettings.UseKnownPropertyPropagation"/> applies.</param>
    /// <exception cref="ArgumentException">Thrown if the new support is not a subset of the current one.</exception>
    public Sequence Cut(Interval interval, ComputationSettings? settings = null)
        => Cut(interval.Lower, interval.Upper, interval.IsLowerIncluded, interval.IsUpperIncluded, settings);

    /// <summary>
    /// Returns a cut of the sequence for a smaller support.
    /// </summary>
    /// <param name="interval">The new support.</param>
    /// <exception cref="ArgumentException">Thrown if the new support is not a subset of the current one.</exception>
    /// <remarks>Optimized for minimal allocations.</remarks>
    public IEnumerable<Element> CutAsEnumerable(Interval interval)
        => CutAsEnumerable(interval.Lower, interval.Upper, interval.IsLowerIncluded, interval.IsUpperIncluded);

    //todo: write tests for FindFirstIndex, FindLastIndex

    /// <summary>
    /// Runs a binary search for the first element of the sequence that satisfies the predicate, and returns its index.
    /// </summary>
    /// <param name="predicate">The predicate that the element is to be tested against.</param>
    /// <param name="start">Inclusive zero-based index of the start of the range of elements to search within. If not set, defaults to 0.</param>
    /// <param name="end">Non-inclusive zero-based index of the end of the range of elements to search within. If not set, defaults to <see cref="Count"/>.</param>
    /// <returns>The index of the first element that satisfies the predicate, or $-1$ if not found.</returns>
    /// <remarks>As it is based on a binary search, the predicate must divide the sequence in (up to) two parts: the first in which it is `false`, the second in which it is `true`.</remarks>
    /// <exception cref="ArgumentException"><paramref name="start"/> and <paramref name="end"/> do not denote a valid range of elements in the Sequence.</exception>
    public int FindFirstIndex(Predicate<Element> predicate, int? start = null, int? end = null)
    {
        int a = start ?? 0;
        int b = (end ?? Count) - 1;

        if (a > b)
            throw new ArgumentException("Start must be lower or equal than end");

        while (true)
        {
            if (a == b)
                break;

            int middle = (a + b) / 2;
            if (predicate(Elements[middle]))
                b = middle;
            else
                a = a != middle ? middle : b;
        }

        return predicate(Elements[a]) ?  a : -1;
    }

    /// <summary>
    /// Runs a binary search for the last element of the sequence that satisfies the predicate, and returns its index.
    /// </summary>
    /// <param name="predicate">The predicate that the element is to be tested against.</param>
    /// <param name="start">Inclusive zero-based index of the start of the range of elements to search within. If not set, defaults to 0.</param>
    /// <param name="end">Non-inclusive zero-based index of the end of the range of elements to search within. If not set, defaults to <see cref="Count"/>.</param>
    /// <returns>The index of the last element that satisfies the predicate, or -1 if not found</returns>
    /// <remarks>As it is based on a binary search, the predicate must divide the sequence in (up to) two parts: the first in which it is `true`, the second in which it is `false`.</remarks>
    /// <exception cref="ArgumentException"><paramref name="start"/> and <paramref name="end"/> do not denote a valid range of elements in the Sequence.</exception>
    public int FindLastIndex(Predicate<Element> predicate, int? start = null, int? end = null)
    {
        int a = start ?? 0;
        int b = ( end ?? Count ) - 1;

        if (a > b)
            throw new ArgumentException("Start must be lower or equal than end");

        while (true)
        {
            if(a == b)
                break;

            int middle = (a + b) % 2 == 1 ? 
                (a + b) / 2 + 1 :
                (a + b) / 2;
            if (predicate(Elements[middle]))
                a = middle;
            else
                b = b != middle ? middle : a;
        }

        return predicate(Elements[a]) ?  a : -1;
    }

    /// <summary>
    /// Retrieves a range of elements from the sequence, via zero-based indexing.
    /// </summary>
    /// <param name="start">Zero-based index at which the range starts.</param>
    /// <param name="end">Non-inclusive zero-based index at which the range ends.</param>
    /// <returns>The range of elements</returns>
    /// <exception cref="ArgumentException"><paramref name="start"/> and <paramref name="end"/> do not denote a valid range of elements in the Sequence.</exception>
    public IEnumerable<Element> GetRange(int start, int end)
    {
        if (start > end)
            throw new ArgumentException("Start must be lower than end");

        for (int i = start; i < end; i++)
            yield return Elements[i];
    }

    /// <summary>
    /// Returns an equivalent sequence optimized to have the minimum amount of segments.
    /// </summary>
    /// <remarks>
    /// The result is a well-formed sequence [ZS23].
    /// The result is normalized, see <see cref="IsNormalized"/>: this sequence if it already is, otherwise a sequence of the merged elements.
    /// With <see cref="ComputationSettings.UseKnownPropertyPropagation"/>, the merged sequence is known to be normalized; without it, the merged sequence is checked, as other operations check what they would assert, and its <see cref="IsNormalized"/> is computed when first read.
    /// </remarks>
    /// <param name="settings">Optional settings for the operation; <see cref="ComputationSettings.UseKnownPropertyPropagation"/> applies.</param>
    /// <exception cref="InvalidOperationException">If the setting is off and the merged elements can still merge.</exception>
    public Sequence Optimize(ComputationSettings? settings = null)
    {
        // The check of IsNormalized looks for the segment-point-segment triplets that Merge would merge, with the same test, without copying;
        // run directly, it leaves an unknown cache as it is.
        if (NormalizedIfKnown ?? ComputeIsNormalized())
            return this;

        var result = new Sequence(Elements.Merge());
        settings ??= ComputationSettings.Default();
        if (settings.UseKnownPropertyPropagation)
        {
            // Merge leaves no triplet that can merge.
            result._isNormalized = KnownProperties.True;
        }
        else if (!result.ComputeIsNormalized())
        {
            throw new InvalidOperationException("The merged elements can still merge.");
        }

        return result;
    }

    /// <summary>
    /// Returns an equivalent sequence guaranteed to have a <see cref="Point"/> at the given time.
    /// </summary>
    /// <param name="time">Time of the split.</param>
    /// <exception cref="ArgumentException">Thrown if the time of split is outside the sequence support.</exception>
    /// <returns>A new sequence with the enforced split, or this if it's already enforced.</returns>
    public Sequence EnforceSplitAt(Rational time)
    {
        if(!IsDefinedAt(time))
            throw new ArgumentException("The sequence is not defined for the given split time.");

        // The first element that ends after the time, or starts at it, is the point at the time or the segment across it.
        int index = FindFirstIndex(element => element.EndTime > time || element.StartTime == time);
        if (Elements[index] is not Segment segment)
            return this;

        // The elements around the segment are slices of this valid list; the split is checked, and so is each seam.
        var (left, point, right) = segment.Split(time);
        var split = ReadOnlyElementList.CopyOf([left, point, right]);
        var elements = (index > 0, index < Count - 1) switch
        {
            (true, true) => ReadOnlyElementList.Concat(_elements.Slice(0, index), split, _elements.Slice(index + 1)),
            (true, false) => ReadOnlyElementList.Concat(_elements.Slice(0, index), split),
            (false, true) => ReadOnlyElementList.Concat(split, _elements.Slice(index + 1)),
            (false, false) => split
        };
        return new Sequence(elements);
    }

    /// <summary>Returns the earliest boundary location of the supremum.</summary>
    /// <returns>The earliest time where the supremum is a value or one-sided limit.</returns>
    public Rational SupArg() => AsSpan().SupArg();

    /// <summary>Returns the earliest boundary location of the infimum.</summary>
    /// <returns>The earliest time where the infimum is a value or one-sided limit.</returns>
    public Rational InfArg() => AsSpan().InfArg();

    /// <summary>Returns a time in the support attaining the maximum, if one exists.</summary>
    /// <returns>An attaining time, or null if the supremum is unattained.</returns>
    public Rational? MaxArg() => AsSpan().MaxArg();

    /// <summary>Returns a time in the support attaining the minimum, if one exists.</summary>
    /// <returns>An attaining time, or null if the infimum is unattained.</returns>
    public Rational? MinArg() => AsSpan().MinArg();

    /// <summary>Finds the supremum and its earliest boundary location in one traversal.</summary>
    /// <returns>The supremum and its earliest value or one-sided-limit location.</returns>
    public (Rational Value, Rational Time) SupValueAndArg() => AsSpan().SupValueAndArg();

    /// <summary>Finds the infimum and its earliest boundary location in one traversal.</summary>
    /// <returns>The infimum and its earliest value or one-sided-limit location.</returns>
    public (Rational Value, Rational Time) InfValueAndArg() => AsSpan().InfValueAndArg();

    /// <summary>
    /// If the sequence is upper-bounded, i.e. $f(t) &lt;= x$ for any $t$, returns $x$.
    /// Otherwise, returns <see cref="Rational.PlusInfinity"/>
    /// </summary>
    public Rational SupValue()
        => AsSpan().SupValue();

    /// <summary>
    /// If the sequence has a maximum, i.e., exist $x and t^*$ such that $f(t) \le x$ for every $t$ in the support and $f(t^*) = x$, returns $x$.
    /// Otherwise, returns null.
    /// </summary>
    public Rational? MaxValue()
        => AsSpan().MaxValue();

    /// <summary>
    /// If the sequence is lower-bounded, i.e. $f(t) &gt;= x$ for any $t$, returns $x$.
    /// Otherwise, returns <see cref="Rational.MinusInfinity"/>
    /// </summary>
    public Rational InfValue()
        => AsSpan().InfValue();

    /// <summary>
    /// If the sequence has a minimum, i.e., exist $x and t^*$ such that $f(t) \ge x$ for every $t$ in the support and $f(t^*) = x$, returns $x$.
    /// Otherwise, returns null.
    /// </summary>
    public Rational? MinValue()
        => AsSpan().MinValue();
    
    /// <summary>
    /// Fills the gaps of the set of elements within <paramref name="interval"/> with the given value, defaults to $+\infty$.
    /// </summary>
    /// <param name="elements">The set of elements, in time order and with non-overlapping supports.</param>
    /// <param name="interval">The filling interval.</param>
    /// <param name="fillWith">The value filled in; defaults to $+\infty$.</param>
    /// <returns>The elements, with gaps within the filling interval filled with constant elements of value <paramref name="fillWith"/>.</returns>
    /// <remarks>
    /// Elements outside the filling interval are kept unchanged.
    /// If the filling interval is empty, the elements are returned unchanged.
    /// </remarks>
    /// <exception cref="ArgumentException">During enumeration, if the elements are out of order or have overlapping supports.</exception>
    public static IEnumerable<Element> Fill(IEnumerable<Element> elements, Interval interval, Rational? fillWith = null)
        => Fill(elements, interval.Lower, interval.Upper, interval.IsLowerIncluded, interval.IsUpperIncluded, fillWith);

    /// <summary>
    /// Fills the gaps of the set of elements within <paramref name="fillFrom"/> and <paramref name="fillTo"/> with the given value, defaults to $+\infty$.
    /// </summary>
    /// <param name="elements">The set of elements, in time order and with non-overlapping supports.</param>
    /// <param name="fillFrom">Left endpoint of the filling interval.</param>
    /// <param name="fillTo">Right endpoint of the filling interval.</param>
    /// <param name="isFromIncluded">If true, left endpoint is inclusive.</param>
    /// <param name="isToIncluded">If true, right endpoint is inclusive.</param>
    /// <param name="fillWith">The value filled in. Defaults to $+\infty$</param>
    /// <returns>The elements, with gaps within the filling interval filled with constant elements of value <paramref name="fillWith"/>.</returns>
    /// <remarks>Elements outside the filling interval are kept unchanged. If the filling interval is empty, the elements are returned unchanged.</remarks>
    /// <exception cref="ArgumentException">If the filling interval is not valid.</exception>
    /// <exception cref="ArgumentException">During enumeration, if the elements are out of order or have overlapping supports.</exception>
    public static IEnumerable<Element> Fill(
        IEnumerable<Element> elements,
        Rational fillFrom,
        Rational fillTo,
        bool isFromIncluded = true,
        bool isToIncluded = false,
        Rational? fillWith = null
    )
        => elements.Fill(fillFrom, fillTo, isFromIncluded, isToIncluded, fillWith);

    #endregion Methods

    #region Json Methods

    /// <summary>
    /// Returns string serialization in Json format.
    /// </summary>
    public override string ToString()
    {
        return JsonConvert.SerializeObject(this, new RationalNewtonsoftJsonConverter());
    }

    /// <summary>
    /// Deserializes a Sequence.
    /// </summary>
    public static Sequence FromJson(string json)
    {
        var sequence = JsonConvert.DeserializeObject<Sequence>(json, new RationalNewtonsoftJsonConverter());
        if (sequence == null)
            throw new InvalidOperationException("Invalid JSON format.");
        return sequence;
    }

    /// <summary>
    /// Returns a string containing C# code to create this Sequence.
    /// Useful to copy and paste from a debugger into another test or notebook for further investigation.
    /// </summary>
    public string ToCodeString(bool formatted = false, int indentation = 0)
    {
        var newline = formatted ? "\n" : "";

        var sb = new StringBuilder();
        sb.Append($"{tabs(0)}new Sequence({newline}");
        sb.Append($"{Elements.ToCodeString(formatted, indentation + 1)}{newline}");
        sb.Append($"{tabs(0)})");

        return sb.ToString();

        string tabs(int n)
        {
            if (!formatted)
                return "";
            var sbt = new StringBuilder();
            for (int i = 0; i < indentation + n; i++)
                sbt.Append("\t");
            return sbt.ToString();
        }
    }

    /// <summary>
    /// Return a string containing code to create an equivalent of this Sequence in a (min,+) playground.
    /// </summary>
    public string ToMppgString()
    {
        var elementsMppg = Elements
            .Select(e => e.ToMppgString());
        return string.Join(' ', elementsMppg);
    }

    #endregion Json Methods

    #region Basic manipulations

    /// <summary>
    /// Scales the sequence by a multiplicative factor.
    /// </summary>
    public Sequence Scale(Rational scaling)
    {
        return Elements.Scale(scaling)
            .ToSequence();
    }

    /// <summary>
    /// Scales the sequence by a multiplicative factor, i.e. $g(t) = k \cdot f(t)$.
    /// </summary>
    public static Sequence operator *(Sequence sequence, Rational scaling)
    {
        return sequence.Scale(scaling);
    }

    /// <summary>
    /// Scales the sequence by a multiplicative factor, i.e. $g(t) = k \cdot f(t)$.
    /// </summary>
    public static Sequence operator *(Rational scaling, Sequence sequence)
    {
        return sequence.Scale(scaling);
    }

    /// <summary>
    /// Scales down the sequence by a multiplicative factor, i.e. $g(t) = f(t) / k$.
    /// </summary>
    public static Sequence operator /(Sequence sequence, Rational scaling)
    {
        return sequence.Scale(1 / scaling);
    }

    /// <summary>
    /// Delays the support by the given time quantity, i.e. $f(t - T)$, with $T \ge 0$.
    /// </summary>
    /// <param name="delay">The finite non-negative delay.</param>
    /// <param name="prependWithZero">Whether to fill the added initial interval with zero; a positive delay requires a finite left endpoint when true.</param>
    /// <returns>The delayed sequence, or this sequence when the delay is zero.</returns>
    /// <exception cref="ArgumentException">If <paramref name="delay"/> is either negative or infinite.</exception>
    /// <exception cref="ArgumentException">If <paramref name="delay"/> is positive, <paramref name="prependWithZero"/> is true, and the support is left-unbounded.</exception>
    /// <seealso cref="Forward"/>
    /// <seealso cref="HorizontalShift"/>
    public Sequence Delay(Rational delay, bool prependWithZero = true)
    {
        if (delay == 0)
            return this;

        return Elements.Delay(delay, prependWithZero)
            .ToSequence();
    }

    /// <summary>
    /// Brings forward the support by the given time quantity, i.e. $f(t + T)$, with $T \ge 0$.
    /// </summary>
    /// <exception cref="ArgumentException">If <paramref name="time"/> is either negative or infinite.</exception>
    /// <seealso cref="Delay"/>
    /// <seealso cref="HorizontalShift"/>
    public Sequence Forward(Rational time)
    {
        if (time == 0)
            return this;

        return Elements.Forward(time)
            .ToSequence();
    }

    /// <summary>
    /// Shifts the sequence horizontally to the right, i.e. $g(t) = f(t - T)$.
    /// If $T \ge 0$, it behaves like <see cref="Delay(Rational, bool)"/> (with its default zero prefix).
    /// If $T &lt; 0$, it behaves like <see cref="Forward(Rational)"/>.
    /// </summary>
    /// <param name="shift">The finite signed shift.</param>
    /// <returns>The shifted sequence, or this sequence when the shift is zero.</returns>
    /// <exception cref="ArgumentException">If <paramref name="shift"/> is infinite.</exception>
    /// <exception cref="ArgumentException">If <paramref name="shift"/> is positive and the support is left-unbounded.</exception>
    /// <seealso cref="Delay"/>
    /// <seealso cref="Forward"/>
    public Sequence HorizontalShift(Rational shift)
    {
        if (shift == 0)
            return this;
        else if (shift >= 0)
            return Delay(shift);
        else
            return Forward(-shift);
    }

    /// <summary>
    /// Shifts the sequence vertically by an additive factor.
    /// </summary>
    /// <param name="shift">The additive factor.</param>
    /// <param name="exceptOrigin">
    /// If false, which is the default, the shift applies to every element.
    /// If true, an element at $t = 0$ is left as it is, which matters only for a sequence that contains one.
    /// </param>
    public Sequence VerticalShift(Rational shift, bool exceptOrigin = false)
    {
        if (shift == 0)
            return this;

        return Elements.VerticalShift(shift, exceptOrigin)
            .ToSequence();
    }

    /// <summary>
    /// Shifts the sequence vertically by an additive factor.
    /// </summary>
    public static Sequence operator +(Sequence sequence, Rational shift)
    {
        return sequence.VerticalShift(shift);
    }

    /// <summary>
    /// Shifts the sequence vertically by an additive factor.
    /// </summary>
    public static Sequence operator +(Rational shift, Sequence sequence)
    {
        return sequence.VerticalShift(shift);
    }

    /// <summary>
    /// Shifts the sequence vertically by a subtractive factor.
    /// </summary>
    public static Sequence operator -(Sequence sequence, Rational shift)
    {
        return sequence.VerticalShift(-shift);
    }

    /// <summary>
    /// Concatenates two sequences.
    /// </summary>
    /// <param name="a">The first sequence of the concatenation. It must be finite in its right end.</param>
    /// <param name="b">The second sequence of the concatenation. It must be finite in its left end.</param>
    /// <param name="preserveDelay">
    /// If $b$ starts later than $t = 0$, and this option is `true`, this gap will be preserved in the concatenation with an infinite-valued segment.
    /// Otherwise, the gap is removed as if $b$ started from $t = 0$.
    /// </param>
    /// <param name="preserveShift">
    /// Let $b(0)$ be starting value of $b$, if $b(0)$ is not $0$ and this option is `true`, this shift will be preserved in the concatenation.
    /// Otherwise, the shift is removed as if $b(0) = 0$.
    /// </param>
    /// <returns>The sequence obtained from concatenating sequence <paramref name="b"/> at the end of sequence <paramref name="a"/>.</returns>
    /// <exception cref="ArgumentException">If either sequence is infinite at the end where concatenation happens.</exception>
    public static Sequence Concat(Sequence a, Sequence b, bool preserveDelay = false, bool preserveShift = false)
    {
        var aEndingValue = a.IsRightClosed ? a.ValueAt(a.DefinedUntil) : a.LeftLimitAt(a.DefinedUntil);
        var bStartingValue = b.IsLeftClosed ? b.ValueAt(b.DefinedFrom) : b.RightLimitAt(b.DefinedFrom);

        if (aEndingValue.IsInfinite)
            throw new ArgumentException("Left sequence is infinite in its right end, cannot concatenate.");

        if (bStartingValue.IsInfinite)
            throw new ArgumentException("Right sequence is infinite in its left end, cannot concatenate.");

        var displacedB = preserveDelay ? b.Delay(a.DefinedUntil, prependWithZero: false) : b.Delay(a.DefinedUntil - b.DefinedFrom, prependWithZero: false);
        displacedB = preserveShift ? displacedB.VerticalShift(aEndingValue) : displacedB.VerticalShift(aEndingValue - bStartingValue);

        IEnumerable<Element> elements = a.Elements;
        if (displacedB.DefinedFrom > a.DefinedUntil)
        {
            // The delay was preserved, so the two operands do not meet and the concatenation is infinite between them.
            // The infinite part is the open interval: each endpoint belongs to the operand that defines it.
            if (a.IsRightOpen)
                elements = elements.Append(new Point(time: a.DefinedUntil, value: aEndingValue));

            elements = elements.Append(Segment.PlusInfinite(a.DefinedUntil, displacedB.DefinedFrom));

            if (displacedB.IsLeftOpen)
                elements = elements.Append(Point.PlusInfinite(displacedB.DefinedFrom));
        }
        else if (a.IsRightOpen && b.IsLeftOpen)
        {
            elements = elements.Append(new Point(time: a.DefinedUntil, value: aEndingValue));
        }

        var sequence = new Sequence(elements.Concat(displacedB.Elements));
        return sequence;
    }

    /// <summary>
    /// Concatenates two sequences.
    /// Let $t$ be the right edge of <paramref name="a"/> and $x$ its value.
    /// Then <paramref name="b"/> is concatenated at $t$, starting from value $x +$ <paramref name="addedShift"/>.
    /// </summary>
    /// <param name="a">The first sequence of the concatenation. It must be finite in its right end.</param>
    /// <param name="b">The second sequence of the concatenation. It must be finite in its left end.</param>
    /// <param name="addedShift">
    /// The concatenation will have an additional shift of this size.
    /// </param>
    /// <returns>The sequence obtained from concatenating sequence <paramref name="b"/> at the end of sequence <paramref name="a"/>.</returns>
    /// <exception cref="ArgumentException">If either sequence is infinite at the end where concatenation happens.</exception>
    public static Sequence Concat(Sequence a, Sequence b, Rational addedShift)
    {
        var aEndingValue = a.IsRightClosed ? a.ValueAt(a.DefinedUntil) : a.LeftLimitAt(a.DefinedUntil);
        var bStartingValue = b.IsLeftClosed ? b.ValueAt(b.DefinedFrom) : b.RightLimitAt(b.DefinedFrom);

        if (aEndingValue.IsInfinite)
            throw new ArgumentException("Left sequence is infinite in its right end, cannot concatenate.");

        if (bStartingValue.IsInfinite)
            throw new ArgumentException("Right sequence is infinite in its left end, cannot concatenate.");

        var displacedB = b
            // reset to origin
            .Delay(a.DefinedUntil - b.DefinedFrom, prependWithZero: false)
            .VerticalShift(aEndingValue - bStartingValue)
            // apply added shift
            .VerticalShift(addedShift);

        IEnumerable<Element> elements;
        if (a.IsRightOpen && b.IsLeftOpen)
            elements = a.Elements
                .Append(new Point(time: a.DefinedUntil, value: aEndingValue))
                .Concat(displacedB.Elements);
        else
            elements = a.Elements
                .Concat(displacedB.Elements);

        var sequence = new Sequence(elements);
        return sequence;
    }

    /// <summary>
    /// Concatenates a set of sequences, in the order they are provided.
    /// </summary>
    /// <param name="sequences">
    /// The sequences to be concatenated.
    /// They must be finite at each point of concatenation.
    /// </param>
    /// <param name="preserveDelay">
    /// For each concatenation, let $b$ be the second sequence.
    /// If $b$ starts later than $t = 0$, and this option is `true`, this gap will be preserved in the concatenation with an infinite-valued segment.
    /// Otherwise, the gap is removed as if $b$ started from $t = 0$.
    /// </param>
    /// <param name="preserveShift">
    /// For each concatenation, let $b$ be the second sequence.
    /// Let $b(0)$ be starting value of $b$, if $b(0)$ is not $0$ and this option is `true`, this shift will be preserved in the concatenation.
    /// Otherwise, the shift is removed as if $b(0) = 0$.
    /// </param>
    /// <returns>The sequence obtained from concatenating all the sequences.</returns>
    /// <exception cref="ArgumentException">If any sequence is infinite at an end where concatenation happens</exception>
    public static Sequence Concat(IEnumerable<Sequence> sequences, bool preserveDelay = false, bool preserveShift = false)
    {
        return sequences.Aggregate((a, b) =>
            Concat(a, b, preserveDelay: preserveDelay, preserveShift: preserveShift));
    }

    /// <summary>
    /// Computes a non-negative version of this sequence, 
    /// i.e. a curve $g(t) = f(t)$ if $f(t) > 0$, $g(t) = 0$ otherwise.
    /// </summary>
    public Sequence ToNonNegative()
        => NonNegativeIfKnown == true
            ? this
            : Maximum(
                this, 
                Sequence.Zero(DefinedFrom, DefinedUntil, isEndIncluded: true), 
                cutToOverlap: true
            );

    /// <summary>
    /// Computes a left-continuous version of this sequence.
    /// </summary>
    public Sequence ToLeftContinuous()
        => LeftContinuousIfKnown == true
            ? this
            : Elements.ToLeftContinuous()
                .ToSequence();

    /// <summary>
    /// Computes a right-continuous version of this sequence.
    /// </summary>
    public Sequence ToRightContinuous()
        => RightContinuousIfKnown == true
            ? this
            : Elements.ToRightContinuous()
                .ToSequence();

    /// <summary>
    /// Enforces $f(t) = f(t^+)$, i.e. right-continuity at <paramref name="time"/>.
    /// </summary>
    /// <param name="time">The instant $t$, in the support and before its end.</param>
    /// <returns>The sequence with its right limit at <paramref name="time"/> as its value there, and unchanged elsewhere.</returns>
    /// <exception cref="ArgumentException">If <paramref name="time"/> is not in the support, or is its end, where the sequence has no right limit.</exception>
    public Sequence WithRightContinuousAt(Rational time)
        => WithValueAt(time, RightLimitAt(time));

    /// <summary>
    /// Enforces $f(t) = f(t^-)$, i.e. left-continuity at <paramref name="time"/>.
    /// </summary>
    /// <param name="time">The instant $t$, in the support and after its start.</param>
    /// <returns>The sequence with its left limit at <paramref name="time"/> as its value there, and unchanged elsewhere.</returns>
    /// <exception cref="ArgumentException">If <paramref name="time"/> is not in the support, or is its start, where the sequence has no left limit.</exception>
    public Sequence WithLeftContinuousAt(Rational time)
        => WithValueAt(time, LeftLimitAt(time));

    /// <summary>
    /// Enforces $f(t) = v$.
    /// </summary>
    /// <param name="time">The instant $t$, in the support.</param>
    /// <param name="value">The value $v$ to be enforced.</param>
    /// <returns>The sequence with <paramref name="value"/> at <paramref name="time"/>, and unchanged elsewhere.</returns>
    /// <exception cref="ArgumentException">If <paramref name="time"/> is not in the support.</exception>
    public Sequence WithValueAt(Rational time, Rational value)
    {
        if (ValueAt(time) == value)
            return this;

        var before = time == DefinedFrom ? [] : CutAsEnumerable(DefinedFrom, time, IsLeftClosed, false);
        var after = time == DefinedUntil ? [] : CutAsEnumerable(time, DefinedUntil, false, IsRightClosed);
        return before
            .Append(new Point(time, value))
            .Concat(after)
            .ToSequence();
    }

    /// <summary>
    /// Computes the lower pseudo-inverse of the sequence,
    /// $f^{-1}_\downarrow(x) = \inf \left\{ t : f(t) \ge x \right\}$, where $t \in Support(f)$ and $x \in Image(f)$.
    /// </summary>
    /// <param name="startFromZero">
    /// If true, $f^{-1}_\downarrow(x)$ is defined from $x = 0$, rather than only in $Image(f)$.
    /// At a height from 0 below $Image(f)$, the result is the start of the support.
    /// If every value of the sequence is negative, the result is a point at height 0 with value $+\infty$.
    /// </param>
    /// <exception cref="ArgumentException">If the sequence is not non-decreasing.</exception>
    /// <remarks>
    /// The result of this operation is left-continuous, thus is revertible, i.e. $\left(f^{-1}_\downarrow\right)^{-1}_\downarrow = f$, only if $f$ is left-continuous, see [DNC18] § 3.2.1 .
    /// If there are jumps or plateaus at the endpoints, those may also be lost during pseudoinversion. 
    /// Algorithmic properties discussed in [ZNS23b]. 
    /// </remarks>
    public Sequence LowerPseudoInverse(bool startFromZero = false)
    {
        return Elements
            .LowerPseudoInverse(startFromZero)
            .ToSequence();
    }

    /// <summary>
    /// Computes the upper pseudo-inverse function,
    /// $f^{-1}_\uparrow(x) = \sup \left\{ t : f(t) \le x \right\}$, where $t \in Support(f)$ and $x \in Image(f)$.
    /// </summary>
    /// <param name="startFromZero">
    /// If true, $f^{-1}_\uparrow(x)$ is defined from $x = 0$, rather than only in $Image(f)$.
    /// At a height from 0 below $Image(f)$, the result is $-\infty$.
    /// If every value of the sequence is negative, the result is a point at height 0 whose value is the end of the support.
    /// </param>
    /// <exception cref="ArgumentException">If the sequence is not non-decreasing.</exception>
    /// <remarks>
    /// The result of this operation is right-continuous, thus is revertible, i.e. $\left(f^{-1}_\uparrow\right)^{-1}_\uparrow = f$, only if $f$ is right-continuous, see [DNC18] § 3.2.1 .
    /// If there are jumps or plateaus at the endpoints, those may also be lost during pseudoinversion. 
    /// Algorithmic properties discussed in [ZNS23b].
    /// </remarks>
    public Sequence UpperPseudoInverse(bool startFromZero = false)
    {
        return Elements
            .UpperPseudoInverse(startFromZero)
            .ToSequence();
    }

    /// <summary>
    /// Computes the lower pseudo-inverse at height <paramref name="y"/>, $f^{-1}_\downarrow(y) = \inf \left\{ t \in D \mid f(t) \ge y \right\}$, over the domain $D$ of the sequence.
    /// </summary>
    /// <param name="y">The height.</param>
    /// <returns>The infimum, $+\infty$ if no instant has $f(t) \ge y$.</returns>
    /// <exception cref="ArgumentException">If the sequence is not non-decreasing.</exception>
    /// <remarks>
    /// Below the image of the sequence every instant qualifies, and the result is the start of the domain.
    /// Above the image no instant qualifies, and the result is $+\infty$.
    /// After <see cref="IsNonDecreasing"/>, which is cached, the cost is a binary search over the elements, $O(\log n)$.
    /// </remarks>
    public Rational LowerPseudoInverseAt(Rational y)
    {
        if (!IsNonDecreasing)
            throw new ArgumentException("The lower pseudo-inverse is defined only for non-decreasing functions");

        // as the sequence is non-decreasing, the elements with a value at or above y are a suffix
        var index = FindFirstIndex(element => element switch
        {
            Point point => point.Value >= y,
            Segment segment => segment.Slope == 0 ? segment.RightLimitAtStartTime >= y : segment.LeftLimitAtEndTime > y,
            _ => throw new InvalidCastException()
        });
        if (index == -1)
            return Rational.PlusInfinity;

        return Elements[index] switch
        {
            Point point => point.Time,
            Segment segment => segment.RightLimitAtStartTime >= y
                ? segment.StartTime
                : segment.StartTime + (y - segment.RightLimitAtStartTime) / segment.Slope,
            _ => throw new InvalidCastException()
        };
    }

    /// <summary>
    /// Computes the upper pseudo-inverse at height <paramref name="y"/>, $f^{-1}_\uparrow(y) = \sup \left\{ t \in D \mid f(t) \le y \right\}$, over the domain $D$ of the sequence.
    /// </summary>
    /// <param name="y">The height.</param>
    /// <returns>The supremum, $-\infty$ if no instant has $f(t) \le y$.</returns>
    /// <exception cref="ArgumentException">If the sequence is not non-decreasing.</exception>
    /// <remarks>
    /// Below the image of the sequence no instant qualifies, and the result is $-\infty$.
    /// Above the image every instant qualifies, and the result is the end of the domain.
    /// After <see cref="IsNonDecreasing"/>, which is cached, the cost is a binary search over the elements, $O(\log n)$.
    /// </remarks>
    public Rational UpperPseudoInverseAt(Rational y)
    {
        if (!IsNonDecreasing)
            throw new ArgumentException("The upper pseudo-inverse is defined only for non-decreasing functions");

        // as the sequence is non-decreasing, the elements with a value at or below y are a prefix
        var index = FindLastIndex(element => element switch
        {
            Point point => point.Value <= y,
            Segment segment => segment.Slope == 0 ? segment.RightLimitAtStartTime <= y : segment.RightLimitAtStartTime < y,
            _ => throw new InvalidCastException()
        });
        if (index == -1)
            return Rational.MinusInfinity;

        return Elements[index] switch
        {
            Point point => point.Time,
            Segment segment => segment.Slope == 0 || segment.LeftLimitAtEndTime <= y
                ? segment.EndTime
                : segment.StartTime + (y - segment.RightLimitAtStartTime) / segment.Slope,
            _ => throw new InvalidCastException()
        };
    }

    /// <summary>
    /// Computes the horizontal deviation between the two sequences, $hDev(f, g)$.
    /// It is measured from the heights both sequences cover, the overlap of their images, and is undefined where the images do not overlap.
    /// </summary>
    /// <param name="f">Must be non-negative and non-decreasing.</param>
    /// <param name="g">Must be non-negative and non-decreasing.</param>
    /// <param name="settings">Settings for the computation.</param>
    /// <returns>A non-negative horizontal deviation.</returns>
    /// <exception cref="ArgumentException">If either operand is negative or decreasing somewhere, or if their images do not overlap.</exception>
    /// <remarks>
    /// Defined in [TBP-SEQ-DEV] Definition 19, as the counterpart for sequences of <see cref="Curve.HorizontalDeviation(Unipi.Nancy.MinPlusAlgebra.Curve,Unipi.Nancy.MinPlusAlgebra.Curve,Unipi.Nancy.MinPlusAlgebra.ComputationSettings?)"/>.
    /// The algorithm is chosen by <see cref="ComputationSettings.HorizontalDeviationStrategy"/>.
    /// For the conditions under which it matches the deviation between curves, see [TBP-SEQ-DEV] Corollary 35.
    /// The operands may take the value $+\infty$, as cuts of a delay service curve do, [TBP-SEQ-DEV] Theorem 25.
    /// This deviation is not monotone in $g$, unlike the deviation between curves, [TBP-SEQ-DEV] Remark 22.
    /// Under the pseudo-inverse strategies, a long deviation is the largest of the suprema over chunks of the shared heights, which partition them, see <see cref="ComputationSettings.UseParallelHorizontalDeviation"/>.
    /// </remarks>
    public static Rational HorizontalDeviation(Sequence f, Sequence g, ComputationSettings? settings = null)
    {
        settings ??= ComputationSettings.Default();
        if (!f.IsNonNegative || !g.IsNonNegative)
            throw new ArgumentException("The arguments must be non-negative.");
        if (!f.IsNonDecreasing || !g.IsNonDecreasing)
            throw new ArgumentException("The arguments must be non-decreasing.");

        // the deviation is measured from the overlap of the images, which must include a finite height, [TBP-SEQ-DEV] § 4.2
        var imageOverlap = Interval.Intersection(f.Image, g.Image)
            ?? throw new ArgumentException("The two sequences do not have an overlapping image.");
        if (imageOverlap.Lower.IsPlusInfinite)
            throw new ArgumentException("The two sequences do not have a finite height in common.");

        if (imageOverlap.Upper.IsPlusInfinite)
        {
            // both operands reach +inf: truncating both at M, above all their finite values, does not change the deviation, [TBP-SEQ-DEV] § 4.2
            var m = Rational.Max(f.FiniteSupValue(), g.FiniteSupValue()) + 1;
            return HorizontalDeviation(f.Truncate(m, settings), g.Truncate(m, settings), settings);
        }

        switch (settings.HorizontalDeviationStrategy)
        {
            // the deconvolution strategies are not established for sequences
            case HorizontalDeviationStrategy.Composition:
            case HorizontalDeviationStrategy.CompositionDeconvolution:
                return HorizontalDeviationFunction(f, g, settings).SupValue();

            case HorizontalDeviationStrategy.PseudoInverseGap:
            case HorizontalDeviationStrategy.PseudoInverseDeconvolution:
            {
                // If the images share a single height, the gap there is the only one.
                if (imageOverlap.Lower == imageOverlap.Upper)
                    return Rational.Max(g.LowerPseudoInverseAt(imageOverlap.Lower) - f.LowerPseudoInverseAt(imageOverlap.Lower), 0);

                // The height form of [TBP-SEQ-DEV] § 4.5: the largest gap between the lower pseudo-inverses over the overlap of the images, or 0 if every gap is negative.
                var fWindow = GetHeightWindow(f, imageOverlap);
                var gWindow = GetHeightWindow(g, imageOverlap);
                // The work is the inversion of the elements of each sequence that cover the shared heights.
                var chunkBudget = settings.UseParallelHorizontalDeviation && settings.DegreeOfParallelism > 1
                    ? GetPointwisePairChunkBudget((long)fWindow.Count + gWindow.Count, settings.HorizontalDeviationParallelizationThreshold)
                    : 1;

                if (chunkBudget > 1)
                {
                    // The chunks are a partition of the shared heights, so the largest of their suprema is the supremum of the gap.
                    // Each chunk inverts only the elements of each sequence that cover its own heights.
                    var chunkGapSupremum = ComputeSupremumInParallel(
                        support: imageOverlap,
                        boundaries: GetEvenBoundaries(imageOverlap, settings.DegreeOfParallelism, chunkBudget),
                        chunkSupremum: chunk => GetHeightWindow(g, chunk).LowerPseudoInverse().Cut(chunk)
                            .Subtraction(GetHeightWindow(f, chunk).LowerPseudoInverse().Cut(chunk))
                            .SupValue(),
                        settings: settings
                    );
                    return Rational.Max(chunkGapSupremum, 0);
                }
                else
                {
                    // Each pseudo-inverse is taken over the elements of its sequence that cover the shared heights.
                    var gLpiCut = gWindow.LowerPseudoInverse()
                        .Cut(imageOverlap);
                    var fLpiCut = fWindow.LowerPseudoInverse()
                        .Cut(imageOverlap);
                    return Rational.Max(gLpiCut.Subtraction(fLpiCut)
                        .SupValue(), 0);
                }
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(settings), settings.HorizontalDeviationStrategy, "Unknown horizontal deviation strategy.");
        }
    }

    /// <summary>
    /// Returns the elements that cover the given heights.
    /// The domain of their <see cref="LowerPseudoInverse(bool)"/> contains <paramref name="heights"/>.
    /// </summary>
    /// <param name="sequence">A non-decreasing sequence whose image contains <paramref name="heights"/>.</param>
    /// <param name="heights">A finite interval of heights within the image.</param>
    /// <returns>
    /// The elements from the one before the first that reaches the lowest height, if any, to the first that reaches the highest, or the one after it if the highest is only its left limit.
    /// </returns>
    private static ReadOnlyElementList GetHeightWindow(Sequence sequence, Interval heights)
    {
        // The largest value an element takes or approaches; it grows along a non-decreasing sequence, so a binary search finds where it reaches a height.
        static Rational Reach(Element element)
            => element is Point point ? point.Value : ((Segment)element).LeftLimitAtEndTime;

        // The element before the first that reaches the lowest height puts a jump over that height among the elements returned.
        int first = Math.Max(sequence.FindFirstIndex(element => Reach(element) >= heights.Lower) - 1, 0);
        int reached = sequence.FindFirstIndex(element => Reach(element) >= heights.Upper);
        // A segment that only approaches the highest height is followed by a point that reaches it.
        int last = reached == -1 ? sequence.Count - 1 : Math.Min(reached + 1, sequence.Count - 1);
        return sequence.ElementList.Slice(first, last - first + 1);
    }

    /// <summary>
    /// Computes the vertical deviation between the two sequences, $vDev(f, g)$.
    /// It is measured over the times both sequences are defined at, the intersection of their supports, and is undefined where the supports do not intersect.
    /// </summary>
    /// <param name="f">The first operand.</param>
    /// <param name="g">The second operand.</param>
    /// <param name="settings">Settings for the computation.</param>
    /// <returns>A vertical deviation, which may be negative.</returns>
    /// <exception cref="ArgumentException">If the supports do not intersect.</exception>
    /// <exception cref="UndeterminedResultException">If both operands are $+\infty$, or both $-\infty$, at a shared time, where their difference is undefined.</exception>
    /// <remarks>
    /// Defined in [TBP-SEQ-DEV] Definition 16, as the counterpart for sequences of <see cref="Curve.VerticalDeviation(Curve,Curve,ComputationSettings?)"/>.
    /// It is the supremum of <see cref="Subtraction(Sequence,Sequence)"/>.
    /// For cuts of curves, it matches the vertical deviation between them, [TBP-SEQ-DEV] Theorem 17.
    /// A long deviation is the largest of the suprema over chunks of the shared support, which partition it, see <see cref="ComputationSettings.UseParallelVerticalDeviation"/>.
    /// </remarks>
    public static Rational VerticalDeviation(Sequence f, Sequence g, ComputationSettings? settings = null)
    {
        var support = Interval.Intersection(f.Support, g.Support);
        if (support is null)
            throw new ArgumentException("The sequences share no time.");

        settings ??= ComputationSettings.Default();
        // The search goes through the elements of both sequences, so their total count measures the work.
        var chunkBudget = settings.UseParallelVerticalDeviation && settings.DegreeOfParallelism > 1
            ? GetPointwisePairChunkBudget((long)f.Count + g.Count, settings.VerticalDeviationParallelizationThreshold)
            : 1;

        if (chunkBudget > 1)
        {
            // The shared support is partitioned at the start times of evenly spaced elements of both operands, each chunk with its own supremum.
            // The chunks are a partition of the shared support, so the largest of their suprema is the supremum of f - g.
            return ComputeSupremumInParallel(
                support: support.Value,
                boundaries: GetPointwisePairBoundaries(f, g, support.Value, settings.DegreeOfParallelism, chunkBudget),
                chunkSupremum: chunk => f.CutAsEnumerable(chunk)
                    .Subtraction(g.CutAsEnumerable(chunk))
                    .SupValue(),
                settings: settings
            );
        }
        else
        {
            return f.Elements.Subtraction(g.Elements)
                .SupValue();
        }
    }

    /// <summary>
    /// Computes the horizontal deviation function between the two sequences, $hDev(f, g, t)$.
    /// It is measured from the heights both sequences cover, the overlap of their images, and is undefined where the images do not overlap.
    /// </summary>
    /// <param name="f">Must be non-negative and non-decreasing.</param>
    /// <param name="g">Must be non-negative and non-decreasing.</param>
    /// <param name="settings">Settings for the computation.</param>
    /// <returns>
    /// A non-negative horizontal deviation function, defined at the times where the range of values <paramref name="f"/> covers meets the overlap of the images.
    /// </returns>
    /// <exception cref="ArgumentException">If either operand is negative or decreasing somewhere, or if their images do not overlap.</exception>
    /// <remarks>
    /// Defined in [TBP-SEQ-DEV] Definition 19, as the counterpart for sequences of <see cref="Curve.HorizontalDeviationFunction(Unipi.Nancy.MinPlusAlgebra.Curve,Unipi.Nancy.MinPlusAlgebra.Curve,Unipi.Nancy.MinPlusAlgebra.ComputationSettings?)"/>.
    /// At each time $t$, the result is how long after $t$ $g$ first reaches the right limit of $f$ at $t$, or 0 if it already has, [TBP-SEQ-DEV] Proposition 27.
    /// For the conditions under which it matches the deviation function between curves, see [TBP-SEQ-DEV] Theorem 33.
    /// The operands may take the value $+\infty$, as cuts of a delay service curve do, [TBP-SEQ-DEV] Theorem 25.
    /// This deviation is not monotone in $g$, unlike the deviation between curves, [TBP-SEQ-DEV] Remark 22.
    /// </remarks>
    public static Sequence HorizontalDeviationFunction(Sequence f, Sequence g, ComputationSettings? settings = null)
    {
        if (!f.IsNonNegative || !g.IsNonNegative)
            throw new ArgumentException("The arguments must be non-negative.");
        if (!f.IsNonDecreasing || !g.IsNonDecreasing)
            throw new ArgumentException("The arguments must be non-decreasing.");

        // the deviation is measured from the overlap of the images, which must include a finite height, [TBP-SEQ-DEV] § 4.2
        var imageOverlap = Interval.Intersection(f.Image, g.Image)
            ?? throw new ArgumentException("The two sequences do not have an overlapping image.");
        if (imageOverlap.Lower.IsPlusInfinite)
            throw new ArgumentException("The two sequences do not have a finite height in common.");

        if (imageOverlap.Upper.IsPlusInfinite)
        {
            // both operands reach +inf: they are truncated at M, above all their finite values, and measured from the heights below M,
            // which leaves out the times after f becomes +inf, [TBP-SEQ-DEV] § 4.2
            var m = Rational.Max(f.FiniteSupValue(), g.FiniteSupValue()) + 1;
            (f, g) = (f.Truncate(m, settings), g.Truncate(m, settings));
            imageOverlap = new Interval(imageOverlap.Lower, m, imageOverlap.IsLowerIncluded, false);
        }

        return HorizontalDeviationFunction(f, g, imageOverlap);
    }

    /// <summary>
    /// The horizontal deviation function between two non-negative, non-decreasing sequences, measured from the given overlap of their images, which must be finite.
    /// </summary>
    private static Sequence HorizontalDeviationFunction(Sequence f, Sequence g, Interval imageOverlap)
    {
        // The times whose covered range, from left to right limit, meets the image overlap, [TBP-SEQ-DEV] § 4.1.
        // The first is where f reaches the lower end of the overlap, the last where f passes its upper end,
        // each end reached or passed strictly where the overlap excludes it.
        var fCutStart = imageOverlap.IsLowerIncluded
            ? f.LowerPseudoInverseAt(imageOverlap.Lower)
            : FirstPassageAbove(imageOverlap.Lower);
        if (fCutStart.IsPlusInfinite)
            throw new InvalidOperationException("The first operand does not reach the overlap of the images.");

        var fCutEnd = imageOverlap.IsUpperIncluded
            ? FirstPassageAbove(imageOverlap.Upper)
            : f.LowerPseudoInverseAt(imageOverlap.Upper);
        if (fCutEnd.IsPlusInfinite)
            fCutEnd = f.DefinedUntil;
        var isStartIncluded = CoveredRangeMeets(fCutStart);
        var isEndIncluded = CoveredRangeMeets(fCutEnd);

        // This is $\hat{f}$: at each point, the top of its covered range within the overlap, [TBP-SEQ-DEV] § 4.1,
        // which does not depend on the value f takes at a jump.
        var fCut = f.CutAsEnumerable(fCutStart, fCutEnd, isStartIncluded, isEndIncluded)
            .Select(element => element is Point point
                ? new Point(point.Time, Rational.Min(RightValue(point.Time), imageOverlap.Upper))
                : element)
            .ToSequence();

        var gCutStart = imageOverlap.Lower == g.InfValue()
            ? g.DefinedFrom
            : g.LowerPseudoInverseAt(imageOverlap.Lower);
        var gCutEnd = imageOverlap.Upper == g.SupValue()
            ? g.DefinedUntil
            : g.UpperPseudoInverseAt(imageOverlap.Upper);
        var identity = fCutStart < fCutEnd ?
            new Sequence([
                new Point(fCutStart, fCutStart),
                new Segment(fCutStart, fCutEnd, fCutStart, 1),
                new Point(fCutEnd, fCutEnd)
            ]) :
            new Sequence([new Point(fCutEnd, fCutEnd)]);
        Sequence hdevT;
        if (gCutEnd > gCutStart)
        {
            // image of $\hat{g}$ matches the image overlap => can use the composition method.
            // The following is $\hat{g}$: note that the start and endpoint are forced to match the overlap interval
            var gCut = g.CutAsEnumerable(gCutStart, gCutEnd, false, false)
                .Prepend(new Point(gCutStart, imageOverlap.Lower))
                .Append(new Point(gCutEnd, imageOverlap.Upper))
                .ToSequence();
            var gCutLpi = gCut.LowerPseudoInverse();
            var comp = Sequence.Composition(gCutLpi, fCut);
            hdevT = Subtraction(comp, identity).ToNonNegative();
        }
        else
        {
            // matching endpoints imply that g jumps over the overlap interval.
            // image of $\hat{g}$ is just a point => cannot use composition method, but can use closed expression
            var constant = Sequence.Constant(gCutEnd, fCutStart, fCutEnd, isStartIncluded, isEndIncluded);
            hdevT = Subtraction(constant, identity).ToNonNegative();
        }

        return hdevT;

        // The first passage above $y$ of non-decreasing $f$: its upper pseudo-inverse with $\sup\emptyset = \texttt{f.DefinedFrom}$, as in [PS22] Definition 5.
        Rational FirstPassageAbove(Rational y)
        {
            var time = f.UpperPseudoInverseAt(y);
            return time.IsMinusInfinite ? f.DefinedFrom : time;
        }

        Rational LeftValue(Rational t) => t == f.DefinedFrom ? f.ValueAt(t) : f.LeftLimitAt(t);
        Rational RightValue(Rational t) => t == f.DefinedUntil ? f.ValueAt(t) : f.RightLimitAt(t);

        bool CoveredRangeMeets(Rational t) =>
            f.IsDefinedAt(t)
            && Interval.Intersection(new Interval(LeftValue(t), RightValue(t), true, true), imageOverlap) is not null;
    }

    /// <summary>
    /// The largest finite value this sequence takes or approaches, ignoring where it is $+\infty$.
    /// </summary>
    /// <exception cref="InvalidOperationException">If the sequence is $+\infty$ everywhere.</exception>
    private Rational FiniteSupValue()
        => Elements
            .Where(element => !element.IsPlusInfinite)
            .Select(element => element switch
            {
                Point point => point.Value,
                Segment segment => Rational.Max(segment.RightLimitAtStartTime, segment.LeftLimitAtEndTime),
                _ => throw new InvalidCastException()
            })
            .Max();

    /// <summary>
    /// The truncation of this sequence at <paramref name="height"/>, $\min(f(t), M)$, over the same support.
    /// </summary>
    private Sequence Truncate(Rational height, ComputationSettings? settings)
        => Minimum(this, Constant(height, DefinedFrom, DefinedUntil, IsLeftClosed, IsRightClosed), settings: settings);

    /// <summary>
    /// Computes the floor function, $\lfloor f(t) \rfloor$.
    /// </summary>
    /// <remarks>
    /// The result is normalized, see <see cref="IsNormalized"/>.
    /// </remarks>
    public Sequence Floor()
    {
        return Elements.Floor()
            .MergeAsEnumerable()
            .ToSequence();
    }

    /// <summary>
    /// Computes the ceiling function, $\lceil f(t) \rceil$.
    /// </summary>
    /// <remarks>
    /// The result is normalized, see <see cref="IsNormalized"/>.
    /// </remarks>
    public Sequence Ceil()
    {
        return Elements.Ceil()
            .MergeAsEnumerable()
            .ToSequence();
    }

    #endregion Basic manipulations

    #region Addition and Subtraction operators

    /// <summary>
    /// Adds two sequences, over their overlapping parts.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <returns>The sequence resulting from the sum.</returns>
    /// <remarks>
    /// The result is normalized, see <see cref="IsNormalized"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">If the supports share no time.</exception>
    /// <exception cref="UndeterminedResultException">If the operands are opposite infinities at a shared time.</exception>
    public static Sequence Addition(Sequence a, Sequence b)
        => Addition(a, b, null);

    /// <summary>Adds two sequences over their overlapping parts.</summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The normalized sequence resulting from the sum.</returns>
    /// <exception cref="ArgumentException">If the supports share no time.</exception>
    /// <exception cref="UndeterminedResultException">If the operands are opposite infinities at a shared time.</exception>
    public static Sequence Addition(Sequence a, Sequence b, ComputationSettings? settings = null)
    {
        var support = Interval.Intersection(a.Support, b.Support);
        if (support is null)
            throw new ArgumentException("The sequences share no time.");

        settings ??= ComputationSettings.Default();
        var chunkBudget = settings.UseParallelAddition && settings.DegreeOfParallelism > 1
            ? GetPointwisePairChunkBudget((long)a.Count + b.Count, settings.AdditionParallelizationThreshold)
            : 1;
        var doParallel = chunkBudget > 1;

        if (doParallel)
        {
            return ComputePointwisePairOperationInParallel(
                support: support.Value,
                boundaries: GetPointwisePairBoundaries(a, b, support.Value, settings.DegreeOfParallelism, chunkBudget),
                leftSource: chunk => a.CutAsEnumerable(chunk),
                rightSource: chunk => b.CutAsEnumerable(chunk),
                operation: (left, right) => left.Addition(right),
                settings: settings
            );
        }
        else
        {
            return a.Elements.Addition(b.Elements)
                .MergeAsEnumerable()
                .ToSequence();
        }
    }

    /// <summary>
    /// Adds two sequences, over their overlapping parts.
    /// </summary>
    /// <param name="b">The second operand.</param>
    /// <returns>The sequence resulting from the sum.</returns>
    /// <remarks>
    /// The result is normalized, see <see cref="IsNormalized"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">If the supports share no time.</exception>
    /// <exception cref="UndeterminedResultException">If the operands are opposite infinities at a shared time.</exception>
    public Sequence Addition(Sequence b)
        => Addition(this, b);

    /// <summary>Adds two sequences over their overlapping parts.</summary>
    /// <param name="b">The second operand.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The normalized sequence resulting from the sum.</returns>
    /// <exception cref="ArgumentException">If the supports share no time.</exception>
    /// <exception cref="UndeterminedResultException">If the operands are opposite infinities at a shared time.</exception>
    public Sequence Addition(Sequence b, ComputationSettings? settings = null)
        => Addition(this, b, settings);

    /// <summary>
    /// Adds two sequences, over their overlapping parts.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <returns>The sequence resulting from the sum.</returns>
    /// <exception cref="ArgumentException">If the supports share no time.</exception>
    /// <exception cref="UndeterminedResultException">If the operands are opposite infinities at a shared time.</exception>
    public static Sequence operator +(Sequence a, Sequence b)
        => Addition(a, b);

    /// <summary>
    /// Subtracts two sequences, over their overlapping parts.
    /// </summary>
    /// <returns>The sequence resulting from the difference.</returns>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <remarks>
    /// The result may contain negative values. 
    /// Use <see cref="ToNonNegative"/> for a non-negative closure. 
    /// The result is normalized, see <see cref="IsNormalized"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">If the supports share no time.</exception>
    /// <exception cref="UndeterminedResultException">If the operands are the same infinity at a shared time.</exception>
    public static Sequence Subtraction(Sequence a, Sequence b)
    {
        if (Interval.Intersection(a.Support, b.Support) is null)
            throw new ArgumentException("The sequences share no time.");
        return a.Elements.Subtraction(b.Elements)
            .MergeAsEnumerable()
            .ToSequence();
    }

    /// <summary>
    /// Subtracts two sequences, over their overlapping parts.
    /// </summary>
    /// <param name="b">The second operand.</param>
    /// <returns>The sequence resulting from the difference.</returns>
    /// <remarks>
    /// The result may contain negative values. 
    /// Use <see cref="ToNonNegative"/> for a non-negative closure. 
    /// The result is normalized, see <see cref="IsNormalized"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">If the supports share no time.</exception>
    /// <exception cref="UndeterminedResultException">If the operands are the same infinity at a shared time.</exception>
    public Sequence Subtraction(Sequence b)
        => Subtraction(this, b);

    /// <summary>
    /// Subtracts two sequences, over their overlapping parts.
    /// </summary>
    /// <returns>The sequence resulting from the difference.</returns>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <param name="nonNegative">If true, the result is non-negative.</param>
    /// <remarks>
    /// The result is normalized, see <see cref="IsNormalized"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">If the supports share no time.</exception>
    /// <exception cref="UndeterminedResultException">If the operands are the same infinity at a shared time.</exception>
    [Obsolete("Subtraction with implicit handling of negative values is going to be removed in a later version.")]
    public static Sequence Subtraction(Sequence a, Sequence b, bool nonNegative)
        => nonNegative ?
            Addition(a, -b).ToNonNegative() :
            Addition(a, -b);

    /// <summary>
    /// Subtracts two sequences, over their overlapping parts.
    /// </summary>
    /// <param name="b">The second operand.</param>
    /// <param name="nonNegative">If true, the result is non-negative.</param>
    /// <returns>The sequence resulting from the difference.</returns>
    /// <remarks>
    /// The result is normalized, see <see cref="IsNormalized"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">If the supports share no time.</exception>
    /// <exception cref="UndeterminedResultException">If the operands are the same infinity at a shared time.</exception>
    [Obsolete("Subtraction with implicit handling of negative values is going to be removed in a later version.")]
    public Sequence Subtraction(Sequence b, bool nonNegative)
        => Subtraction(this, b, nonNegative);

    /// <summary>
    /// Subtracts two sequences, over their overlapping parts.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <remarks>
    /// The result may contain negative values. 
    /// Use <see cref="ToNonNegative"/> for a non-negative closure. 
    /// </remarks>
    /// <exception cref="ArgumentException">If the supports share no time.</exception>
    /// <exception cref="UndeterminedResultException">If the operands are the same infinity at a shared time.</exception>
    public static Sequence operator -(Sequence a, Sequence b)
        => Subtraction(a, b);

    #endregion Addition and Subtraction operators

    #region Minimum operator

    /// <summary>
    /// Computes minimum of two sequences.
    /// </summary>
    /// <param name="a">First operand.</param>
    /// <param name="b">Second operand.</param>
    /// <param name="cutToOverlap">If set, the minimum is performed over the overlapping part; otherwise, from the earliest start through the latest end.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The sequence resulting from the minimum.</returns>
    /// <remarks>
    /// With <paramref name="cutToOverlap"/> false, where only one operand is defined its value is used, and times where neither is defined, such as a gap between disjoint supports, have value $+\infty$.
    /// Each outer endpoint is included exactly when an operand defines a value there.
    /// </remarks>
    /// <exception cref="ArgumentException">If <paramref name="cutToOverlap"/> is set and the supports share no time.</exception>
    public static Sequence Minimum(Sequence a, Sequence b, bool cutToOverlap = true, ComputationSettings? settings = null)
    {
        if (cutToOverlap && Interval.Intersection(a.Support, b.Support) is null)
            throw new ArgumentException("The sequences share no time.");

        settings ??= ComputationSettings.Default();
        var chunkBudget = settings.UseParallelLowerEnvelope && settings.DegreeOfParallelism > 1
            ? GetPointwisePairChunkBudget((long)a.Count + b.Count, settings.SequenceLowerEnvelopeParallelizationThreshold)
            : 1;
        var doParallel = chunkBudget > 1;

        if (doParallel)
        {
            return ComputePairEnvelopeInParallel(a, b, cutToOverlap, EnvelopeKind.Lower, chunkBudget, settings);
        }
        else
        {
            return a.Elements.Minimum(b.Elements, cutToOverlap)
                .MergeAsEnumerable()
                .ToSequence();
        }
    }

    /// <summary>
    /// Computes minimum of two sequences.
    /// </summary>
    /// <param name="b">Second operand.</param>
    /// <param name="cutToOverlap">If set, the minimum is performed over the overlapping part; otherwise, from the earliest start through the latest end.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The sequence resulting from the minimum.</returns>
    /// <remarks>
    /// With <paramref name="cutToOverlap"/> false, where only one operand is defined its value is used, and times where neither is defined, such as a gap between disjoint supports, have value $+\infty$.
    /// Each outer endpoint is included exactly when an operand defines a value there.
    /// </remarks>
    /// <exception cref="ArgumentException">If <paramref name="cutToOverlap"/> is set and the supports share no time.</exception>
    public Sequence Minimum(Sequence b, bool cutToOverlap = true, ComputationSettings? settings = null)
        => Minimum(this, b, cutToOverlap, settings);

    /// <summary>
    /// Computes the lower envelope of the pair of sequences given.
    /// $O(n)$ complexity.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The normalized envelope over the union of the operand supports.</returns>
    /// <remarks>The result is defined exactly where an operand is: times in neither support, such as a gap between disjoint supports, are left out.</remarks>
    public static List<Element> LowerEnvelope(Sequence a, Sequence b, ComputationSettings? settings = null)
    {
        if (Interval.Intersection(a.Support, b.Support) is null)
        {
            var (first, second) = a.DefinedUntil <= b.DefinedFrom ? (a, b) : (b, a);
            return first.Elements.Concat(second.Elements)
                .MergeAsEnumerable()
                .ToList();
        }
        else
        {
            return Minimum(a, b, cutToOverlap: false, settings).Elements
                .ToList();
        }
    }

    #endregion Minimum operator

    #region Maximum operator

    /// <summary>
    /// Computes maximum of two sequences.
    /// </summary>
    /// <param name="a">First operand.</param>
    /// <param name="b">Second operand.</param>
    /// <param name="cutToOverlap">If set, the maximum is performed over the overlapping part; otherwise, from the earliest start through the latest end.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The sequence resulting from the maximum.</returns>
    /// <remarks>
    /// With <paramref name="cutToOverlap"/> false, where only one operand is defined its value is used, and times where neither is defined, such as a gap between disjoint supports, have value $-\infty$.
    /// Each outer endpoint is included exactly when an operand defines a value there.
    /// </remarks>
    /// <exception cref="ArgumentException">If <paramref name="cutToOverlap"/> is set and the supports share no time.</exception>
    public static Sequence Maximum(Sequence a, Sequence b, bool cutToOverlap = true, ComputationSettings? settings = null)
    {
        if (cutToOverlap && Interval.Intersection(a.Support, b.Support) is null)
            throw new ArgumentException("The sequences share no time.");

        settings ??= ComputationSettings.Default();
        var chunkBudget = settings.UseParallelUpperEnvelope && settings.DegreeOfParallelism > 1
            ? GetPointwisePairChunkBudget((long)a.Count + b.Count, settings.SequenceUpperEnvelopeParallelizationThreshold)
            : 1;
        var doParallel = chunkBudget > 1;

        if (doParallel)
        {
            return ComputePairEnvelopeInParallel(a, b, cutToOverlap, EnvelopeKind.Upper, chunkBudget, settings);
        }
        else
        {
            return a.Elements.Maximum(b.Elements, cutToOverlap)
                .MergeAsEnumerable()
                .ToSequence();
        }
    }

    /// <summary>
    /// Computes maximum of two sequences.
    /// </summary>
    /// <param name="b">Second operand.</param>
    /// <param name="cutToOverlap">If set, the maximum is performed over the overlapping part; otherwise, from the earliest start through the latest end.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The sequence resulting from the maximum.</returns>
    /// <remarks>
    /// With <paramref name="cutToOverlap"/> false, where only one operand is defined its value is used, and times where neither is defined, such as a gap between disjoint supports, have value $-\infty$.
    /// Each outer endpoint is included exactly when an operand defines a value there.
    /// </remarks>
    /// <exception cref="ArgumentException">If <paramref name="cutToOverlap"/> is set and the supports share no time.</exception>
    public Sequence Maximum(Sequence b, bool cutToOverlap = true, ComputationSettings? settings = null)
        => Maximum(a: this, b, cutToOverlap, settings);

    /// <summary>
    /// Computes the upper envelope of the pair of sequences given.
    /// $O(n)$ complexity.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The normalized envelope over the union of the operand supports.</returns>
    /// <remarks>The result is defined exactly where an operand is: times in neither support, such as a gap between disjoint supports, are left out.</remarks>
    public static List<Element> UpperEnvelope(Sequence a, Sequence b, ComputationSettings? settings = null)
    {
        if (Interval.Intersection(a.Support, b.Support) is null)
        {
            var (first, second) = a.DefinedUntil <= b.DefinedFrom ? (a, b) : (b, a);
            return first.Elements.Concat(second.Elements)
                .MergeAsEnumerable()
                .ToList();
        }
        else
        {
            return Maximum(a, b, cutToOverlap: false, settings).Elements
                .ToList();
        }
    }

    #endregion Maximum operator

    #region Parallel pointwise pair operations

    /// <summary>
    /// Computes a pair envelope through independent chronological merges over contiguous chunks.
    /// </summary>
    /// <param name="a">First meaningful sequence.</param>
    /// <param name="b">Second meaningful sequence.</param>
    /// <param name="cutToOverlap">Whether to restrict the result to the common support.</param>
    /// <param name="kind">Lower or upper envelope.</param>
    /// <param name="chunkBudget">The maximum number of chunks, at least two.</param>
    /// <param name="settings">Settings controlling concurrency and the number of boundaries sampled from each operand.</param>
    /// <returns>The normalized envelope in chronological order.</returns>
    private static Sequence ComputePairEnvelopeInParallel(
        Sequence a,
        Sequence b,
        bool cutToOverlap,
        EnvelopeKind kind,
        int chunkBudget,
        ComputationSettings settings
    )
    {
        Interval support;
        if (cutToOverlap)
        {
            // The callers reject supports that share no time.
            support = Interval.Intersection(a.Support, b.Support)!.Value;
        }
        else
        {
            var start = Rational.Min(a.DefinedFrom, b.DefinedFrom);
            var end = Rational.Max(a.DefinedUntil, b.DefinedUntil);
            support = new Interval(start, end,
                a.IsDefinedAt(start) || b.IsDefinedAt(start),
                a.IsDefinedAt(end) || b.IsDefinedAt(end));
        }

        var boundaries = GetPointwisePairBoundaries(a, b, support, settings.DegreeOfParallelism, chunkBudget);
        var neutral = kind == EnvelopeKind.Lower ? Rational.PlusInfinity : Rational.MinusInfinity;

        return ComputePointwisePairOperationInParallel(
            support: support,
            boundaries: boundaries,
            leftSource: chunk => cutToOverlap ? a.CutAsEnumerable(chunk) : GetFilledEnvelopeOperand(a, chunk, neutral),
            rightSource: chunk => cutToOverlap ? b.CutAsEnumerable(chunk) : GetFilledEnvelopeOperand(b, chunk, neutral),
            operation: (left, right) => kind == EnvelopeKind.Lower ? left.Minimum(right) : left.Maximum(right),
            settings: settings
        );
    }

    /// <summary>Computes a pointwise pair operation over contiguous chunks and merges their results.</summary>
    /// <param name="support">The nonempty result support.</param>
    /// <param name="boundaries">Sorted distinct boundaries including both support endpoints, or one boundary for a singleton support.</param>
    /// <param name="leftSource">Supplies the first operand over a chunk, safe for concurrent calls.</param>
    /// <param name="rightSource">Supplies the second operand over a chunk, safe for concurrent calls.</param>
    /// <param name="operation">The binary stream operation, safe for concurrent calls.</param>
    /// <param name="settings">Settings controlling the degree of parallelism.</param>
    /// <returns>The normalized result in chronological order.</returns>
    internal static Sequence ComputePointwisePairOperationInParallel(
        Interval support,
        Rational[] boundaries,
        Func<Interval, IEnumerable<Element>> leftSource,
        Func<Interval, IEnumerable<Element>> rightSource,
        Func<IEnumerable<Element>, IEnumerable<Element>, IEnumerable<Element>> operation,
        ComputationSettings settings
    )
    {
        ValidateChunkBoundaries(support, boundaries);
        ArgumentNullException.ThrowIfNull(leftSource);
        ArgumentNullException.ThrowIfNull(rightSource);
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(settings);

        if (boundaries.Length <= 2)
        {
            var leftElements = leftSource(support);
            var rightElements = rightSource(support);

            return operation(leftElements, rightElements)
                .MergeAsEnumerable()
                .ToSequence();
        }
        else
        {
            var results = new Element[boundaries.Length - 1][];
            // Internal boundary points belong only to the chunk on their right.
            void ComputeChunk(int i)
            {
                var chunk = new Interval(boundaries[i], boundaries[i + 1],
                    i == 0 ? support.IsLowerIncluded : true,
                    i == results.Length - 1 ? support.IsUpperIncluded : false);

                var leftElements = leftSource(chunk);
                var rightElements = rightSource(chunk);

                results[i] = operation(leftElements, rightElements)
                    .MergeAsEnumerable()
                    .ToArray();
            }

            try
            {
                Parallel.For(
                    fromInclusive: 0,
                    toExclusive: results.Length,
                    parallelOptions: new ParallelOptions { MaxDegreeOfParallelism = settings.DegreeOfParallelism },
                    body: ComputeChunk
                );
            }
            catch (AggregateException aggregate)
            {
                // Flatten failures from nested parallel loops and rethrow one worker failure, preserving its original stack.
                ExceptionDispatchInfo.Capture(aggregate.Flatten().InnerExceptions[0]).Throw();
                throw;
            }

            // Reconcile artificial boundaries while consuming the completed slots in chronological order.
            return results.SelectMany(elements => elements)
                .MergeAsEnumerable()
                .ToSequence();
        }
    }

    /// <summary>Validates that the boundaries partition the nonempty support into contiguous chunks.</summary>
    /// <param name="support">The interval to partition.</param>
    /// <param name="boundaries">Sorted distinct boundaries spanning the support.</param>
    /// <exception cref="ArgumentException">The support is empty or the boundaries do not partition it.</exception>
    private static void ValidateChunkBoundaries(Interval support, Rational[] boundaries)
    {
        ArgumentNullException.ThrowIfNull(boundaries);
        if (support.IsEmpty)
            throw new ArgumentException("The support must be nonempty.", nameof(support));
        if (boundaries.Length == 0 || boundaries[0] != support.Lower || boundaries[^1] != support.Upper)
            throw new ArgumentException("The boundaries must include both support endpoints.", nameof(boundaries));
        for (int i = 1; i < boundaries.Length; i++)
        {
            if (boundaries[i] <= boundaries[i - 1])
                throw new ArgumentException("The boundaries must be sorted and distinct.", nameof(boundaries));
        }
    }

    /// <summary>Computes a supremum over contiguous chunks of an interval, as the largest of the suprema over the chunks.</summary>
    /// <param name="support">The nonempty interval.</param>
    /// <param name="boundaries">Sorted distinct boundaries including both ends of <paramref name="support"/>, or one boundary for a singleton.</param>
    /// <param name="chunkSupremum">Computes the supremum over one chunk, safe for concurrent calls.</param>
    /// <param name="settings">Settings controlling the degree of parallelism.</param>
    /// <returns>The supremum over <paramref name="support"/>.</returns>
    /// <remarks>
    /// The chunks partition the interval, and the supremum over a finite union is the largest of the suprema over its parts, whatever the function.
    /// If workers fail, one of their exceptions is rethrown, with its own type and stack.
    /// </remarks>
    internal static Rational ComputeSupremumInParallel(
        Interval support,
        Rational[] boundaries,
        Func<Interval, Rational> chunkSupremum,
        ComputationSettings settings
    )
    {
        ValidateChunkBoundaries(support, boundaries);
        ArgumentNullException.ThrowIfNull(chunkSupremum);
        ArgumentNullException.ThrowIfNull(settings);

        if (boundaries.Length <= 2)
            return chunkSupremum(support);

        var results = new Rational[boundaries.Length - 1];
        try
        {
            Parallel.For(
                fromInclusive: 0,
                toExclusive: results.Length,
                parallelOptions: new ParallelOptions { MaxDegreeOfParallelism = settings.DegreeOfParallelism },
                // Internal boundary points belong only to the chunk on their right.
                body: i => results[i] = chunkSupremum(new Interval(boundaries[i], boundaries[i + 1],
                    i == 0 ? support.IsLowerIncluded : true,
                    i == results.Length - 1 ? support.IsUpperIncluded : false))
            );
        }
        catch (AggregateException aggregate)
        {
            // Rethrow one worker failure, unwrapped from any aggregate, preserving its original stack.
            ExceptionDispatchInfo.Capture(aggregate.Flatten().InnerExceptions[0]).Throw();
            throw;
        }

        return results.Max();
    }

    /// <summary>Divides an interval into chunks of equal length, one per partition up to the budget.</summary>
    /// <param name="interval">A finite interval of positive length.</param>
    /// <param name="partitions">The number of chunks wanted, such as the degree of parallelism.</param>
    /// <param name="chunkBudget">The maximum number of chunks.</param>
    /// <returns>The boundaries of the chunks, from the lower end to the upper end.</returns>
    internal static Rational[] GetEvenBoundaries(Interval interval, int partitions, int chunkBudget)
    {
        if (!interval.Lower.IsFinite || !interval.Upper.IsFinite || interval.Lower >= interval.Upper)
            throw new ArgumentException("The interval must be finite and have positive length.", nameof(interval));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(partitions);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkBudget);

        int chunks = Math.Min(partitions, chunkBudget);
        var length = interval.Upper - interval.Lower;
        return Enumerable.Range(0, chunks + 1)
            .Select(i => i == chunks ? interval.Upper : interval.Lower + length * i / chunks)
            .ToArray();
    }

    /// <summary>
    /// Chooses the number of chunks of a parallel pointwise pair operation, about one per 64 input elements.
    /// </summary>
    /// <param name="count">The number of input elements of both operands.</param>
    /// <param name="threshold">The minimum count for parallel execution.</param>
    /// <returns>One below the threshold; otherwise at least two, so that a low threshold still permits parallel execution.</returns>
    internal static int GetPointwisePairChunkBudget(long count, int threshold)
        => count < threshold ? 1 : (int)Math.Max(2, Math.Min(int.MaxValue, count / 64));

    /// <summary>
    /// Chooses chunk boundaries at the start times of evenly spaced elements of both operands, then keeps at most the budgeted number of chunks.
    /// Element counts estimate the work; the chunks need not hold equal numbers of elements.
    /// </summary>
    /// <param name="a">First meaningful sequence.</param>
    /// <param name="b">Second meaningful sequence.</param>
    /// <param name="support">The nonempty result support.</param>
    /// <param name="partitions">The number of chunks to sample each operand for, before the budget.</param>
    /// <param name="chunkBudget">The maximum number of chunks.</param>
    /// <returns>Sorted distinct boundaries, including the support endpoints.</returns>
    private static Rational[] GetPointwisePairBoundaries(
        Sequence a,
        Sequence b,
        Interval support,
        int partitions,
        int chunkBudget
    )
    {
        if (support.Lower == support.Upper)
            return [support.Lower];

        // No operand needs more samples than the chunks that can be kept.
        int samples = Math.Min(partitions, chunkBudget);
        var boundaries = new List<Rational> { support.Lower, support.Upper };
        AddBoundaries(a);
        AddBoundaries(b);
        return SelectPointwisePairBoundaries(boundaries, chunkBudget);

        // Adds, as interior boundaries, the start times of evenly spaced elements among those of the operand that overlap the support.
        void AddBoundaries(Sequence sequence)
        {
            var overlap = Interval.Intersection(sequence.Support, support);
            if (overlap is null)
                return;

            int start = overlap.Value.Lower == sequence.DefinedFrom ? 0 :
                sequence.FindFirstIndex(element => element.EndTime >= overlap.Value.Lower);
            int end = overlap.Value.Upper == sequence.DefinedUntil ? sequence.Count - 1 :
                sequence.FindLastIndex(element => element.StartTime <= overlap.Value.Upper, start);
            int count = end - start + 1;
            for (int i = 1; i < samples; i++)
            {
                int index = start + (int)((long)i * count / samples);
                var time = sequence.Elements[index].StartTime;
                if (time > support.Lower && time < support.Upper)
                    boundaries.Add(time);
            }
        }
    }

    /// <summary>
    /// Sorts the candidate boundaries, removes duplicates, and keeps evenly spaced ones if they make more chunks than the budget.
    /// </summary>
    /// <param name="boundaries">The candidate boundaries, including the support endpoints.</param>
    /// <param name="chunkBudget">The maximum number of chunks.</param>
    /// <returns>Sorted distinct boundaries, including the first and the last.</returns>
    internal static Rational[] SelectPointwisePairBoundaries(List<Rational> boundaries, int chunkBudget)
    {
        var sorted = boundaries.ToArray();
        IntervalEndpointSorter.Sort(sorted);
        var distinct = sorted.Distinct()
            .ToArray();
        int chunks = distinct.Length - 1;
        if (chunks <= chunkBudget)
            return distinct;

        var selected = new Rational[chunkBudget + 1];
        for (int i = 0; i <= chunkBudget; i++)
            selected[i] = distinct[(int)(((long)i * chunks + chunkBudget / 2) / chunkBudget)];
        return selected;
    }

    /// <summary>Restricts an operand to a chunk and fills missing support with the envelope's neutral value.</summary>
    /// <param name="sequence">The meaningful operand sequence.</param>
    /// <param name="chunk">A nonempty chunk of the result support.</param>
    /// <param name="neutral">Positive infinity for minimum, or negative infinity for maximum.</param>
    /// <returns>A meaningful sequence over the whole chunk, consumed as an enumerable.</returns>
    private static IEnumerable<Element> GetFilledEnvelopeOperand(Sequence sequence, Interval chunk, Rational neutral)
    {
        var overlap = Interval.Intersection(sequence.Support, chunk);
        if (overlap is null)
        {
            return Constant(neutral, chunk.Lower, chunk.Upper, chunk.IsLowerIncluded, chunk.IsUpperIncluded).Elements;
        }
        else if (overlap.Value.SetEquals(chunk))
        {
            return sequence.CutAsEnumerable(chunk);
        }
        else
        {
            return sequence.CutAsEnumerable(overlap.Value)
                .Fill(chunk, neutral);
        }
    }

    #endregion Parallel pointwise pair operations

    #region Convolution operator

    /// <summary>
    /// Computes the convolution of two sequences, $a \otimes b$.
    /// </summary>
    /// <param name="f">The first operand.</param>
    /// <param name="g">The second operand.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <param name="cutEnd">If defined, computation of convolutions beyond the given limit will be omitted.</param>
    /// <param name="cutCeiling">
    /// If defined, computation of convolutions beyond the given limit will be omitted.
    /// Supported only for non-decreasing sequences. 
    /// If the sequence contains decreasing segments, the ceiling filter will throw an <see cref="ArgumentException"/>.
    /// </param>
    /// <param name="isEndIncluded">Whether the end point is included.</param>
    /// <param name="isCeilingIncluded">Whether the ceiling value is included.</param>
    /// <param name="useIsomorphism">Whether to use the convolution isomorphism.</param>
    /// <returns>The result of the convolution.</returns>
    /// <remarks>Described in [BT08], Section 4.4 point 3</remarks>
    public static Sequence Convolution(
        Sequence f,
        Sequence g,
        ComputationSettings? settings = null,
        Rational? cutEnd = null,
        Rational? cutCeiling = null,
        bool isEndIncluded = false,
        bool isCeilingIncluded = true,
        bool useIsomorphism = false)
    {
        #if DO_LOG && DO_COSTLY_LOGS
        logger.Trace($"Convolution between sequence a [{a.GetHashString()}] of length {a.Count}:\n {a} \n and sequence b [{b.GetHashString()}] of length {b.Count}:\n {b}");
        #endif

        settings ??= ComputationSettings.Default();
        cutEnd ??= Rational.PlusInfinity;
        cutCeiling ??= Rational.PlusInfinity;
        var sumSupport = Interval.PairwiseSum(f.Support, g.Support)!.Value;
        var resultSupport = Interval.Intersection(sumSupport, Interval.UnboundedBelow(cutEnd.Value, isEndIncluded))
            ?? throw new ArgumentException("The convolution cut excludes the entire result support.", nameof(cutEnd));

        if (
            settings.UseBySequenceConvolutionIsospeedOptimization && 
            f.IsLeftContinuous && g.IsLeftContinuous &&
            f.IsNonDecreasing && g.IsNonDecreasing
        )
        {
            #if CONJECTURE_GENERALIZE_BYSEQUENCE_CONVOLUTION_ISOSPEED
            // the conjecture consists in generalizing use of by-sequence isospeed
            // by checking that the result length is equal to the shortest operand length
            var ta_f = f.DefinedFrom;
            var ta_g = g.DefinedFrom;
            var tb_f = f.DefinedUntil;
            var tb_g = g.DefinedUntil;

            var lf = tb_f - ta_f;
            var lg = tb_g - ta_g;
            var shortestLength = Rational.Min(lf, lg);
            var limitCutEnd = ta_f + ta_g + shortestLength;

            bool cutEndCheck;
            if (useIsomorphism)
                cutEndCheck = true;
            else
                cutEndCheck = cutEnd < limitCutEnd;
            
            if (cutEndCheck)
            #else
            if (useIsomorphism)
            #endif
            {
                // the following heuristic roughly computes how many elementary convolutions would be involved
                // using direct or inverse method to choose which one to perform
                // discussed in [ZNS23a], refined in [ZNS26] Section 5, Equation (38) and Algorithm 7

                var aConstantSegments = f.Elements.Count(e => e is Segment {IsConstant: true});
                var aNonConstantSegments = f.Elements.Count(e => e is Segment {IsConstant: false});
                var aPoints = f.Elements.Count(e => e is Point);
                var aPointsNotKept = f.EndsWithPlateau ? aConstantSegments - 1 : aConstantSegments;
                var aPointsKept = aPoints - aPointsNotKept;
                var aKept = (long)aNonConstantSegments + aPointsKept;
                var aNotKept = (long)aConstantSegments + aPointsNotKept;

                var bConstantSegments = g.Elements.Count(e => e is Segment {IsConstant: true});
                var bNonConstantSegments = g.Elements.Count(e => e is Segment {IsConstant: false});
                var bPoints = g.Elements.Count(e => e is Point);
                var bPointsNotKept = g.EndsWithPlateau ? bConstantSegments - 1 : bConstantSegments;
                var bPointsKept = bPoints - bPointsNotKept;
                var bKept = (long)bNonConstantSegments + bPointsKept;
                var bNotKept = (long)bConstantSegments + bPointsNotKept;

                var aDiscontinuities = f.EnumerateBreakpoints()
                    .Count(bp => bp.right != null && bp.center.Value != bp.right.RightLimitAtStartTime);
                var bDiscontinuities = g.EnumerateBreakpoints()
                    .Count(bp => bp.right != null && bp.center.Value != bp.right.RightLimitAtStartTime);
                var aReplaced = 2L * aDiscontinuities;
                var bReplaced = 2L * bDiscontinuities;

                var directCount = aNotKept * bNotKept + aNotKept * bKept + aKept * bNotKept;
                // Stop accumulating once the inverse estimate cannot win, keeping the sum within long's range.
                var inverseCount = aReplaced * bReplaced;
                if (inverseCount < directCount)
                    inverseCount += aReplaced * bKept;
                if (inverseCount < directCount)
                    inverseCount += aKept * bReplaced;

                if (directCount > inverseCount)
                {
                    var ta_f_prime = f.FirstPlateauEnd;
                    var ta_g_prime = g.FirstPlateauEnd;
                    var startValue = (f.IsLeftClosed ? f.ValueAt(f.DefinedFrom) : f.RightLimitAt(f.DefinedFrom)) +
                        (g.IsLeftClosed ? g.ValueAt(g.DefinedFrom) : g.RightLimitAt(g.DefinedFrom));
                    if (resultSupport.Upper <= ta_f_prime + ta_g_prime)
                        return Finish(Sequence.Constant(startValue, sumSupport.Lower, ta_f_prime + ta_g_prime,
                            isEndIncluded: (ta_f_prime + ta_g_prime).IsFinite));

                    var a_upi = f.UpperPseudoInverse(false);
                    var b_upi = g.UpperPseudoInverse(false);
                    var maxp = Sequence.MaxPlusConvolution(
                        a_upi, b_upi,
                        cutEnd: cutCeiling, cutCeiling: cutEnd,
                        isEndIncluded: true, isCeilingIncluded: true,
                        settings: settings with {UseBySequenceConvolutionIsospeedOptimization = false});
                    var inverse_raw = maxp.LowerPseudoInverse(false);

                    Sequence inverse;
                    if (ta_f_prime == f.DefinedFrom && ta_g_prime == g.DefinedFrom)
                    {
                        inverse = inverse_raw;
                    }
                    else
                    {
                        var ext = Sequence.Constant(
                            startValue,
                            f.DefinedFrom + g.DefinedFrom,
                            ta_f_prime + ta_g_prime,
                            isEndIncluded: true
                        );
                        inverse = Sequence.Minimum(ext, inverse_raw, false, settings: settings);
                    }

                    // The min-plus convolution is left-continuous at an interior time cut.
                    if (resultSupport.IsUpperIncluded && inverse.DefinedUntil == resultSupport.Upper && inverse.IsRightOpen)
                        inverse = inverse.Elements
                            .Append(new Point(inverse.DefinedUntil, inverse.LeftLimitAt(inverse.DefinedUntil)))
                            .ToSequence();
                    return Finish(inverse);
                }
            }
        }

        if (f.IsPlusInfinite || g.IsPlusInfinite)
        {
            return Sequence.Constant(Rational.PlusInfinity, resultSupport.Lower, resultSupport.Upper,
                resultSupport.IsLowerIncluded, resultSupport.IsUpperIncluded);
        }

        var areSequenceEqual = Equivalent(f, g);
        #if DO_LOG
        var countStopwatch = Stopwatch.StartNew();
        #endif
        var pairsCount = GetElementPairs(true).LongCount();
        #if DO_LOG
        countStopwatch.Stop();
        if(cutCeiling != Rational.PlusInfinity)
            logger.Trace($"Convolution: counted {pairsCount} pairs (ignoring cutCeiling!) in {countStopwatch.Elapsed}");
        else
            logger.Trace($"Convolution: counted {pairsCount} pairs in {countStopwatch.Elapsed}");
        #endif


        #if DO_LOG
        if(cutCeiling != Rational.PlusInfinity)
            logger.Trace($"cutCeiling set to {cutCeiling}");
        #endif

        IEnumerable<Element> result;
        if (settings.UseConvolutionPartitioning && pairsCount > settings.ConvolutionPartitioningThreshold)
            result = PartitionedConvolution();
        else
        if (settings.UseParallelConvolution && settings.DegreeOfParallelism > 1 &&
            pairsCount >= settings.ConvolutionParallelizationThreshold)
            result = ParallelConvolution();
        else
            result = SerialConvolution();

        return Finish(result.ToSequence());

        Sequence Finish(Sequence sequence)
        {
            var support = cutCeiling == Rational.PlusInfinity ? resultSupport :
                Interval.Intersection(sequence.Support, resultSupport)
                ?? throw new ArgumentException("The convolution has no values within the requested support.");
            var cut = sequence.Cut(support, settings);
            return cutCeiling == Rational.PlusInfinity ? cut : cut.Elements
                .CutWithCeiling(cutCeiling, isCeilingIncluded)
                .ToSequence();
        }

        // Returns the pairs to be involved in the convolution.
        // If fastIteration is true, some checks are skipped - this is mainly for counting purposes.
        IEnumerable<(Element ea, Element eb)> GetElementPairs(bool fastIteration = false)
        {
            // an element valued $+\infty$ never wins the minimum, so it is skipped;
            // one valued $-\infty$ always does, so it is kept
            var elementPairs = f.Elements
                .Where(ea => !ea.IsPlusInfinite)
                .SelectMany(ea => g.Elements
                    .Where(eb => !eb.IsPlusInfinite)
                    .Where(eb => PairBeforeEnd(ea, eb))
                    .Where(eb => fastIteration || PairBelowCeiling(ea, eb))
                    .Select(eb => (a: ea, b: eb))
                );

            // if self-convolution, filter out symmetric pairs
            if (areSequenceEqual)
                elementPairs = elementPairs.Where(pair => pair.a.StartTime <= pair.b.StartTime);

            return elementPairs;

            bool PairBeforeEnd(Element ea, Element eb)
            {
                if (cutEnd == Rational.PlusInfinity)
                    return true;

                if (isEndIncluded)
                {
                    if (ea is Point pa && eb is Point pb)
                        return pa.Time + pb.Time <= cutEnd;
                    else
                        return ea.StartTime + eb.StartTime < cutEnd;
                }
                else
                    return ea.StartTime + eb.StartTime < cutEnd;
            }

            bool PairBelowCeiling(Element ea, Element eb)
            {
                if (cutCeiling == Rational.PlusInfinity) 
                    return true;

                // note: decreasing segments are not supported with cutCeiling
                var ea_s = GetStart(ea);
                var eb_s = GetStart(eb);
                if(isCeilingIncluded)
                {
                    if ((ea is not Segment || ea is Segment { IsConstant: true }) && 
                        (eb is not Segment || eb is Segment { IsConstant: true }))
                        return ea_s + eb_s <= cutCeiling;
                    else
                        return ea_s + eb_s < cutCeiling;
                }
                else
                    return ea_s + eb_s < cutCeiling;

                Rational GetStart(Element e)
                {
                    switch (e)
                    {
                        case Point p:
                            return p.Value;
                        case Segment s:
                            return s.RightLimitAtStartTime;
                        default:
                            throw new InvalidCastException();
                    }
                }
            }
        }

        IEnumerable<Element> SerialConvolution()
        {
            #if DO_LOG
            logger.Trace($"Running serial convolution, {pairsCount} pairs.");
            #endif

            var convolutionElements = GetElementPairs() 
                .SelectMany(pair => Element.Convolution(pair.ea, pair.eb, cutEnd, cutCeiling))
                .ToList();

            var lowerEnvelope = convolutionElements.LowerEnvelope(settings);
            if (f.IsFinite && g.IsFinite)
                return lowerEnvelope;
            else
                // gaps may be expected
                return lowerEnvelope.Fill(resultSupport);
        }

        IEnumerable<Element> ParallelConvolution()
        {
            #if DO_LOG
            logger.Trace($"Running parallel convolution, {pairsCount} pairs.");
            #endif

            var convolutionElements = GetElementPairs()
                .AsParallel()
                .WithDegreeOfParallelism(settings.DegreeOfParallelism)
                .SelectMany(pair => Element.Convolution(pair.ea, pair.eb, cutEnd, cutCeiling))
                .WithoutAggregateException()
                .ToList();

            var lowerEnvelope = convolutionElements.LowerEnvelope(settings);
            if (f.IsFinite && g.IsFinite)
                return lowerEnvelope;
            else
                // gaps may be expected
                return lowerEnvelope.Fill(resultSupport);
        }

        // The elementPairs are partitioned in smaller sets (without any ordering)
        // From each set, the convolutions are computed and then their lower envelope
        // The resulting sequences will have gaps
        // Those partial convolutions are then merged via Sequence.LowerEnvelope
        IEnumerable<Element> PartitionedConvolution()
        {
            #if DO_LOG
            logger.Trace($"Running partitioned convolution, {pairsCount} pairs.");
            #endif

            var partialConvolutions = PartitionConvolutionElements()
                .Select(elements => 
                    elements.LowerEnvelope(settings)
                    .Fill(resultSupport)
                    .ToSequence()
                );

            IEnumerable<Element> lowerEnvelope;
            if (!settings.UseParallelListLowerEnvelope && !settings.UseParallelLowerEnvelope)
                lowerEnvelope = MergePartialEnvelopes(partialConvolutions, EnvelopeKind.Lower);
            else
                lowerEnvelope = partialConvolutions.ToList()
                    .LowerEnvelope(settings);

            if (f.IsFinite && g.IsFinite)
            {
                return lowerEnvelope
                    .Where(e => e.IsFinite);
            }
            else
            {
                // gaps may be expected
                return lowerEnvelope.Fill(resultSupport);
            }

            IEnumerable<IReadOnlyList<Element>> PartitionConvolutionElements()
            {
                #if DO_LOG
                int partitionsCount = (int)
                    Math.Ceiling((double)pairsCount / settings.ConvolutionPartitioningThreshold);
                logger.Trace($"Partitioning {pairsCount} pairs in {partitionsCount} chunks of {settings.ConvolutionPartitioningThreshold}.");
                #endif

                var partitions = GetElementPairs()
                    .Chunk(settings.ConvolutionPartitioningThreshold);

                foreach (var partition in partitions)
                {
                    IReadOnlyList<Element> convolutionElements;
                    if (settings.UseParallelConvolution && settings.DegreeOfParallelism > 1)
                    {
                        convolutionElements = partition
                            .AsParallel()
                            .WithDegreeOfParallelism(settings.DegreeOfParallelism)
                            .SelectMany(pair => Element.Convolution(pair.ea, pair.eb, cutEnd, cutCeiling))
                            .WithoutAggregateException()
                            .ToList();
                    }
                    else
                    {
                        convolutionElements = partition
                            .SelectMany(pair => Element.Convolution(pair.ea, pair.eb, cutEnd, cutCeiling))
                            .ToList();
                    }

                    yield return convolutionElements;
                }
            }
        }
    }

    /// <summary>
    /// Computes the convolution of two sequences, $f \otimes g$.
    /// </summary>
    /// <param name="sequence">The sequence to process.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <param name="cutEnd">If defined, computation of convolutions beyond the given limit will be omitted.</param>
    /// <returns>The result of the convolution.</returns>
    /// <remarks>Described in [BT08], Section 4.4 point 3</remarks>
    public Sequence Convolution(Sequence sequence, ComputationSettings? settings = null, Rational? cutEnd = null)
        => Convolution(this, sequence, settings, cutEnd);

    /// <summary>
    /// Merges completed partial envelopes serially while retaining only the accumulated envelope and the next partial result.
    /// </summary>
    /// <param name="partials">A nonempty stream of uninterrupted partial envelopes.</param>
    /// <param name="extremum">The lower or upper envelope to compute.</param>
    /// <returns>The merged envelope over the filled union of the supports.</returns>
    private static IEnumerable<Element> MergePartialEnvelopes(IEnumerable<Sequence> partials, EnvelopeKind extremum)
    {
        using var enumerator = partials.GetEnumerator();
        if (!enumerator.MoveNext()) throw new ArgumentException("The partial-envelope stream is empty.", nameof(partials));
        var current = enumerator.Current;
        while (enumerator.MoveNext())
        {
            var next = enumerator.Current;
            current = (extremum == EnvelopeKind.Upper ? current.Elements.Maximum(next.Elements, cutToOverlap: false) : current.Elements.Minimum(next.Elements, cutToOverlap: false))
                .MergeAsEnumerable()
                .ToSequence();
        }
        return current.Elements;
    }

    #endregion Convolution operator

    #region EstimateConvolution

    /// <summary>
    /// Computes the number of elementary convolutions involved in computing the convolution of the two sequences,
    /// avoiding allocations as much as possible.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <param name="countElements">
    /// If true, instead of counting only how many convolutions are done, it counts how many convolution elements are produced.
    /// </param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <param name="cutEnd">If defined, computation of convolutions beyond the given limit will be omitted.</param>
    /// <param name="cutCeiling">
    /// If defined, computation of convolutions beyond the given limit will be omitted.
    /// Supported only for non-decreasing sequences.
    /// If the sequence contains decreasing segments, the ceiling filter will throw an <see cref="ArgumentException"/>.
    /// </param>
    /// <returns>
    /// The number of elementary convolutions involved in computing the result of the convolution,
    /// or the number of elements resulting from these convolutions if <paramref name="countElements"/> is `true`.
    /// </returns>
    public static long EstimateConvolution(
        Sequence a, 
        Sequence b, 
        ComputationSettings? settings = null, 
        Rational? cutEnd = null, 
        Rational? cutCeiling = null, 
        bool countElements = false
    )
    {
        #if DO_LOG && DO_COSTLY_LOGS
        logger.Trace($"Convolution between sequence a [{a.GetHashString()}] of length {a.Count}:\n {a} \n and sequence b [{b.GetHashString()}] of length {b.Count}:\n {b}");
        #endif
        settings ??= ComputationSettings.Default();
        cutEnd ??= Rational.PlusInfinity;
        cutCeiling ??= Rational.PlusInfinity;

        if (a.IsInfinite || b.IsInfinite)
        {
            // var start = a.DefinedFrom + b.DefinedFrom;
            // var end = Rational.Min(a.DefinedUntil + b.DefinedUntil, cutEnd.Value);
            return 0;
        }

        var areSequenceEqual = Equivalent(a, b);
        if (!countElements)
        {
            #if DO_LOG
            var countStopwatch = Stopwatch.StartNew();
            #endif
            var pairsCount = GetElementPairs().LongCount();
            #if DO_LOG
            countStopwatch.Stop();
            logger.Debug($"Convolution: counted {pairsCount} pairs in {countStopwatch.Elapsed}");
            #endif
            return pairsCount;
        }
        else
        {
            #if DO_LOG
            var deepCountStopwatch = Stopwatch.StartNew();
            #endif
            var deepCount = GetElementPairs()
                .SelectMany(p => p.ea.Convolution(p.eb))
                .LongCount();
            #if DO_LOG
            deepCountStopwatch.Stop();
            logger.Debug($"Convolution: counted {deepCount} total elements in {deepCountStopwatch.Elapsed}");
            #endif
            return deepCount;
        }

        IEnumerable<(Element ea, Element eb)> GetElementPairs()
        {
            var elementPairs = a.Elements
                .Where(ea => !ea.IsPlusInfinite)
                .SelectMany(ea => b.Elements
                    .Where(eb => !eb.IsPlusInfinite)
                    .Where(eb => ea.StartTime + eb.StartTime < cutEnd)
                    .Where(eb => PairBelowCeiling(ea, eb))
                    .Select(eb => (a: ea, b: eb))
                );

            // if self-convolution, filter out symmetric pairs
            if (areSequenceEqual)
                elementPairs = elementPairs.Where(pair => pair.a.StartTime <= pair.b.StartTime);

            return elementPairs;

            bool PairBelowCeiling(Element ea, Element eb)
            {
                if (cutCeiling == Rational.PlusInfinity) 
                    return true;

                var (ea_s, ea_e) = GetEndpoints(ea);
                var (eb_s, eb_e) = GetEndpoints(eb);
                if (ea_s + eb_s <= cutCeiling || ea_e + eb_e <= cutCeiling)
                    return true;
                else
                    return false;

                (Rational startValue, Rational endValue) GetEndpoints(Element e)
                {
                    switch (e)
                    {
                        case Point p:
                            return (p.Value, p.Value);
                        case Segment s:
                            return (s.RightLimitAtStartTime, s.LeftLimitAtEndTime);
                        default:
                            throw new InvalidCastException();
                    }
                }
            }
        }
    }

    #endregion

    #region Deconvolution operator

    /// <summary>
    /// Computes the deconvolution of two sequences, $a \oslash b$.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <param name="cutStart">If not null, the result is cut or filled with $-\infty$ from this time, endpoint included.</param>
    /// <param name="cutEnd">If not null, the result is cut or filled with $-\infty$ up to this time, endpoint excluded.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result of the deconvolution.</returns>
    /// <remarks>
    /// Described in [BT08], Section 4.5.
    /// Element deconvolutions outside the requested interval are skipped.
    /// Within that interval, subtracting two infinities of the same sign is undefined and throws <see cref="UndeterminedResultException"/>.
    /// Portions of the requested interval outside the support of every element deconvolution are filled with $-\infty$.
    /// Without explicit bounds, the result covers the full support of the element deconvolutions, preserving endpoint inclusion.
    /// </remarks>
    /// <exception cref="UndeterminedResultException">If an element deconvolution within the requested interval requires subtracting two infinities of the same sign.</exception>
    /// <exception cref="ArgumentException">If the requested output interval is reversed or empty.</exception>
    public static Sequence Deconvolution(
        Sequence a, Sequence b, 
        Rational? cutStart = null, Rational? cutEnd = null, 
        ComputationSettings? settings = null
    )
    {
        #if DO_LOG && DO_COSTLY_LOGS
        logger.Trace($"Convolution between sequence a:\n {a} \n and sequence b:\n {b}");
        #endif

        settings ??= ComputationSettings.Default();

        var start = cutStart ?? a.DefinedFrom - b.DefinedUntil;
        var end = cutEnd ?? a.DefinedUntil - b.DefinedFrom;
        var isStartIncluded = start.IsFinite && (cutStart != null || a.IsLeftClosed && b.IsRightClosed);
        var isEndIncluded = end.IsFinite && cutEnd == null && a.IsRightClosed && b.IsLeftClosed;
        if (start > end || start == end && !(isStartIncluded && isEndIncluded))
            throw new ArgumentException("The requested deconvolution interval is reversed or empty.");

        IEnumerable<(Element a, Element b)> elementPairs = GetElementPairs();
        var useParallel = settings.UseParallelDeconvolution && settings.DegreeOfParallelism > 1;
        if (useParallel)
        {
            var pairs = elementPairs.ToList();
            elementPairs = pairs;
            useParallel = pairs.Count >= settings.DeconvolutionParallelizationThreshold;
        }

        List<Element> result;
        if (useParallel)
            result = ParallelDeconvolution();
        else
            result = SerialDeconvolution();

        // a time no pair covers has no term in the supremum, hence $-\infty$:
        // the pairs left out are the ones that would have provided it
        // Neutral candidates may be omitted from the supremum, but their domains must remain.
        return result
            .Fill(start, end, isStartIncluded, isEndIncluded, Rational.MinusInfinity)
            .Cut(start, end, isStartIncluded, isEndIncluded)
            .ToSequence();

        IEnumerable<(Element a, Element b)> GetElementPairs()
        {
            foreach (var ea in a.Elements)
            foreach (var eb in b.Elements)
            {
                var pairStart = ea.StartTime - eb.EndTime;
                var pairEnd = ea.EndTime - eb.StartTime;
                var isPointPair = ea is Point && eb is Point;
                // A segment's endpoints are open; only two points attain either difference endpoint.
                if (pairEnd < start || pairEnd == start && !(isPointPair && isStartIncluded) ||
                    pairStart > end || pairStart == end && !(isPointPair && isEndIncluded))
                    continue;

                if (ea.IsPlusInfinite && eb.IsPlusInfinite || ea.IsMinusInfinite && eb.IsMinusInfinite)
                    throw new UndeterminedResultException("Deconvolution is undefined because it requires subtracting two infinities of the same sign.");

                // in $f \oslash g$ the two operands play opposite roles, since $g$ contributes its opposite:
                // $+\infty$ in $f$ and $-\infty$ in $g$ both win the maximum, and are kept
                if (!ea.IsMinusInfinite && !eb.IsPlusInfinite)
                    yield return (ea, eb);
            }
        }

        List<Element> SerialDeconvolution()
        {
            var deconvolutionElements = elementPairs
                .SelectMany( pair => Element.Deconvolution(pair.a, pair.b))
                .ToList();

            return deconvolutionElements.Count == 0
                ? []
                : deconvolutionElements.UpperEnvelope(settings);
        }

        List<Element> ParallelDeconvolution()
        {
            var deconvolutionElements = elementPairs
                .AsParallel()
                .WithDegreeOfParallelism(settings.DegreeOfParallelism)
                .SelectMany( pair => Element.Deconvolution(pair.a, pair.b))
                .WithoutAggregateException()
                .ToList();

            return deconvolutionElements.Count == 0
                ? []
                : deconvolutionElements.UpperEnvelope(settings);
        }
    }

    /// <summary>
    /// Computes the deconvolution of two sequences, $f \oslash g$.
    /// </summary>
    /// <param name="sequence">The sequence to process.</param>
    /// <param name="cutStart">If not null, the result is cut or filled with $-\infty$ from this time, endpoint included.</param>
    /// <param name="cutEnd">If not null, the result is cut or filled with $-\infty$ up to this time, endpoint excluded.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result of the deconvolution.</returns>
    /// <remarks>
    /// Described in [BT08], Section 4.5.
    /// Element deconvolutions outside the requested interval are skipped.
    /// Within that interval, subtracting two infinities of the same sign is undefined and throws <see cref="UndeterminedResultException"/>.
    /// Portions of the requested interval outside the support of every element deconvolution are filled with $-\infty$.
    /// Without explicit bounds, the result covers the full support of the element deconvolutions, preserving endpoint inclusion.
    /// </remarks>
    /// <exception cref="UndeterminedResultException">If an element deconvolution within the requested interval requires subtracting two infinities of the same sign.</exception>
    /// <exception cref="ArgumentException">If the requested output interval is reversed or empty.</exception>
    public Sequence Deconvolution(Sequence sequence, Rational? cutStart = null, Rational? cutEnd = null, ComputationSettings? settings = null)
        => Deconvolution(a: this, b: sequence, cutStart, cutEnd, settings);

    #endregion Deconvolution operator

    #region Max-plus operators

    /// <summary>
    /// Computes the max-plus convolution of two sequences.
    /// </summary>
    /// <param name="f">The first operand.</param>
    /// <param name="g">The second operand.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <param name="cutEnd">If defined, computation of convolutions beyond the given limit will be omitted.</param>
    /// <param name="cutCeiling">
    /// If defined, computation of convolutions beyond the given limit will be omitted.
    /// Supported only for non-decreasing sequences.
    /// If the sequence contains decreasing segments, <see cref="SequenceExtensions.CutWithCeiling"/> will throw an <see cref="ArgumentException"/>.
    /// </param>
    /// <param name="isEndIncluded">Whether the end point is included.</param>
    /// <param name="isCeilingIncluded">Whether the ceiling value is included.</param>
    /// <param name="useIsomorphism">Whether to use the convolution isomorphism.</param>
    /// <returns>The result of the convolution.</returns>
    /// <remarks>Adapted from the min-plus convolution algorithm described in [BT08], Section 4.4 point 3</remarks>
    public static Sequence MaxPlusConvolution(
        Sequence f, 
        Sequence g, 
        ComputationSettings? settings = null, 
        Rational? cutEnd = null, 
        Rational? cutCeiling = null,
        bool isEndIncluded = false,
        bool isCeilingIncluded = false,
        bool useIsomorphism = false)
    {
        #if MAX_CONV_AS_NEGATIVE_MIN_CONV
        return -Convolution(-a, -b, settings, cutEnd, -cutCeiling);
        #else

        #if DO_LOG && DO_COSTLY_LOGS
        logger.Trace($"Max-plus Convolution between sequence a [{a.GetHashString()}] of length {a.Count}:\n {a} \n and sequence b [{b.GetHashString()}] of length {b.Count}:\n {b}");
        #endif

        settings ??= ComputationSettings.Default();
        cutEnd ??= Rational.PlusInfinity;
        cutCeiling ??= Rational.PlusInfinity;
        var sumSupport = Interval.PairwiseSum(f.Support, g.Support)!.Value;
        var resultSupport = Interval.Intersection(sumSupport, Interval.UnboundedBelow(cutEnd.Value, isEndIncluded))
            ?? throw new ArgumentException("The convolution cut excludes the entire result support.", nameof(cutEnd));

        if (
            settings.UseBySequenceConvolutionIsospeedOptimization && 
            // An excluded start can make the convolution fail right-continuity at an interior jump.
            f.IsLeftClosed && g.IsLeftClosed &&
            f.IsRightContinuous && g.IsRightContinuous &&
            f.IsNonDecreasing && g.IsNonDecreasing &&
            // the isomorphism is computed on the lower pseudo-inverses of the heights both operands take, which -inf values do not
            f.IsFinite && g.IsFinite
        )
        {
            #if CONJECTURE_GENERALIZE_BYSEQUENCE_CONVOLUTION_ISOSPEED
            // the conjecture consists in generalizing use of by-sequence isospeed
            // by checking that the result length is equal to the shortest operand length
            var ta_f = f.DefinedFrom;
            var ta_g = g.DefinedFrom;
            var tb_f = f.DefinedUntil;
            var tb_g = g.DefinedUntil;

            var lf = tb_f - ta_f;
            var lg = tb_g - ta_g;
            var shortestLength = Rational.Min(lf, lg);
            var limitCutEnd = ta_f + ta_g + shortestLength;

            bool cutEndCheck;
            if(useIsomorphism)
                cutEndCheck = true;
            else
                cutEndCheck = cutEnd < limitCutEnd;

            if (cutEndCheck)
            #else
            if (useIsomorphism)
            #endif
            {
                // the following heuristic roughly computes how many elementary convolutions would be involved
                // using direct or inverse method to choose which one to perform
                // discussed in [ZNS23a], refined in [ZNS26] Section 5.2, adapting Equation (38) and Algorithm 7

                var aConstantSegments = f.Elements.Count(e => e is Segment {IsConstant: true});
                var aNonConstantSegments = f.Elements.Count(e => e is Segment {IsConstant: false});
                var aPoints = f.Elements.Count(e => e is Point);
                var aPointsNotKept = f.EndsWithPlateau ? aConstantSegments - 1 : aConstantSegments;
                var aPointsKept = aPoints - aPointsNotKept;
                var aKept = (long)aNonConstantSegments + aPointsKept;
                var aNotKept = (long)aConstantSegments + aPointsNotKept;

                var bConstantSegments = g.Elements.Count(e => e is Segment {IsConstant: true});
                var bNonConstantSegments = g.Elements.Count(e => e is Segment {IsConstant: false});
                var bPoints = g.Elements.Count(e => e is Point);
                var bPointsNotKept = g.EndsWithPlateau ? bConstantSegments - 1 : bConstantSegments;
                var bPointsKept = bPoints - bPointsNotKept;
                var bKept = (long)bNonConstantSegments + bPointsKept;
                var bNotKept = (long)bConstantSegments + bPointsNotKept;

                var aDiscontinuities = f.EnumerateBreakpoints()
                    .Count(bp => bp.right != null && bp.center.Value != bp.right.RightLimitAtStartTime);
                var bDiscontinuities = g.EnumerateBreakpoints()
                    .Count(bp => bp.right != null && bp.center.Value != bp.right.RightLimitAtStartTime);
                var aReplaced = 2L * aDiscontinuities;
                var bReplaced = 2L * bDiscontinuities;

                var directCount = aNotKept * bNotKept + aNotKept * bKept + aKept * bNotKept;
                // Stop accumulating once the inverse estimate cannot win, keeping the sum within long's range.
                var inverseCount = aReplaced * bReplaced;
                if (inverseCount < directCount)
                    inverseCount += aReplaced * bKept;
                if (inverseCount < directCount)
                    inverseCount += aKept * bReplaced;

                if (directCount > inverseCount)
                {
                    var tb_f_prime = f.LastPlateauStart;
                    var tb_g_prime = g.LastPlateauStart;

                    var f_lpi = f.LowerPseudoInverse(false);
                    var g_lpi = g.LowerPseudoInverse(false);
                    var minp = Sequence.Convolution(
                        f_lpi, g_lpi,
                        cutEnd: cutCeiling, cutCeiling: cutEnd,
                        isEndIncluded: true, isCeilingIncluded: true,
                        settings: settings with {UseBySequenceConvolutionIsospeedOptimization = false});
                    var inverse_raw = minp.UpperPseudoInverse(false);
                    if (inverse_raw.DefinedUntil < resultSupport.Upper ||
                        inverse_raw.DefinedUntil == resultSupport.Upper && resultSupport.IsUpperIncluded && inverse_raw.IsRightOpen)
                    {
                        var end = inverse_raw.DefinedUntil;
                        var value = inverse_raw.IsRightClosed ? inverse_raw.ValueAt(end) : inverse_raw.LeftLimitAt(end);
                        var extension = Sequence.Constant(value, end, resultSupport.Upper,
                            isStartIncluded: inverse_raw.IsRightOpen, isEndIncluded: resultSupport.IsUpperIncluded);
                        inverse_raw = inverse_raw.Elements
                            .Concat(extension.Elements)
                            .ToSequence();
                    }

                    Sequence inverse;
                    if (tb_f_prime == f.DefinedUntil && tb_g_prime == g.DefinedUntil)
                    {
                        inverse = inverse_raw;
                    }
                    else
                    {
                        // todo: can be optimized by applying horizontal and vertical filtering 
                        var missingElements = new List<Element> { };
                        if (tb_f_prime < f.DefinedUntil)
                        {
                            var pf = f.GetElementAt(tb_f_prime);
                            var sf = f.GetSegmentAfter(tb_f_prime, cutToTime: false);
                            foreach (var eg in g.Elements)
                            {
                                missingElements.AddRange(Element.MaxPlusConvolution(pf, eg));
                                missingElements.AddRange(Element.MaxPlusConvolution(sf, eg));
                            }
                        }

                        if (tb_g_prime < g.DefinedUntil)
                        {
                            var pg = g.GetElementAt(tb_g_prime);
                            var sg = g.GetSegmentAfter(tb_g_prime, cutToTime: false);
                            foreach (var ef in f.Elements)
                            {
                                missingElements.AddRange(Element.MaxPlusConvolution(ef, pg));
                                missingElements.AddRange(Element.MaxPlusConvolution(ef, sg));
                            }
                        }

                        var upperEnvelope = missingElements.UpperEnvelope(settings: settings);
                        var ext = upperEnvelope.ToSequence(
                            fillFrom: upperEnvelope.First().StartTime, 
                            fillTo: upperEnvelope.Last().EndTime, 
                            fillWith: Rational.MinusInfinity
                        );
                        inverse = Sequence.Maximum(ext, inverse_raw, false, settings: settings);
                    }

                    return Finish(inverse);
                }
            }
        }

        if (f.IsMinusInfinite || g.IsMinusInfinite)
        {
            return Sequence.Constant(Rational.MinusInfinity, resultSupport.Lower, resultSupport.Upper,
                resultSupport.IsLowerIncluded, resultSupport.IsUpperIncluded);
        }

        var areSequenceEqual = Equivalent(f, g);
        #if DO_LOG
        var countStopwatch = Stopwatch.StartNew();
        #endif
        var pairsCount = GetElementPairs().LongCount();
        #if DO_LOG
        countStopwatch.Stop();
        logger.Trace($"Max-plus Convolution: counted {pairsCount} pairs in {countStopwatch.Elapsed}");
        #endif



        IEnumerable<Element> result;
        if (settings.UseConvolutionPartitioning && pairsCount > settings.ConvolutionPartitioningThreshold)
            result = PartitionedConvolution();
        else
        if (settings.UseParallelConvolution && settings.DegreeOfParallelism > 1 &&
            pairsCount >= settings.ConvolutionParallelizationThreshold)
            result = ParallelConvolution();
        else
            result = SerialConvolution();

        return Finish(result.ToSequence());

        Sequence Finish(Sequence sequence)
        {
            var support = cutCeiling == Rational.PlusInfinity ? resultSupport :
                Interval.Intersection(sequence.Support, resultSupport)
                ?? throw new ArgumentException("The convolution has no values within the requested support.");
            var cut = sequence.Cut(support, settings);
            return cutCeiling == Rational.PlusInfinity ? cut : cut.Elements
                .CutWithCeiling(cutCeiling, isCeilingIncluded)
                .ToSequence();
        }

        IEnumerable<(Element ea, Element eb)> GetElementPairs()
        {
            // an element valued $-\infty$ never wins the maximum, so it is skipped;
            // one valued $+\infty$ always does, so it is kept
            var elementPairs = f.Elements
                .Where(ea => !ea.IsMinusInfinite)
                .SelectMany(ea => g.Elements
                    .Where(eb => !eb.IsMinusInfinite)
                    .Where(eb => PairBeforeEnd(ea, eb))
                    .Select(eb => (a: ea, b: eb))
                );

            // if self-convolution, filter out symmetric pairs
            if (areSequenceEqual)
                elementPairs = elementPairs.Where(pair => pair.a.StartTime <= pair.b.StartTime);

            if (cutCeiling != Rational.PlusInfinity)
            {
                var firstSafeCeiling = elementPairs
                    .Select(p => ConvolutionStartingPoint(p.a, p.b))
                    .Where(p => p.value > cutCeiling)
                    .Select(p => new (Rational time, Rational value)?(p))
                    .MinBy(p => p?.time)
                    ?.value;

                if (firstSafeCeiling != null)
                {
                    elementPairs = elementPairs 
                        .Where(p => ConvolutionStartingValue(p.a, p.b) <= firstSafeCeiling);
                }

                (Rational time, Rational value) ConvolutionStartingPoint(Element ea, Element eb)
                {
                    return (
                        time: ea.StartTime + eb.StartTime,
                        value: ConvolutionStartingValue(ea, eb)
                    );
                }

                Rational ConvolutionStartingValue(Element ea, Element eb)
                {
                    return GetStart(ea) + GetStart(eb);

                    Rational GetStart(Element e)
                    {
                        switch (e)
                        {
                            case Point p:
                                return p.Value;
                            case Segment s:
                                return s.RightLimitAtStartTime;
                            default:
                                throw new InvalidCastException();
                        }
                    }
                }
            }
            else
                return elementPairs;

            return elementPairs;

            bool PairBeforeEnd(Element ea, Element eb)
            {
                if (cutEnd == Rational.PlusInfinity)
                    return true;

                if (isEndIncluded)
                {
                    if (ea is Point pa && eb is Point pb)
                        return pa.Time + pb.Time <= cutEnd;
                    else
                        return ea.StartTime + eb.StartTime < cutEnd;
                }
                else
                    return ea.StartTime + eb.StartTime < cutEnd;
            }
        }

        IEnumerable<Element> SerialConvolution()
        {
            #if DO_LOG
            logger.Trace($"Running serial convolution, {pairsCount} pairs.");
            #endif

            var convolutionElements = GetElementPairs() 
                .SelectMany(pair => Element.MaxPlusConvolution(pair.ea, pair.eb, cutEnd))
                .ToList();

            var upperEnvelope = convolutionElements.UpperEnvelope(settings);
            if (f.IsFinite && g.IsFinite)
                return upperEnvelope;
            else
                // gaps may be expected
                return upperEnvelope.Fill(resultSupport, Rational.MinusInfinity);
        }

        IEnumerable<Element> ParallelConvolution()
        {
            #if DO_LOG
            logger.Trace($"Running parallel convolution, {pairsCount} pairs.");
            #endif

            var convolutionElements = GetElementPairs()
                .AsParallel()
                .WithDegreeOfParallelism(settings.DegreeOfParallelism)
                .SelectMany(pair => Element.MaxPlusConvolution(pair.ea, pair.eb, cutEnd))
                .WithoutAggregateException()
                .ToList();

            var upperEnvelope = convolutionElements.UpperEnvelope(settings);
            if (f.IsFinite && g.IsFinite)
                return upperEnvelope;
            else
                // gaps may be expected
                return upperEnvelope.Fill(resultSupport, Rational.MinusInfinity);
        }

        // The elementPairs are partitioned in smaller sets (without any ordering)
        // From each set, the convolutions are computed and then their lower envelope
        // The resulting sequences will have gaps
        // Those partial convolutions are then merged via Sequence.UpperEnvelope
        IEnumerable<Element> PartitionedConvolution()
        {
            #if DO_LOG
            logger.Trace($"Running partitioned convolution, {pairsCount} pairs.");
            #endif

            var partialConvolutions = PartitionConvolutionElements()
                .Select(elements =>
                    elements.UpperEnvelope(settings)
                    .Fill(resultSupport, Rational.MinusInfinity)
                    .ToSequence()
                );

            IEnumerable<Element> upperEnvelope;
            if (!settings.UseParallelListUpperEnvelope && !settings.UseParallelUpperEnvelope)
                upperEnvelope = MergePartialEnvelopes(partialConvolutions, EnvelopeKind.Upper);
            else
                upperEnvelope = partialConvolutions.ToList()
                    .UpperEnvelope(settings);

            if (f.IsFinite && g.IsFinite)
            {
                return upperEnvelope
                    .Where(e => e.IsFinite);
            }
            else
            {
                // gaps may be expected
                return upperEnvelope.Fill(resultSupport, Rational.MinusInfinity);
            }

            IEnumerable<IReadOnlyList<Element>> PartitionConvolutionElements()
            {
                int partitionsCount = (int)
                    Math.Ceiling((double)pairsCount / settings.ConvolutionPartitioningThreshold);
                #if DO_LOG
                logger.Trace($"Partitioning {pairsCount} pairs in {partitionsCount} chunks of {settings.ConvolutionPartitioningThreshold}.");
                #endif

                var partitions = GetElementPairs()
                    .Chunk(settings.ConvolutionPartitioningThreshold);

                foreach (var partition in partitions)
                {
                    IReadOnlyList<Element> convolutionElements;
                    if (settings.UseParallelConvolution && settings.DegreeOfParallelism > 1)
                    {
                        convolutionElements = partition
                            .AsParallel()
                            .WithDegreeOfParallelism(settings.DegreeOfParallelism)
                            .SelectMany(pair => Element.MaxPlusConvolution(pair.ea, pair.eb, cutEnd))
                            .WithoutAggregateException()
                            .ToList();
                    }
                    else
                    {
                        convolutionElements = partition
                            .SelectMany(pair => Element.MaxPlusConvolution(pair.ea, pair.eb, cutEnd))
                            .ToList();
                    }

                    yield return convolutionElements;
                }
            }
        }
        #endif
    }

    /// <summary>
    /// Computes the max-plus convolution of two sequences.
    /// </summary>
    /// <param name="sequence">The sequence to process.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <param name="cutEnd">If defined, computation of convolutions beyond the given limit will be omitted.</param>
    /// <returns>The result of the convolution.</returns>
    /// <remarks>Max-plus operators are defined through min-plus operators, see [DNC18] Section 2.4</remarks>
    public Sequence MaxPlusConvolution(Sequence sequence, ComputationSettings? settings = null, Rational? cutEnd = null)
        => MaxPlusConvolution(this, sequence, settings, cutEnd);

    /// <summary>
    /// Computes the max-plus deconvolution of two sequences.
    /// </summary>
    /// <param name="a">The first operand.</param>
    /// <param name="b">The second operand.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result of the max-plus deconvolution.</returns>
    /// <remarks>Max-plus operators are defined through min-plus operators, see [DNC18] Section 2.4</remarks>
    /// <exception cref="UndeterminedResultException">If an element deconvolution requires subtracting two infinities of the same sign.</exception>
    public static Sequence MaxPlusDeconvolution(Sequence a, Sequence b, ComputationSettings? settings = null)
    {
        #if DO_LOG
        logger.Trace("Computing max-plus deconvolution");
        #endif
        return -Deconvolution(-a, -b, settings: settings);
    }

    /// <summary>
    /// Computes the max-plus deconvolution of two sequences.
    /// </summary>
    /// <param name="sequence">The sequence to process.</param>
    /// <param name="settings">Optional settings for the operation.</param>
    /// <returns>The result of the max-plus deconvolution.</returns>
    /// <remarks>Max-plus operators are defined through min-plus operators, see [DNC18] Section 2.4</remarks>
    /// <exception cref="UndeterminedResultException">If an element deconvolution requires subtracting two infinities of the same sign.</exception>
    public Sequence MaxPlusDeconvolution(Sequence sequence, ComputationSettings? settings = null)
    {
        #if DO_LOG
        logger.Trace("Computing max-plus deconvolution");
        #endif
        return -Deconvolution(-this, -sequence, settings: settings);
    }

    #endregion Max-plus operators

    #region Composition
    
    /// <summary>
    /// Computes the composition $f(g(t))$ over the support of <paramref name="g"/>.
    /// </summary>
    /// <param name="f">
    /// Outer function, must be defined over a superset of the image of <paramref name="g"/>.
    /// </param>
    /// <param name="g">Inner function, finite-valued, non-negative and non-decreasing.</param>
    /// <exception cref="ArgumentException">
    /// If the operands are not defined as expected, i.e. if there are values attained by <paramref name="g"/> that are not in the support of <paramref name="f"/>.
    /// </exception>
    /// <returns>
    /// The result of the composition.
    /// Has the same support as <paramref name="g"/>.
    /// </returns>
    /// <remarks>
    /// Algorithmic properties discussed in [ZNS23b], which covers the right boundary of <paramref name="g"/>.
    /// The left boundary, and the sequences of a single element, are covered in [TBP-COMP-SEQ-EXT].
    /// Its case codes name the checks below.
    /// The general case discovers the same breakpoint/preimage partition by walking forward through the outer function as the inner values increase.
    /// The streamed result is merged and materialized here; the raw traversal is <see cref="SequenceExtensions.Composition"/>.
    /// </remarks>
    public static Sequence Composition(Sequence f, Sequence g)
    {
        if (!g.IsNonNegative)
            throw new ArgumentException("Inner sequence of composition must be non-negative");
        if (!g.IsNonDecreasing)
            throw new ArgumentException("Inner sequence of composition must be non-decreasing");
        if (!g.IsFinite)
            throw new ArgumentException("Inner sequence of composition must be finite");
        
        if (g.Count == 1)
        {
            // single-element edge cases
            var gElement = g.Elements.Single();
            if (gElement is Point pg)
            {
                if(!f.IsDefinedAt(pg.Value))
                    throw new ArgumentException("Outer sequence of composition must be defined over image of inner sequence (case gP)"); // [TBP-COMP-SEQ-EXT] gP
                return new Sequence([
                    new Point(pg.Time, f.ValueAt(pg.Value))
                ]);
            }
            else if (gElement is Segment sg)
            {
                if (sg.IsConstant)
                {
                    if(!f.IsDefinedAt(sg.RightLimitAtStartTime))
                        throw new ArgumentException("Outer sequence of composition must be defined over image of inner sequence (case gSc)"); // [TBP-COMP-SEQ-EXT] gSc
                    return new Sequence([
                        Segment.Constant(sg.StartTime, sg.EndTime, f.ValueAt(sg.RightLimitAtStartTime))
                    ]);
                }
                else
                {
                    if(!f.IsDefinedAfter(sg.RightLimitAtStartTime))
                        throw new ArgumentException("Outer sequence of composition must be defined over image of inner sequence (case gSiL)"); // [TBP-COMP-SEQ-EXT] gSiL
                    if(!f.IsDefinedBefore(sg.LeftLimitAtEndTime))
                        throw new ArgumentException("Outer sequence of composition must be defined over image of inner sequence (case gSiR)"); // [TBP-COMP-SEQ-EXT] gSiR
                    var fCut = f.CutAsEnumerable(sg.RightLimitAtStartTime, sg.LeftLimitAtEndTime, false, false);
                    var sequence = fCut.Select<Element, Element>(ef =>
                    {
                        if (ef is Segment sf)
                            return new Segment(
                                sg.StartTime + (sf.StartTime - sg.RightLimitAtStartTime) / sg.Slope,
                                sg.StartTime + (sf.EndTime - sg.RightLimitAtStartTime) / sg.Slope,
                                sf.RightLimitAtStartTime,
                                sg.Slope * sf.Slope
                            );
                        else if (ef is Point pf)
                            return new Point(
                                sg.StartTime + (pf.Time - sg.RightLimitAtStartTime) / sg.Slope,
                                pf.Value
                            );
                        else
                            throw new InvalidCastException();
                    }).ToSequence();
                    return sequence;
                }
            }
            else
                throw new InvalidCastException();
        }
        else
        {
            var gImageStart = g.IsLeftClosed ?
                g.ValueAt(g.DefinedFrom) :
                g.RightLimitAt(g.DefinedFrom);
            
            var gImageEnd = g.IsRightClosed ?
                g.ValueAt(g.DefinedUntil) :
                g.LeftLimitAt(g.DefinedUntil);
            
            // The six boundary rules of [TBP-COMP-SEQ-EXT], cases gLC, gLOc, gLOi, gRC, gROc and gROi:
            // which of defined-at, defined-after and defined-before is required of f depends on two things:
            // whether the boundary of g is open, and whether the segment there is constant.
            if (g.IsLeftClosed)
            {
                if (!f.IsDefinedAt(gImageStart))
                    throw new ArgumentException(
                        "Outer sequence of composition must be defined over image of inner sequence (case gLC)");
            }
            else // g is left-open
            {
                var gs = (Segment) g.Elements[0];
                if (gs.IsConstant)
                {
                    if(!f.IsDefinedAt(gImageStart))
                        throw new ArgumentException(
                            "Outer sequence of composition must be defined over image of inner sequence (case gLOc)");
                }
                else // gs is increasing segment
                {
                    if(!f.IsDefinedAfter(gImageStart))
                        throw new ArgumentException(
                            "Outer sequence of composition must be defined over image of inner sequence (case gLOi)");
                }
            }
            
            if (g.IsRightClosed)
            {
                if (!f.IsDefinedAt(gImageEnd))
                    throw new ArgumentException(
                        "Outer sequence of composition must be defined over image of inner sequence (case gRC)");
            }
            else // g is right-open
            {
                var gs = (Segment) g.Elements[^1];
                if (gs.IsConstant)
                {
                    if(!f.IsDefinedAt(gImageEnd))
                        throw new ArgumentException(
                            "Outer sequence of composition must be defined over image of inner sequence (case gROc)");
                }
                else // gs is increasing segment
                {
                    if(!f.IsDefinedBefore(gImageEnd))
                        throw new ArgumentException(
                            "Outer sequence of composition must be defined over image of inner sequence (case gROi)");
                }
            }
                    
            return f.Elements.Composition(g.Elements)
                .MergeAsEnumerable()
                .ToSequence();
        }
    }

    /// <summary>
    /// Computes the composition of this sequence, $f$, and <paramref name="g"/>, i.e. $f(g(t))$, over the support of <paramref name="g"/>.
    /// This sequence must be defined at every value attained by <paramref name="g"/>.
    /// </summary>
    /// <param name="g">Inner function, finite-valued, non-negative and non-decreasing.</param>
    /// <exception cref="ArgumentException">If the operands are not defined as expected.</exception>
    /// <returns>The result of the composition.</returns>
    public Sequence Composition(Sequence g)
        => Composition(this, g);

    #endregion Composition
}
