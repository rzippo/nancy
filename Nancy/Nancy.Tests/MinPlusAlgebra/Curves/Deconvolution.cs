using System;
using System.Collections.Generic;
using System.Linq;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Numerics;
using Xunit;

namespace Unipi.Nancy.Tests.MinPlusAlgebra.Curves;

public class Deconvolution
{
    private readonly ITestOutputHelper _testOutputHelper;

    public Deconvolution(ITestOutputHelper testOutputHelper)
    {
        _testOutputHelper = testOutputHelper;
    }

    [Fact]
    public void SigmaRho_RateLatency_0()
    {
        SigmaRhoArrivalCurve arrival = new SigmaRhoArrivalCurve(sigma: 20, rho: 10);
        RateLatencyServiceCurve service = new RateLatencyServiceCurve(rate: 30, latency: 10);

        Curve deconvolution = arrival.Deconvolution(service);

        Assert.False(deconvolution.IsZero);
        Assert.True(deconvolution.IsContinuous);
        Assert.True(deconvolution.IsRightContinuous);
        Assert.True(deconvolution.IsContinuousExceptOrigin);
        Assert.True(deconvolution.IsLeftContinuous);
        Assert.True(deconvolution.IsUltimatelyPlain);
        Assert.True(deconvolution.IsPlain);
        Assert.True(deconvolution.IsUltimatelyAffine);

        Assert.Equal(120, deconvolution.ValueAt(0));
        Assert.Equal(120, deconvolution.RightLimitAt(0));
        Assert.Equal(arrival.PseudoPeriodSlope, deconvolution.PseudoPeriodSlope);
    }

    [Fact]
    public void SigmaRho_RateLatency_1()
    {
        SigmaRhoArrivalCurve arrival = new SigmaRhoArrivalCurve(sigma: 15, rho: 30);
        RateLatencyServiceCurve service = new RateLatencyServiceCurve(rate: 40, latency: 25);

        Curve deconvolution = arrival.Deconvolution(service);

        Assert.False(deconvolution.IsZero);
        Assert.True(deconvolution.IsContinuous);
        Assert.True(deconvolution.IsRightContinuous);
        Assert.True(deconvolution.IsContinuousExceptOrigin);
        Assert.True(deconvolution.IsLeftContinuous);
        Assert.True(deconvolution.IsUltimatelyPlain);
        Assert.True(deconvolution.IsPlain);
        Assert.True(deconvolution.IsUltimatelyAffine);

        Assert.Equal(765, deconvolution.ValueAt(0));
        Assert.Equal(765, deconvolution.RightLimitAt(0));
        Assert.Equal(arrival.PseudoPeriodSlope, deconvolution.PseudoPeriodSlope);
    }

    [Fact]
    public void SigmaRho_RateLatency_2()
    {
        SigmaRhoArrivalCurve arrival = new SigmaRhoArrivalCurve(sigma: 15, rho: 30);
        RateLatencyServiceCurve service = new RateLatencyServiceCurve(rate: 20, latency: 10);

        Curve deconvolution = arrival.Deconvolution(service);

        Assert.False(deconvolution.IsZero);
        Assert.True(deconvolution.IsContinuous);
        Assert.True(deconvolution.IsUltimatelyPlain);
        Assert.True(deconvolution.IsPlain);
        Assert.True(deconvolution.IsUltimatelyInfinite);

        Assert.Equal(Rational.PlusInfinity, deconvolution.ValueAt(0));
        Assert.Equal(Rational.PlusInfinity, deconvolution.ValueAt(70));
        Assert.Equal(Rational.PlusInfinity, deconvolution.ValueAt(100));
    }

    [Fact]
    public void Generic()
    {
        // values for this test are from RTaW playground
        var arrivalParts = new[]
        {
            new SigmaRhoArrivalCurve(sigma: 2, rho: new Rational(7, 4)),
            new SigmaRhoArrivalCurve(sigma: 3, rho: new Rational(4, 5)),
            new SigmaRhoArrivalCurve(sigma: 5, rho: new Rational(2, 5))
        };
        var arrival = Curve.Minimum(arrivalParts);
        var service = new RateLatencyServiceCurve(2, 2);
        var expected = arrival.ForwardBy(2);

        var deconv = Curve.Deconvolution(arrival, service);
        Assert.True(Curve.Equivalent(expected, deconv));
    }

