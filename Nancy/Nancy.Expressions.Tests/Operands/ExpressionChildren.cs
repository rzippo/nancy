using System;
using System.Collections.Generic;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.Expressions.Visitors;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Numerics;
using Xunit;

namespace Unipi.Nancy.Expressions.Tests.Operands;

public class ExpressionChildren
{
    public static IEnumerable<object[]> Cases()
    {
        var a = new RationalNumberExpression(2, "a");
        var b = new RationalNumberExpression(3, "b");
        var unary = new NegateRationalExpression(a);
        var curve = new ConcreteCurveExpression(new ConstantCurve(1), "f");
        var other = new ConcreteCurveExpression(new ConstantCurve(3), "g");
        var sequence = new ConcreteSequenceExpression(new Sequence([Point.Origin()]), "s");
        var cut = new CurveCutExpression(curve, new Interval(0, 5, true, true));

        yield return [a, Array.Empty<IExpression>()];
        yield return [curve, Array.Empty<IExpression>()];
        yield return [sequence, Array.Empty<IExpression>()];
        yield return [new CurvePlaceholderExpression("p"), Array.Empty<IExpression>()];
        yield return [new CeilExpression(curve), new IExpression[] { curve }];
        yield return [new ScaleExpression(curve, b), new IExpression[] { curve, b }];
        yield return [new AdditionExpression([curve, other]), new IExpression[] { curve, other }];
        yield return [cut, new IExpression[] { curve }];
        yield return [new SequenceDelayExpression(sequence, b), new IExpression[] { sequence, b }];
        yield return [new SequenceAdditionExpression([cut, sequence]), new IExpression[] { cut, sequence }];
        yield return [unary, new IExpression[] { a }];
        yield return [new RationalDivisionExpression(unary, b), new IExpression[] { unary, b }];
        yield return [new RationalAdditionExpression([a, b, a]), new IExpression[] { a, b, a }];
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ChildrenPreserveOperandOrderAndIdentity(IExpression expression, IExpression[] expected)
    {
        var wasComputed = expression.IsComputed;
        var children = expression.Children;
        Assert.Equal(wasComputed, expression.IsComputed);
        Assert.Equal(expected.Length, children.Count);
        for (var i = 0; i < expected.Length; i++)
            Assert.Same(expected[i], children[i]);
    }

    private sealed record IdentityExpression(RationalExpression Inner)
        : RationalExpression, IGenericUnaryExpression<Rational, Rational>
    {
        public IGenericExpression<Rational> Operand => Inner;

        public override void Accept(IRationalExpressionVisitor visitor) => Inner.Accept(visitor);

        public override TResult Accept<TResult>(IRationalExpressionVisitor<TResult> visitor) => Inner.Accept(visitor);
    }

    [Fact]
    public void ClearingACustomUnaryOperationReachesItsOperand()
    {
        var inner = new NegateRationalExpression(new RationalNumberExpression(2));
        IExpression expression = new IdentityExpression(inner);
        Assert.Same(inner, Assert.Single(expression.Children));

        inner.ComputeWithoutResult();
        Assert.True(inner.IsComputed);
        expression.ClearValueCache(force: true);
        Assert.False(inner.IsComputed);
    }

    [Fact]
    public void EditingTheReturnedListLeavesTheOperandsInPlace()
    {
        var a = new RationalNumberExpression(2);
        var b = new RationalNumberExpression(3);
        var operands = new List<IGenericExpression<Rational>> { a, b };
        IExpression expression = new RationalAdditionExpression(operands);

        if (expression.Children is System.Collections.IList { IsReadOnly: false } list)
            list[0] = b;

        Assert.Same(a, expression.Children[0]);
    }
}
