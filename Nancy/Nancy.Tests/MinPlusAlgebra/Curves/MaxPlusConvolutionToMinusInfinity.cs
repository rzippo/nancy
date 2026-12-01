using System.Collections.Generic;
using System.Linq;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Numerics;
using Xunit;

namespace Unipi.Nancy.Tests.MinPlusAlgebra.Curves;

/// <summary>
/// Max-plus convolutions of curves that end at $-\infty$, checked against the dual min-plus convolution, $f \overline{\otimes} g = -((-f) \otimes (-g))$.
/// </summary>
/// <remarks>
/// Subtracting the delay curve $\delta_t$ makes a curve $-\infty$ after $t$.
/// Such curves have equal pseudo-period slopes, so their max-plus convolution takes the single pass.
/// </remarks>
public class MaxPlusConvolutionToMinusInfinity
{
    private static readonly Dictionary<string, Curve> Curves = BuildCurves();

    private static Dictionary<string, Curve> BuildCurves()
    {
        var bases = new (string Name, Curve Curve)[]
        {
            ("rate 1", new RateLatencyServiceCurve(1, 0)),
            ("stair 2 every 3", new StairCurve(2, 3)),
            ("token bucket 1, 2", new SigmaRhoArrivalCurve(2, 1)),
        };
        var times = new Rational[] { new(1, 2), 1, 3 };
        return bases
            .SelectMany(b => times.Select(t => ($"{b.Name}, -inf after {t}", Curve.Subtraction(b.Curve, new DelayServiceCurve(t)))))
            .ToDictionary(c => c.Item1, c => c.Item2);
    }

    public static IEnumerable<object[]> Pairs()
        => Curves.Keys.SelectMany(f => Curves.Keys.Select(g => new object[] { f, g }));

    [Theory]
    [MemberData(nameof(Pairs))]
    public void AgreesWithTheDualConvolution(string fName, string gName)
    {
        var f = Curves[fName];
        var g = Curves[gName];
        var expected = Curve.Convolution(f.Negate(), g.Negate()).Negate();
        Assert.True(Curve.Equivalent(expected, Curve.MaxPlusConvolution(f, g)));
    }

    // The result is finite up to t = 1, where it ends with a point: f(1/2) + f(1/2) = 1.
    [Fact]
    public void KeepsTheValueAtTheLastFinitePoint()
    {
        var f = Curves["rate 1, -inf after 1/2"];
        var result = Curve.MaxPlusConvolution(f, f);
        Assert.Equal(1, result.ValueAt(1));
        Assert.Equal(Rational.MinusInfinity, result.ValueAt(new Rational(5, 4)));
    }
}