    public static List<(Curve f, Curve g, Curve expected)> KnownCases =
    [
        // two arrival rates and three service rates: the result has three pieces
        (
            Curve.Minimum(new SigmaRhoArrivalCurve(20, 9), new SigmaRhoArrivalCurve(76, 2)),
            Curve.Maximum(Curve.Maximum(new RateLatencyServiceCurve(1, 0), new RateLatencyServiceCurve(5, new Rational(12, 5))), new RateLatencyServiceCurve(15, new Rational(24, 5))),
            Curve.Minimum(Curve.Minimum(new SigmaRhoArrivalCurve(56, 9), new SigmaRhoArrivalCurve(64, 5)), new SigmaRhoArrivalCurve(79, 2)).WithOriginAt(56)
        ),
        // the arrival curve has no burst
        (
            Curve.Minimum(new RateLatencyServiceCurve(5, 0), new SigmaRhoArrivalCurve(10, 1)),
            new RateLatencyServiceCurve(2, 1),
            Curve.Minimum(new SigmaRhoArrivalCurve(new Rational(19, 2), 2), new SigmaRhoArrivalCurve(11, 1)).WithOriginAt(new Rational(19, 2))
        ),
        // the first rate of the arrival curve exceeds that of the service curve
        (
            Curve.Minimum(new SigmaRhoArrivalCurve(1, 2), new SigmaRhoArrivalCurve(16, new Rational(1, 2))),
            Curve.Maximum(new RateLatencyServiceCurve(1, 0), new RateLatencyServiceCurve(10, new Rational(9, 2))),
            Curve.Minimum(Curve.Minimum(new SigmaRhoArrivalCurve(6, 2), new SigmaRhoArrivalCurve(11, 1)), new SigmaRhoArrivalCurve(16, new Rational(1, 2))).WithOriginAt(6)
        ),
        // the arrival curve is zero up to a latency
        (
            Curve.Convolution(new SigmaRhoArrivalCurve(10, 1), new RateLatencyServiceCurve(5, 1)),
            new RateLatencyServiceCurve(2, 1),
            Curve.Minimum(new SigmaRhoArrivalCurve(new Rational(15, 2), 2), new SigmaRhoArrivalCurve(10, 1)).WithOriginAt(new Rational(15, 2))
        ),
    ];

