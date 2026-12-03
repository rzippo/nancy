using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.Expressions.Json;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Unipi.Nancy.Numerics;
using Xunit;

namespace Unipi.Nancy.Expressions.Tests.Json;

// An expression written as JSON and read back is the same expression: same node types, operands, names, generations and state.
// Caches and settings are not written. Each test holds in every JSON library with an expression converter, unless it names one.
public class ExpressionJsonRoundTrip
{
    private static Sequence SequenceOf(int slope)
        => new([Point.Origin(), new Segment(0, 6, 0, slope), new Point(6, 6 * slope)]);

    private static readonly CurveExpression F = new ConcreteCurveExpression(new ConstantCurve(1), "f");
    private static readonly CurveExpression G = new ConcreteCurveExpression(new RateLatencyServiceCurve(2, 3), "g");
    private static readonly RationalExpression P = new RationalNumberExpression(2, "p");
    private static readonly RationalExpression Q = new RationalNumberExpression(new Rational(5, 3), "q");
    private static readonly SequenceExpression S = new ConcreteSequenceExpression(SequenceOf(1), "s");
    private static readonly SequenceExpression T = new ConcreteSequenceExpression(SequenceOf(2), "t");

    /// <summary>
    /// One expression of each node type, with its state set to values other than the defaults.
    /// </summary>
    internal static IExpression[] OneOfEachType() =>
        [
            new AdditionExpression([F, G], "e"),
            new CeilExpression(F, "e"),
            new CompositionExpression(F, G, "e"),
            new ConcreteCurveExpression(new SigmaRhoArrivalCurve(2, 1), "e"),
            new ConvolutionExpression([F, G], "e"),
            new CurvePlaceholderExpression("p") { Name = "e" },
            new DeconvolutionExpression(F, G, "e"),
            new DelayByExpression(F, Q, "e"),
            new FloorExpression(F, "e"),
            new ForwardByExpression(F, Q, "e"),
            new HorizontalShiftExpression(F, Q, "e"),
            new LowerPseudoInverseExpression(F, "e"),
            new MaximumExpression([F, G], "e"),
            new MaxPlusConvolutionExpression([F, G], "e"),
            new MaxPlusDeconvolutionExpression(F, G, "e"),
            new MinimumExpression([F, G], "e"),
            new NegateExpression(F, "e"),
            new ScaleExpression(F, Q, "e"),
            new SubAdditiveClosureExpression(F, "e"),
            new SubtractionExpression(F, G, "e") { NonNegative = true },
            new SuperAdditiveClosureExpression(F, "e"),
            new ToLeftContinuousExpression(F, "e"),
            new ToLowerNonDecreasingExpression(F, "e"),
            new ToLowerNonIncreasingExpression(F, "e"),
            new ToNonNegativeExpression(F, "e"),
            new ToRightContinuousExpression(F, "e"),
            new ToUpperNonDecreasingExpression(F, "e"),
            new ToUpperNonIncreasingExpression(F, "e"),
            new UpperPseudoInverseExpression(F, "e"),
            new VerticalShiftExpression(F, Q, "e"),
            new WithOriginAtExpression(F, 2, "e"),
            new WithZeroOriginExpression(F, "e"),
            new HorizontalDeviationExpression(F, G, "e"),
            new InfArgExpression(F, "e"),
            new InfArgOverIntervalExpression(F, new Interval(1, 3, true, false), "e"),
            new InfValueExpression(F, "e"),
            new InfValueOverIntervalExpression(F, new Interval(1, 3, true, false), "e"),
            new InvertRationalExpression(P, "e"),
            new LeftLimitAtExpression(F, Q, "e"),
            new MaxArgExpression(F, "e"),
            new MaxArgOverIntervalExpression(F, new Interval(1, 3, true, false), "e"),
            new MaxValueExpression(F, "e"),
            new MaxValueOverIntervalExpression(F, new Interval(1, 3, true, false), "e"),
            new MinArgExpression(F, "e"),
            new MinArgOverIntervalExpression(F, new Interval(1, 3, true, false), "e"),
            new MinValueExpression(F, "e"),
            new MinValueOverIntervalExpression(F, new Interval(1, 3, true, false), "e"),
            new NegateRationalExpression(P, "e"),
            new RationalAbsoluteValueExpression(P, "e"),
            new RationalAdditionExpression([P, Q], "e"),
            new RationalCeilExpression(P, "e"),
            new RationalDivisionExpression(P, Q, "e"),
            new RationalFloorExpression(P, "e"),
            new RationalGreatestCommonDivisorExpression([P, Q], "e"),
            new RationalLeastCommonMultipleExpression([P, Q], "e"),
            new RationalMaximumExpression([P, Q], "e"),
            new RationalMinimumExpression([P, Q], "e"),
            new RationalModuloExpression(P, Q, "e"),
            new RationalNumberExpression(new Rational(3, 4), "e"),
            new RationalPlaceholderExpression("p") { Name = "e" },
            new RationalPowerExpression(P, Q, "e"),
            new RationalProductExpression([P, Q], "e"),
            new RationalSubtractionExpression(P, Q, "e"),
            new RightLimitAtExpression(F, Q, "e"),
            new SequenceHorizontalDeviationExpression(S, T, "e"),
            new SequenceInfArgExpression(S, "e"),
            new SequenceInfValueExpression(S, "e"),
            new SequenceLeftLimitAtExpression(S, Q, "e"),
            new SequenceMaxArgExpression(S, "e"),
            new SequenceMaxValueExpression(S, "e"),
            new SequenceMinArgExpression(S, "e"),
            new SequenceMinValueExpression(S, "e"),
            new SequenceRightLimitAtExpression(S, Q, "e"),
            new SequenceSupArgExpression(S, "e"),
            new SequenceSupValueExpression(S, "e"),
            new SequenceValueAtExpression(S, Q, "e"),
            new SequenceVerticalDeviationExpression(S, T, "e"),
            new SupArgExpression(F, "e"),
            new SupArgOverIntervalExpression(F, new Interval(1, 3, true, false), "e"),
            new SupValueExpression(F, "e"),
            new SupValueOverIntervalExpression(F, new Interval(1, 3, true, false), "e"),
            new ValueAtExpression(F, Q, "e"),
            new VerticalDeviationExpression(F, G, "e"),
            new ZDeviationExpression(F, G, "e"),
            new ConcreteSequenceExpression(SequenceOf(3), "e"),
            new CurveCutExpression(F, new Interval(1, 3, true, false), "e"),
            new CurveCutToNeighbourhoodExpression(F, 1, 3, "e"),
            new SequenceAdditionExpression([S, T], "e"),
            new SequenceCeilExpression(S, "e"),
            new SequenceCompositionExpression(S, T, "e"),
            new SequenceConcatExpression(S, T, true, true, "e"),
            new SequenceConvolutionExpression([S, T], "e"),
            new SequenceCutExpression(S, new Interval(1, 3, true, false), "e"),
            new SequenceCutToNeighbourhoodExpression(S, 1, 3, "e"),
            new SequenceDeconvolutionExpression(S, T, "e"),
            new SequenceDelayExpression(S, Q, "e"),
            new SequenceFloorExpression(S, "e"),
            new SequenceForwardExpression(S, Q, "e"),
            new SequenceHorizontalShiftExpression(S, Q, "e"),
            new SequenceLowerPseudoInverseExpression(S, "e"),
            new SequenceMaximumExpression([S, T], "e"),
            new SequenceMaxPlusConvolutionExpression([S, T], "e"),
            new SequenceMaxPlusDeconvolutionExpression(S, T, "e"),
            new SequenceMinimumExpression([S, T], "e"),
            new SequenceNegateExpression(S, "e"),
            new SequencePlaceholderExpression("p") { Name = "e" },
            new SequenceScaleExpression(S, Q, "e"),
            new SequenceSubtractionExpression(S, T, "e"),
            new SequenceToLeftContinuousExpression(S, "e"),
            new SequenceToNonNegativeExpression(S, "e"),
            new SequenceToRightContinuousExpression(S, "e"),
            new SequenceUpperPseudoInverseExpression(S, "e"),
            new SequenceVerticalShiftExpression(S, Q, "e")
        ];

