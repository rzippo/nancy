using System.Diagnostics;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.Expressions.Json;

/// <summary>
/// Reads the fields of the JSON object of one node, in the terms of one JSON library.
/// </summary>
internal interface INodeReader
{
    /// <summary>The <c>name</c> of the node, or the empty string if it has none.</summary>
    string Name { get; }

    /// <summary>The settings given to the node.</summary>
    ExpressionSettings? Settings { get; }

    /// <summary>Reads the <c>operand</c> of a unary node.</summary>
    T Operand<T>() where T : IExpression;

    /// <summary>Reads the <c>left</c> operand of a binary node.</summary>
    T Left<T>() where T : IExpression;

    /// <summary>Reads the <c>right</c> operand of a binary node.</summary>
    T Right<T>() where T : IExpression;

    /// <summary>Reads the <c>operands</c> of an n-ary node.</summary>
    IReadOnlyCollection<T> Operands<T>() where T : IExpression;

    /// <summary>Reads a field that holds a string.</summary>
    string String(string field);

    /// <summary>Reads a field that holds a boolean.</summary>
    bool Boolean(string field);

    /// <summary>Reads a field that holds a value of Nancy, through the converters of Nancy.</summary>
    T Value<T>(string field);
}

/// <summary>
/// Writes the state of one node into its JSON object, in the terms of one JSON library.
/// </summary>
internal interface INodeStateWriter
{
    /// <summary>Writes a field that holds a string.</summary>
    void String(string field, string value);

    /// <summary>Writes a field that holds a boolean.</summary>
    void Boolean(string field, bool value);

    /// <summary>Writes a field that holds a value of Nancy, as its declared type <typeparamref name="T"/>, through the converters of Nancy.</summary>
    void Value<T>(string field, T value) where T : notnull;
}

/// <summary>
/// The JSON type of each expression node: its <c>type</c> code, how it is read, and the state it has beyond its operands.
/// Both converters, <see cref="ExpressionNewtonsoftJsonConverter"/> and <see cref="ExpressionSystemJsonConverter"/>, write and read through it.
/// </summary>
/// <remarks>
/// The codes are written out rather than derived from the class names, so that renaming a class does not change the format.
/// </remarks>
internal static class ExpressionJsonTypes
{
    internal const int DefaultMaxDepth = 64;

    internal const string TypeName = "type";
    internal const string NameName = "name";
    internal const string GenerationName = "generation";
    internal const string ValueName = "value";
    internal const string OperandName = "operand";
    internal const string LeftName = "left";
    internal const string RightName = "right";
    internal const string OperandsName = "operands";
    internal const string ReferenceType = "reference";

    internal const string PlaceholderName = "placeholder";
    internal const string NonNegativeName = "nonNegative";
    internal const string OriginValueName = "originValue";
    internal const string IntervalName = "interval";
    internal const string CutStartName = "cutStart";
    internal const string CutEndName = "cutEnd";
    internal const string PreserveDelayName = "preserveDelay";
    internal const string PreserveShiftName = "preserveShift";

    /// <summary>
    /// Restores the generation of a newly read node.
    /// </summary>
    internal static IExpression RestoreGeneration(IExpression expression, int generation)
    {
        if (generation == 0)
            return expression;

        return expression switch
        {
            CurveExpression curve => curve with { Generation = generation },
            RationalExpression rational => rational with { Generation = generation },
            SequenceExpression sequence => sequence with { Generation = generation },
            _ => throw new UnreachableException()
        };
    }

    /// <summary>
    /// The JSON type of one node class.
    /// </summary>
    /// <param name="Type">The node class.</param>
    /// <param name="Code">The <c>type</c> written for it.</param>
    /// <param name="Read">Builds the node from its JSON object.</param>
    /// <param name="WriteState">Writes the state the node has beyond its name, generation and operands, if any: a leaf's value, or a parameter of its operation.</param>
    internal sealed record NodeType(Type Type, string Code, Func<INodeReader, IExpression> Read, Action<IExpression, INodeStateWriter>? WriteState);

    private static NodeType Entry<T>(string code, Func<INodeReader, T> read, Action<T, INodeStateWriter>? writeState = null)
        where T : IExpression
        => new(typeof(T), code, n => read(n),
            writeState == null ? null : (expression, writer) => writeState((T)expression, writer));