    public static IEnumerable<object[]> KnownCasesTestCases()
        => KnownCases.ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(KnownCasesTestCases))]
    public void DeconvolutionEquivalence(Curve f, Curve g, Curve expected)
    {
        var result = Curve.Deconvolution(f, g);
        _testOutputHelper.WriteLine($"var result = {result.ToCodeString()}");
        Assert.True(Curve.Equivalent(expected, result));
    }

    public static List<(Curve f, Curve g)> UndefinedDeconvolutions =
    [
        // edge case: two UI curves, one from 1, the other from 5
        (
            f: new Curve(
                new Sequence([
                    Point.Origin(),
                    Segment.Zero(0, 1),
                    Point.Zero(1),
                    Segment.PlusInfinite(1, 3)
                ]),
                2,
                1,
                0
            ),
            g: new Curve(
                new Sequence([
                    Point.Origin(),
                    Segment.Zero(0, 5),
                    Point.Zero(5),
                    Segment.PlusInfinite(5, 7)
                ]),
                6,
                1,
                0
            )
        )
    ];

    public static IEnumerable<object[]> UndefinedDeconvolutionsTestCases()
        => UndefinedDeconvolutions.ToXUnitTestCases();

    /// <summary>
    /// Both operands reach $+\infty$, so the terms past the later of the two reach $(+\infty) - (+\infty)$.
    /// The library adopts no convention for that combination, so the deconvolution is undefined rather than $+\infty$.
    /// </summary>
    [Theory]
    [MemberData(nameof(UndefinedDeconvolutionsTestCases))]
    public void UndefinedDeconvolutionsThrow(Curve f, Curve g)
    {
        _testOutputHelper.WriteLine($"var f = {f.ToCodeString()}");
        _testOutputHelper.WriteLine($"var g = {g.ToCodeString()}");
        Assert.Throws<UndeterminedResultException>(() => Curve.Deconvolution(f, g));
    }
    
    public static IEnumerable<object[]> GetConvolutionInverseTestCases()
    {
        var testcases = new (Curve arrival, Curve service)[]
        {
            (
                arrival: new SigmaRhoArrivalCurve(3, 4),
                service: new RateLatencyServiceCurve(5, 2)
            ),
            (
                arrival: new SigmaRhoArrivalCurve(3, 0.8m),
                service: new FlowControlCurve(5, 2, 5)
            )
        };

        foreach (var (arrival, service) in testcases)
        {
            yield return new object[] { arrival, service };
        }
    }

    [Theory]
    [MemberData(nameof(GetConvolutionInverseTestCases))]
    public void ConvolutionInverse(Curve arrival, Curve service)
    {
        var departure = Curve.Convolution(arrival, service);
        // this is not the same service curve, but it will yield the same departure 
        var service2 = Curve.Deconvolution(departure, arrival);
        var departure2 = Curve.Convolution(arrival, service2);
        Assert.True(Curve.Equivalent(departure, departure2));
    }

    [Theory]
    [MemberData(nameof(GetConvolutionInverseTestCases))]
    public void ConvolutionInverse_Generic(Curve arrival, Curve service)
    {
        var arrival_generic = new Curve(arrival);
        var service_generic = new Curve(service);

        var departure = Curve.Convolution(arrival_generic, service_generic);
        // this is not the same service curve, but it will yield the same departure 
        var service2 = Curve.Deconvolution(departure, arrival_generic);
        var departure2 = Curve.Convolution(arrival_generic, service2);
        Assert.True(Curve.Equivalent(departure, departure2));
    }

    public static IEnumerable<object[]> GetSubAdditiveSelfDeconvolutionTestCases()
    {
        var testcases = new SubAdditiveCurve[]
        {
            new SigmaRhoArrivalCurve(1, 0),
            new SigmaRhoArrivalCurve(5, 0),
            new SigmaRhoArrivalCurve(5, 3),
            new FlowControlCurve(3, 4, 2),
        };

        foreach (var curve in testcases)
        {
            yield return new object[] { curve };
        }
    }

    /// <summary>
    /// Tests the equivalence stated in [DNC18] Proposition 2.9 point 1)
    /// </summary>
    [Theory]
    [MemberData(nameof(GetSubAdditiveSelfDeconvolutionTestCases))]
    public void SubAdditiveSelfDeconvolution(SubAdditiveCurve curve)
    {
        var self_deconv = curve.Deconvolution(curve);
        Assert.Equal(curve, self_deconv);
    }

    public static IEnumerable<object[]> GetDeconvolutionDistributionTestCases()
    {
        var curves = new Curve[]
        {
            new RateLatencyServiceCurve(1, 2),
            new RateLatencyServiceCurve(2, 4),
            new RateLatencyServiceCurve(3, 5)
        };

        var tuples = curves
            .SelectMany(f =>
                curves.SelectMany(g =>
                    curves.Select(h => (f, g, h))
                )
            );

        return tuples.ToXUnitTestCases();
    }

    /// <summary>
    /// Tests the inequality stated in [DNC18] Proposition 2.7 point 6)
    /// (f \wedge g) \oslash h \le (f \oslash h) \wedge (g \oslash h)
    /// </summary>
    [Theory]
    [MemberData(nameof(GetDeconvolutionDistributionTestCases))]
    public void DeconvolutionBoundWithDistributionOverMin(Curve f, Curve g, Curve h)
    {
        var left = Curve.Minimum(f, g).Deconvolution(h);
        var right = Curve.Minimum(Curve.Deconvolution(f, h), Curve.Deconvolution(g, h));

        Assert.True(left <= right);
    }

    /// <summary>
    /// Tests the equivalence stated in [DNC18] Proposition 2.8 point 1)
    /// In the text the statement is wrong, probably due to a typo, but the proof shows the correct equivalence:
    /// (f \vee g) \oslash h = (f \oslash h) \vee (g \oslash h)
    /// </summary>
    [Theory]
    [MemberData(nameof(GetDeconvolutionDistributionTestCases))]
    public void DeconvolutionDistributesOverMax(Curve f, Curve g, Curve h)
    {
        var left = Curve.Maximum(f, g).Deconvolution(h);
        var right = Curve.Maximum(Curve.Deconvolution(f, h), Curve.Deconvolution(g, h));

        Assert.True(Curve.Equivalent(left, right));
    }

    [Fact]
    public void Deconvolution_WithMinusInfiniteCurve_ReturnsMinusInfinite()
    {
        var f = Curve.MinusInfinite();
        var g = new RateLatencyServiceCurve(rate: 1, latency: 0);

        var result = f.Deconvolution(g);

        Assert.True(result.IsMinusInfinite);
    }

    [Fact]
    public void Deconvolution_WithPlusInfiniteService_ReturnsMinusInfinite()
    {
        var f = new RateLatencyServiceCurve(rate: 1, latency: 0);
        var g = Curve.PlusInfinite();

        var result = f.Deconvolution(g);

        Assert.True(result.IsMinusInfinite);
    }

    public static List<Curve> DelayDeconvolutionCurves = [
        // non-decreasing through the origin: the ForwardBy shortcut fires
        new RateLatencyServiceCurve(2, 1),
        // non-decreasing, f(0) = 5: the shortcut must not fire
        new RateLatencyServiceCurve(2, 1).VerticalShift(5, false),
        // decreasing: the shortcut must not fire
        new Curve(
            baseSequence: new Sequence(new Element[]
            {
                Point.Origin(),
                new Segment(0, 2, 0, -2),
                new Point(2, -4),
                Segment.Constant(2, 3, -4)
            }),
            pseudoPeriodStart: 2,
            pseudoPeriodLength: 1,
            pseudoPeriodHeight: 0
        ),
        // zero up to a latency, then concave: the shortcut fires
        Curve.Convolution(new SigmaRhoArrivalCurve(10, 1), new RateLatencyServiceCurve(5, 1)),
    ];

    public static IEnumerable<object[]> GetDelayDeconvolutionTestCases()
        => DelayDeconvolutionCurves.ToXUnitTestCases();

    [Theory]
    [MemberData(nameof(GetDelayDeconvolutionTestCases))]
    public void DelayDeconvolution_ShortcutMatchesGeneralAlgorithm(Curve curve)
    {
        var delay = new DelayServiceCurve(3);
        var settings = ComputationSettings.Default();

        var withShortcut = Curve.Deconvolution(curve, delay, settings);
        var withoutShortcut = Curve.Deconvolution(curve, delay, settings with { UseDelayDeconvolutionShortcut = false });

        Assert.True(Curve.Equivalent(withShortcut, withoutShortcut));
    }
}