    public static TheoryData<ExpressionJsonLibrary> Libraries() => ExpressionJsonLibrary.Libraries();

    public static TheoryData<ExpressionJsonLibrary, IExpression> Expressions() => ExpressionJsonLibrary.WithEach(OneOfEachType());

    [Fact]
    public void EveryNodeTypeIsCovered()
    {
        var nodeTypes = typeof(IExpression).Assembly.GetTypes()
            .Where(type => typeof(IExpression).IsAssignableFrom(type) && type is { IsAbstract: false, IsInterface: false })
            .OrderBy(type => type.Name)
            .ToList();
        var covered = OneOfEachType().Select(expression => expression.GetType()).OrderBy(type => type.Name).ToList();

        Assert.Equal(nodeTypes, covered);
    }

    [Theory]
    [MemberData(nameof(Expressions))]
    public void AnExpressionIsReadBackAsWritten(ExpressionJsonLibrary library, IExpression expression)
    {
        var converter = library.Converter();

        var json = converter.Write(expression);
        var read = converter.Read(json);

        Assert.Equal(expression.GetType(), read.GetType());
        Assert.Equal(expression, read);
        Assert.Equal(expression.Name, read.Name);
        Assert.True(JToken.DeepEquals(converter.WriteObject(expression), converter.WriteObject(read)), $"Rewritten as {converter.Write(read)}");
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void AnExpressionIsReadAsTheTypeItIsDeclared(ExpressionJsonLibrary library)
    {
        var converter = library.Converter();
        var expression = new ValueAtExpression(new SubAdditiveClosureExpression(G), P, "v");
        var list = new List<IExpression> { F, expression };

        Assert.Equal(expression, converter.Read<RationalExpression>(converter.Write(expression)));
        Assert.Equal(expression, converter.Read<ValueAtExpression>(converter.WriteAs(expression)));
        Assert.Equal(list, converter.Read<List<IExpression>>(converter.WriteAs(list)));
        Assert.Throws(library.Exception, () => converter.Read<CurveExpression>(converter.Write(expression)));
    }

    public static TheoryData<IExpression> ExpressionsOfEachType() => new(OneOfEachType());

    [Theory]
    [MemberData(nameof(ExpressionsOfEachType))]
    public void ToJsonAndFromJsonReadBackAnExpression(IExpression expression)
    {
        var json = expression.ToJson();

        IExpression read = expression switch
        {
            CurveExpression => CurveExpression.FromJson(json),
            RationalExpression => RationalExpression.FromJson(json),
            SequenceExpression => SequenceExpression.FromJson(json),
            _ => throw new InvalidOperationException($"Unexpected expression {expression.GetType().Name}.")
        };

        Assert.Equal(expression, read);
        Assert.Equal(json, JsonConvert.SerializeObject(expression, new ExpressionNewtonsoftJsonConverter()));
    }

    [Fact]
    public void FromJsonGivesItsSettings()
    {
        var given = new ExpressionSettings();

        var read = CurveExpression.FromJson(new NegateExpression(F).ToJson(), given);

        Assert.Same(given, read.Settings);
    }

    [Fact]
    public void FromJsonRejectsAnExpressionOfAnotherKind()
    {
        Assert.Throws<JsonSerializationException>(() => CurveExpression.FromJson(P.ToJson()));
    }

    [Fact]
    public void FromJsonRejectsANullDocument()
    {
        Assert.Throws<InvalidOperationException>(() => SequenceExpression.FromJson("null"));
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void TheGenerationIsWrittenWhenNotZero(ExpressionJsonLibrary library)
    {
        var converter = library.Converter();
        var expression = new ConvolutionExpression([F, G.WithGeneration(2)], "x").WithGeneration(3);

        var json = converter.WriteObject(expression);
        var read = (ConvolutionExpression)converter.Read(json);

        Assert.Equal(3, json["generation"]!.Value<int>());
        Assert.Equal(3, read.Generation);
        Assert.Equal([0, 2], read.Operands.Select(operand => operand.Generation));
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void AnEmptyNameAndAZeroGenerationAreLeftOut(ExpressionJsonLibrary library)
    {
        var json = library.Converter().WriteObject(new NegateExpression(F));

        Assert.Equal(["type", "operand"], json.Properties().Select(property => property.Name));
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void TheNodeStateIsWrittenUnderItsOwnNames(ExpressionJsonLibrary library)
    {
        var converter = library.Converter();
        var interval = converter.WriteObject(new SupValueOverIntervalExpression(F, new Interval(1, 3, true, false)));
        var cut = converter.WriteObject(new SequenceCutToNeighbourhoodExpression(S, 1, 3));
        var concat = converter.WriteObject(new SequenceConcatExpression(S, T, preserveDelay: true));
        var subtraction = converter.WriteObject(new SubtractionExpression(F, G) { NonNegative = true });
        var placeholder = converter.WriteObject(new CurvePlaceholderExpression("h"));

        Assert.True(JToken.DeepEquals(JToken.Parse(JsonConvert.SerializeObject(new Interval(1, 3, true, false))), interval["interval"]));
        Assert.NotNull(cut["cutStart"]);
        Assert.NotNull(cut["cutEnd"]);
        Assert.True(concat["preserveDelay"]!.Value<bool>());
        Assert.False(concat["preserveShift"]!.Value<bool>());
        Assert.True(subtraction["nonNegative"]!.Value<bool>());
        Assert.Equal("h", placeholder["placeholder"]!.Value<string>());
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void AComputedExpressionIsWrittenAsBeforeComputing(ExpressionJsonLibrary library)
    {
        var converter = library.Converter();
        var expression = new ConvolutionExpression([F, G], "x");
        var before = converter.WriteObject(expression);

        expression.Compute();
        _ = expression.IsSubAdditive;

        Assert.True(JToken.DeepEquals(before, converter.WriteObject(expression)));
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void SettingsAreNotWrittenAndTheReaderGivesItsOwn(ExpressionJsonLibrary library)
    {
        var written = new ExpressionSettings { ComputationSettings = new ComputationSettings { UseParallelism = false } };
        var given = new ExpressionSettings();
        var expression = new AdditionExpression([F, new NegateExpression(G)], "x", written);

        var json = library.Converter().Write(expression);
        var read = (AdditionExpression)library.Converter(settings: given).Read(json);

        Assert.DoesNotContain("settings", json, StringComparison.OrdinalIgnoreCase);
        Assert.Same(given, read.Settings);
        Assert.Same(given, ((CurveExpression)read.Operands.Last()).Settings);
    }

    // A constant 1 from the origin included, declared sub-additive: not sub-additive with $f(0) = 0$.
    private const string NotSubAdditiveCurve =
        """{ "type": "concreteCurve", "value": { "type": "subAdditiveCurve", "baseSequence": { "elements": [ { "type": "point", "time": 0, "value": 1 }, { "type": "segment", "startTime": 0, "endTime": 1, "rightLimitAtStartTime": 1, "slope": 0 } ] }, "pseudoPeriodStart": 0, "pseudoPeriodLength": 1, "pseudoPeriodHeight": 0 } }""";

    [Theory]
    [MemberData(nameof(Libraries))]
    public void ACurveReadAsSubAdditiveIsTested(ExpressionJsonLibrary library)
    {
        Assert.Throws<InvalidOperationException>(() => library.Converter().Read(NotSubAdditiveCurve));
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void TheSubAdditivityTestIsSkippedWhenDisabled(ExpressionJsonLibrary library)
    {
        var read = (ConcreteCurveExpression)library.Converter(testSubAdditivity: false).Read(NotSubAdditiveCurve);

        Assert.IsType<SubAdditiveCurve>(read.Value);
    }

    // As by the converters of Nancy.
    [Theory]
    [MemberData(nameof(Libraries))]
    public void AFieldWrittenTwiceIsReadAsItsLastValue(ExpressionJsonLibrary library)
    {
        var read = (CurvePlaceholderExpression)library.Converter().Read("""{ "type": "curvePlaceholder", "placeholder": "a", "placeholder": "b" }""");

        Assert.Equal("b", read.CurveName);
    }

    public static TheoryData<string> NamesThatLookLikeDates() => new() { "2020-01-01T00:00:00", "2020-01-01T00:00:00Z" };

    // Newtonsoft.Json reads a string that looks like a date as a date, unless told not to.
    [Theory]
    [MemberData(nameof(NamesThatLookLikeDates))]
    public void ANameThatLooksLikeADateIsReadAsWrittenByNewtonsoftJson(string name)
    {
        var converter = new ExpressionNewtonsoftJsonConverter();
        var expression = new NegateExpression(new CurvePlaceholderExpression(name) { Name = name }, name);

        var read = JsonConvert.DeserializeObject<NegateExpression>(JsonConvert.SerializeObject(expression, converter), converter)!;

        Assert.Equal(name, read.Name);
        Assert.Equal(name, read.Operand.Name);
        Assert.Equal(name, ((CurvePlaceholderExpression)read.Operand).CurveName);
    }

    [Fact]
    public void ANameLoadedAsADateIsRejectedByNewtonsoftJson()
    {
        var converter = new ExpressionNewtonsoftJsonConverter();
        var json = JObject.Parse(JsonConvert.SerializeObject(new CurvePlaceholderExpression("p") { Name = "2020-01-01T00:00:00" }, converter));

        Assert.Throws<JsonSerializationException>(() => json.ToObject<IExpression>(JsonSerializer.Create(new JsonSerializerSettings { Converters = [converter] })));
    }

    [Fact]
    public void TheOptionsOfTheCallerDoNotChangeTheDocumentInSystemTextJson()
    {
        var expression = new SubtractionExpression(F, G, "x") { NonNegative = true }.WithGeneration(3);
        var options = new System.Text.Json.JsonSerializerOptions
        {
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.WriteAsString,
            Converters = { new ExpressionSystemJsonConverter() }
        };

        var json = System.Text.Json.JsonSerializer.Serialize<IExpression>(expression, options);

        Assert.True(JToken.DeepEquals(JToken.Parse(expression.ToJson()), JToken.Parse(json)), json);
    }

    private static string[] MalformedJson() =>
    [
        "[1]",
        "3",
        """{ "type": "rationalNumber", "value": null }""",
        """{ "type": "concreteSequence", "value": null }""",
        """{ "type": "convolution", "operands": [ null ] }""",
        """{ "operand": { "type": "rationalNumber", "value": 1 } }""",
        """{ "type": { "a": 1 } }""",
        """{ "type": "curvePlaceholder", "placeholder": "a", "name": { "a": 1 } }""",
        """{ "type": "curvePlaceholder", "placeholder": "a", "name": 5 }""",
        """{ "type": "curvePlaceholder", "placeholder": "a", "generation": "abc" }""",
        """{ "type": "curvePlaceholder", "placeholder": "a", "generation": 1.5 }""",
        """{ "type": "curvePlaceholder", "placeholder": "a", "generation": 99999999999 }""",
        """{ "type": "curvePlaceholder", "placeholder": 3 }""",
        """{ "type": "subtraction", "nonNegative": "yes", "left": { "type": "curvePlaceholder", "placeholder": "a" }, "right": { "type": "curvePlaceholder", "placeholder": "b" } }""",
        """{ "type": "subtraction", "nonNegative": 1, "left": { "type": "curvePlaceholder", "placeholder": "a" }, "right": { "type": "curvePlaceholder", "placeholder": "b" } }""",
        """{ "type": "subtraction", "nonNegative": null, "left": { "type": "curvePlaceholder", "placeholder": "a" }, "right": { "type": "curvePlaceholder", "placeholder": "b" } }""",
        """{ "type": "curveCut", "interval": { "lower": 1, "upper": 3, "isLowerIncluded": true, "isUpperIncluded": true }, "operand": { "type": "curvePlaceholder", "placeholder": "a" } }""",
        """{ "type": "curveCut", "interval": { "type": "point", "lower": 1, "upper": 3, "isLowerIncluded": true, "isUpperIncluded": true }, "operand": { "type": "curvePlaceholder", "placeholder": "a" } }""",
        """{ "type": "curveCut", "interval": { "type": "interval", "lower": 1, "upper": 3, "isLowerIncluded": "true", "isUpperIncluded": true }, "operand": { "type": "curvePlaceholder", "placeholder": "a" } }""",
        """{ "type": "noSuchNode" }""",
        """{ "type": "negate" }""",
        """{ "type": "negate", "operand": { "type": "rationalNumber", "value": 1 } }""",
        """{ "type": "convolution", "operands": { "type": "rationalNumber", "value": 1 } }""",
        """{ "type": "curveCut", "operand": { "type": "curvePlaceholder", "placeholder": "a" } }"""
    ];

    public static TheoryData<ExpressionJsonLibrary, string> MalformedJsonInEachLibrary() => ExpressionJsonLibrary.WithEach(MalformedJson());

    [Theory]
    [MemberData(nameof(MalformedJsonInEachLibrary))]
    public void MalformedJsonIsRejected(ExpressionJsonLibrary library, string json)
    {
        Assert.Throws(library.Exception, () => library.Converter().Read(json));
    }
}