    private static readonly NodeType[] Entries =
    [
        Entry<AdditionExpression>("addition", n => new AdditionExpression(n.Operands<IGenericExpression<Curve>>(), n.Name, n.Settings)),
        Entry<CeilExpression>("ceil", n => new CeilExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<CompositionExpression>("composition", n => new CompositionExpression(n.Left<CurveExpression>(), n.Right<CurveExpression>(), n.Name, n.Settings)),
        Entry<ConcreteCurveExpression>("concreteCurve", n => new ConcreteCurveExpression(n.Value<Curve>(ValueName), n.Name, n.Settings),
            (node, w) => w.Value(ValueName, node.Value)),
        Entry<ConvolutionExpression>("convolution", n => new ConvolutionExpression(n.Operands<IGenericExpression<Curve>>(), n.Name, n.Settings)),
        Entry<CurvePlaceholderExpression>("curvePlaceholder", n => new CurvePlaceholderExpression(n.String(PlaceholderName), n.Settings) { Name = n.Name },
            (node, w) => w.String(PlaceholderName, node.CurveName)),
        Entry<DeconvolutionExpression>("deconvolution", n => new DeconvolutionExpression(n.Left<CurveExpression>(), n.Right<CurveExpression>(), n.Name, n.Settings)),
        Entry<DelayByExpression>("delayBy", n => new DelayByExpression(n.Left<CurveExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<FloorExpression>("floor", n => new FloorExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<ForwardByExpression>("forwardBy", n => new ForwardByExpression(n.Left<CurveExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<HorizontalShiftExpression>("horizontalShift", n => new HorizontalShiftExpression(n.Left<CurveExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<LowerPseudoInverseExpression>("lowerPseudoInverse", n => new LowerPseudoInverseExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<MaximumExpression>("maximum", n => new MaximumExpression(n.Operands<IGenericExpression<Curve>>(), n.Name, n.Settings)),
        Entry<MaxPlusConvolutionExpression>("maxPlusConvolution", n => new MaxPlusConvolutionExpression(n.Operands<IGenericExpression<Curve>>(), n.Name, n.Settings)),
        Entry<MaxPlusDeconvolutionExpression>("maxPlusDeconvolution", n => new MaxPlusDeconvolutionExpression(n.Left<CurveExpression>(), n.Right<CurveExpression>(), n.Name, n.Settings)),
        Entry<MinimumExpression>("minimum", n => new MinimumExpression(n.Operands<IGenericExpression<Curve>>(), n.Name, n.Settings)),
        Entry<NegateExpression>("negate", n => new NegateExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<ScaleExpression>("scale", n => new ScaleExpression(n.Left<CurveExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<SubAdditiveClosureExpression>("subAdditiveClosure", n => new SubAdditiveClosureExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<SubtractionExpression>("subtraction", n => new SubtractionExpression(n.Left<CurveExpression>(), n.Right<CurveExpression>(), n.Name, n.Settings) { NonNegative = n.Boolean(NonNegativeName) },
            (node, w) => w.Boolean(NonNegativeName, node.NonNegative)),
        Entry<SuperAdditiveClosureExpression>("superAdditiveClosure", n => new SuperAdditiveClosureExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<ToLeftContinuousExpression>("toLeftContinuous", n => new ToLeftContinuousExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<ToLowerNonDecreasingExpression>("toLowerNonDecreasing", n => new ToLowerNonDecreasingExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<ToLowerNonIncreasingExpression>("toLowerNonIncreasing", n => new ToLowerNonIncreasingExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<ToNonNegativeExpression>("toNonNegative", n => new ToNonNegativeExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<ToRightContinuousExpression>("toRightContinuous", n => new ToRightContinuousExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<ToUpperNonDecreasingExpression>("toUpperNonDecreasing", n => new ToUpperNonDecreasingExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<ToUpperNonIncreasingExpression>("toUpperNonIncreasing", n => new ToUpperNonIncreasingExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<UpperPseudoInverseExpression>("upperPseudoInverse", n => new UpperPseudoInverseExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<VerticalShiftExpression>("verticalShift", n => new VerticalShiftExpression(n.Left<CurveExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<WithOriginAtExpression>("withOriginAt", n => new WithOriginAtExpression(n.Operand<CurveExpression>(), n.Value<Rational>(OriginValueName), n.Name, n.Settings),
            (node, w) => w.Value(OriginValueName, node.OriginValue)),
        Entry<WithZeroOriginExpression>("withZeroOrigin", n => new WithZeroOriginExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<HorizontalDeviationExpression>("horizontalDeviation", n => new HorizontalDeviationExpression(n.Left<CurveExpression>(), n.Right<CurveExpression>(), n.Name, n.Settings)),
        Entry<InfArgExpression>("infArg", n => new InfArgExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<InfArgOverIntervalExpression>("infArgOverInterval", n => new InfArgOverIntervalExpression(n.Operand<CurveExpression>(), n.Value<Interval>(IntervalName), n.Name, n.Settings),
            (node, w) => w.Value(IntervalName, node.Interval)),
        Entry<InfValueExpression>("infValue", n => new InfValueExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<InfValueOverIntervalExpression>("infValueOverInterval", n => new InfValueOverIntervalExpression(n.Operand<CurveExpression>(), n.Value<Interval>(IntervalName), n.Name, n.Settings),
            (node, w) => w.Value(IntervalName, node.Interval)),
        Entry<InvertRationalExpression>("invertRational", n => new InvertRationalExpression(n.Operand<RationalExpression>(), n.Name, n.Settings)),
        Entry<LeftLimitAtExpression>("leftLimitAt", n => new LeftLimitAtExpression(n.Left<CurveExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<MaxArgExpression>("maxArg", n => new MaxArgExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<MaxArgOverIntervalExpression>("maxArgOverInterval", n => new MaxArgOverIntervalExpression(n.Operand<CurveExpression>(), n.Value<Interval>(IntervalName), n.Name, n.Settings),
            (node, w) => w.Value(IntervalName, node.Interval)),
        Entry<MaxValueExpression>("maxValue", n => new MaxValueExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<MaxValueOverIntervalExpression>("maxValueOverInterval", n => new MaxValueOverIntervalExpression(n.Operand<CurveExpression>(), n.Value<Interval>(IntervalName), n.Name, n.Settings),
            (node, w) => w.Value(IntervalName, node.Interval)),
        Entry<MinArgExpression>("minArg", n => new MinArgExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<MinArgOverIntervalExpression>("minArgOverInterval", n => new MinArgOverIntervalExpression(n.Operand<CurveExpression>(), n.Value<Interval>(IntervalName), n.Name, n.Settings),
            (node, w) => w.Value(IntervalName, node.Interval)),
        Entry<MinValueExpression>("minValue", n => new MinValueExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<MinValueOverIntervalExpression>("minValueOverInterval", n => new MinValueOverIntervalExpression(n.Operand<CurveExpression>(), n.Value<Interval>(IntervalName), n.Name, n.Settings),
            (node, w) => w.Value(IntervalName, node.Interval)),
        Entry<NegateRationalExpression>("negateRational", n => new NegateRationalExpression(n.Operand<RationalExpression>(), n.Name, n.Settings)),
        Entry<RationalAbsoluteValueExpression>("rationalAbsoluteValue", n => new RationalAbsoluteValueExpression(n.Operand<RationalExpression>(), n.Name, n.Settings)),
        Entry<RationalAdditionExpression>("rationalAddition", n => new RationalAdditionExpression(n.Operands<IGenericExpression<Rational>>(), n.Name, n.Settings)),
        Entry<RationalCeilExpression>("rationalCeil", n => new RationalCeilExpression(n.Operand<RationalExpression>(), n.Name, n.Settings)),
        Entry<RationalDivisionExpression>("rationalDivision", n => new RationalDivisionExpression(n.Left<RationalExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<RationalFloorExpression>("rationalFloor", n => new RationalFloorExpression(n.Operand<RationalExpression>(), n.Name, n.Settings)),
        Entry<RationalGreatestCommonDivisorExpression>("rationalGreatestCommonDivisor", n => new RationalGreatestCommonDivisorExpression(n.Operands<IGenericExpression<Rational>>(), n.Name, n.Settings)),
        Entry<RationalLeastCommonMultipleExpression>("rationalLeastCommonMultiple", n => new RationalLeastCommonMultipleExpression(n.Operands<IGenericExpression<Rational>>(), n.Name, n.Settings)),
        Entry<RationalMaximumExpression>("rationalMaximum", n => new RationalMaximumExpression(n.Operands<IGenericExpression<Rational>>(), n.Name, n.Settings)),
        Entry<RationalMinimumExpression>("rationalMinimum", n => new RationalMinimumExpression(n.Operands<IGenericExpression<Rational>>(), n.Name, n.Settings)),
        Entry<RationalModuloExpression>("rationalModulo", n => new RationalModuloExpression(n.Left<RationalExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<RationalNumberExpression>("rationalNumber", n => new RationalNumberExpression(n.Value<Rational>(ValueName), n.Name, n.Settings),
            (node, w) => w.Value(ValueName, node.Value)),
        Entry<RationalPlaceholderExpression>("rationalPlaceholder", n => new RationalPlaceholderExpression(n.String(PlaceholderName), n.Settings) { Name = n.Name },
            (node, w) => w.String(PlaceholderName, node.RationalName)),
        Entry<RationalPowerExpression>("rationalPower", n => new RationalPowerExpression(n.Left<RationalExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<RationalProductExpression>("rationalProduct", n => new RationalProductExpression(n.Operands<IGenericExpression<Rational>>(), n.Name, n.Settings)),
        Entry<RationalSubtractionExpression>("rationalSubtraction", n => new RationalSubtractionExpression(n.Left<RationalExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<RightLimitAtExpression>("rightLimitAt", n => new RightLimitAtExpression(n.Left<CurveExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<SequenceHorizontalDeviationExpression>("sequenceHorizontalDeviation", n => new SequenceHorizontalDeviationExpression(n.Left<SequenceExpression>(), n.Right<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceInfArgExpression>("sequenceInfArg", n => new SequenceInfArgExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceInfValueExpression>("sequenceInfValue", n => new SequenceInfValueExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceLeftLimitAtExpression>("sequenceLeftLimitAt", n => new SequenceLeftLimitAtExpression(n.Left<SequenceExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<SequenceMaxArgExpression>("sequenceMaxArg", n => new SequenceMaxArgExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceMaxValueExpression>("sequenceMaxValue", n => new SequenceMaxValueExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceMinArgExpression>("sequenceMinArg", n => new SequenceMinArgExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceMinValueExpression>("sequenceMinValue", n => new SequenceMinValueExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceRightLimitAtExpression>("sequenceRightLimitAt", n => new SequenceRightLimitAtExpression(n.Left<SequenceExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<SequenceSupArgExpression>("sequenceSupArg", n => new SequenceSupArgExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceSupValueExpression>("sequenceSupValue", n => new SequenceSupValueExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceValueAtExpression>("sequenceValueAt", n => new SequenceValueAtExpression(n.Left<SequenceExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<SequenceVerticalDeviationExpression>("sequenceVerticalDeviation", n => new SequenceVerticalDeviationExpression(n.Left<SequenceExpression>(), n.Right<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SupArgExpression>("supArg", n => new SupArgExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<SupArgOverIntervalExpression>("supArgOverInterval", n => new SupArgOverIntervalExpression(n.Operand<CurveExpression>(), n.Value<Interval>(IntervalName), n.Name, n.Settings),
            (node, w) => w.Value(IntervalName, node.Interval)),
        Entry<SupValueExpression>("supValue", n => new SupValueExpression(n.Operand<CurveExpression>(), n.Name, n.Settings)),
        Entry<SupValueOverIntervalExpression>("supValueOverInterval", n => new SupValueOverIntervalExpression(n.Operand<CurveExpression>(), n.Value<Interval>(IntervalName), n.Name, n.Settings),
            (node, w) => w.Value(IntervalName, node.Interval)),
        Entry<ValueAtExpression>("valueAt", n => new ValueAtExpression(n.Left<CurveExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<VerticalDeviationExpression>("verticalDeviation", n => new VerticalDeviationExpression(n.Left<CurveExpression>(), n.Right<CurveExpression>(), n.Name, n.Settings)),
        Entry<ZDeviationExpression>("zDeviation", n => new ZDeviationExpression(n.Left<CurveExpression>(), n.Right<CurveExpression>(), n.Name, n.Settings)),
        Entry<ConcreteSequenceExpression>("concreteSequence", n => new ConcreteSequenceExpression(n.Value<Sequence>(ValueName), n.Name, n.Settings),
            (node, w) => w.Value(ValueName, node.Value)),
        Entry<CurveCutExpression>("curveCut", n => new CurveCutExpression(n.Operand<CurveExpression>(), n.Value<Interval>(IntervalName), n.Name, n.Settings),
            (node, w) => w.Value(IntervalName, node.Interval)),
        Entry<CurveCutToNeighbourhoodExpression>("curveCutToNeighbourhood", n => new CurveCutToNeighbourhoodExpression(n.Operand<CurveExpression>(), n.Value<Rational>(CutStartName), n.Value<Rational>(CutEndName), n.Name, n.Settings),
            (node, w) => { w.Value(CutStartName, node.CutStart); w.Value(CutEndName, node.CutEnd); }),
        Entry<SequenceAdditionExpression>("sequenceAddition", n => new SequenceAdditionExpression(n.Operands<IGenericExpression<Sequence>>(), n.Name, n.Settings)),
        Entry<SequenceCeilExpression>("sequenceCeil", n => new SequenceCeilExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceCompositionExpression>("sequenceComposition", n => new SequenceCompositionExpression(n.Left<SequenceExpression>(), n.Right<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceConcatExpression>("sequenceConcat", n => new SequenceConcatExpression(n.Left<SequenceExpression>(), n.Right<SequenceExpression>(), n.Boolean(PreserveDelayName), n.Boolean(PreserveShiftName), n.Name, n.Settings),
            (node, w) => { w.Boolean(PreserveDelayName, node.PreserveDelay); w.Boolean(PreserveShiftName, node.PreserveShift); }),
        Entry<SequenceConvolutionExpression>("sequenceConvolution", n => new SequenceConvolutionExpression(n.Operands<IGenericExpression<Sequence>>(), n.Name, n.Settings)),
        Entry<SequenceCutExpression>("sequenceCut", n => new SequenceCutExpression(n.Operand<SequenceExpression>(), n.Value<Interval>(IntervalName), n.Name, n.Settings),
            (node, w) => w.Value(IntervalName, node.Interval)),
        Entry<SequenceCutToNeighbourhoodExpression>("sequenceCutToNeighbourhood", n => new SequenceCutToNeighbourhoodExpression(n.Operand<SequenceExpression>(), n.Value<Rational>(CutStartName), n.Value<Rational>(CutEndName), n.Name, n.Settings),
            (node, w) => { w.Value(CutStartName, node.CutStart); w.Value(CutEndName, node.CutEnd); }),
        Entry<SequenceDeconvolutionExpression>("sequenceDeconvolution", n => new SequenceDeconvolutionExpression(n.Left<SequenceExpression>(), n.Right<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceDelayExpression>("sequenceDelay", n => new SequenceDelayExpression(n.Left<SequenceExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<SequenceFloorExpression>("sequenceFloor", n => new SequenceFloorExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceForwardExpression>("sequenceForward", n => new SequenceForwardExpression(n.Left<SequenceExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<SequenceHorizontalShiftExpression>("sequenceHorizontalShift", n => new SequenceHorizontalShiftExpression(n.Left<SequenceExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<SequenceLowerPseudoInverseExpression>("sequenceLowerPseudoInverse", n => new SequenceLowerPseudoInverseExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceMaximumExpression>("sequenceMaximum", n => new SequenceMaximumExpression(n.Operands<IGenericExpression<Sequence>>(), n.Name, n.Settings)),
        Entry<SequenceMaxPlusConvolutionExpression>("sequenceMaxPlusConvolution", n => new SequenceMaxPlusConvolutionExpression(n.Operands<IGenericExpression<Sequence>>(), n.Name, n.Settings)),
        Entry<SequenceMaxPlusDeconvolutionExpression>("sequenceMaxPlusDeconvolution", n => new SequenceMaxPlusDeconvolutionExpression(n.Left<SequenceExpression>(), n.Right<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceMinimumExpression>("sequenceMinimum", n => new SequenceMinimumExpression(n.Operands<IGenericExpression<Sequence>>(), n.Name, n.Settings)),
        Entry<SequenceNegateExpression>("sequenceNegate", n => new SequenceNegateExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequencePlaceholderExpression>("sequencePlaceholder", n => new SequencePlaceholderExpression(n.String(PlaceholderName), n.Settings) { Name = n.Name },
            (node, w) => w.String(PlaceholderName, node.SequenceName)),
        Entry<SequenceScaleExpression>("sequenceScale", n => new SequenceScaleExpression(n.Left<SequenceExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings)),
        Entry<SequenceSubtractionExpression>("sequenceSubtraction", n => new SequenceSubtractionExpression(n.Left<SequenceExpression>(), n.Right<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceToLeftContinuousExpression>("sequenceToLeftContinuous", n => new SequenceToLeftContinuousExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceToNonNegativeExpression>("sequenceToNonNegative", n => new SequenceToNonNegativeExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceToRightContinuousExpression>("sequenceToRightContinuous", n => new SequenceToRightContinuousExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceUpperPseudoInverseExpression>("sequenceUpperPseudoInverse", n => new SequenceUpperPseudoInverseExpression(n.Operand<SequenceExpression>(), n.Name, n.Settings)),
        Entry<SequenceVerticalShiftExpression>("sequenceVerticalShift", n => new SequenceVerticalShiftExpression(n.Left<SequenceExpression>(), n.Right<RationalExpression>(), n.Name, n.Settings))
    ];

    internal static readonly IReadOnlyDictionary<Type, NodeType> ByType = Entries.ToDictionary(entry => entry.Type);

    internal static readonly IReadOnlyDictionary<string, NodeType> ByCode = Entries.ToDictionary(entry => entry.Code);
}
