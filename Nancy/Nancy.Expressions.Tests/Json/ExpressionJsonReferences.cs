using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.Expressions.Json;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.NetworkCalculus;
using Xunit;

namespace Unipi.Nancy.Expressions.Tests.Json;

// With references, a named operand is written as its name and read back from the expressions given by name,
// so the statements of a script are written one at a time, each referring to the named expressions before it.
// Each test holds in every JSON library with an expression converter, unless it names one.
public class ExpressionJsonReferences
{
    private static readonly CurveExpression X = new ConcreteCurveExpression(new RateLatencyServiceCurve(2, 3), "x");

    private static ExpressionJsonConverterUnderTest Writer(ExpressionJsonLibrary library)
        => library.Converter(namedOperandsAsReferences: true);

    public static TheoryData<ExpressionJsonLibrary> Libraries() => ExpressionJsonLibrary.Libraries();

    [Theory]
    [MemberData(nameof(Libraries))]
    public void ANamedOperandIsWrittenAsAReference(ExpressionJsonLibrary library)
    {
        var unnamed = new ConcreteCurveExpression(new ConstantCurve(1), "");
        var json = Writer(library).WriteObject(new ConvolutionExpression([X, unnamed], "y"));

        Assert.Equal("y", json["name"]!.Value<string>());
        Assert.True(JToken.DeepEquals(JObject.Parse("""{ "type": "reference", "name": "x" }"""), json["operands"]![0]));
        Assert.Equal("concreteCurve", json["operands"]![1]!["type"]!.Value<string>());
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void ANamedExpressionIsWrittenWhole(ExpressionJsonLibrary library)
    {
        var json = Writer(library).WriteObject(X);

        Assert.Equal("concreteCurve", json["type"]!.Value<string>());
        Assert.Equal("x", json["name"]!.Value<string>());
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void WithoutReferencesANamedOperandIsWrittenWhole(ExpressionJsonLibrary library)
    {
        var json = library.Converter().WriteObject(new NegateExpression(X));

        Assert.Equal("concreteCurve", json["operand"]!["type"]!.Value<string>());
    }

    /// <summary>
    /// Who keeps the references of a reader up to date.
    /// </summary>
    public enum Keeper
    {
        /// <summary>The caller, through <c>WithReferences</c>.</summary>
        Caller,
        /// <summary>The converter, through <c>WithManagedReferences()</c>.</summary>
        Converter,
        /// <summary>The converter, from the caller's dictionary, through <c>WithManagedReferences(references)</c>.</summary>
        Both
    }

    public static TheoryData<ExpressionJsonLibrary, Keeper> Keepers() => ExpressionJsonLibrary.WithEach(Enum.GetValues<Keeper>());

    [Theory]
    [MemberData(nameof(Keepers))]
    public void AScriptIsReadStatementByStatement(ExpressionJsonLibrary library, Keeper keeper)
    {
        // x := ratency(2, 3); y := x * x; x := y + x
        var x1 = X;
        var y = new ConvolutionExpression([x1, x1], "y");
        var x2 = new AdditionExpression([y, x1], "x");
        var writer = Writer(library);
        var written = new[] { writer.Write(x1), writer.Write(y), writer.Write(x2) };

        var variables = new Dictionary<string, IExpression>();
        var reader = keeper switch
        {
            Keeper.Caller => library.Converter().WithReferences(variables),
            Keeper.Converter => library.Converter().WithManagedReferences(),
            Keeper.Both => library.Converter().WithManagedReferences(variables),
            _ => throw new ArgumentOutOfRangeException(nameof(keeper))
        };
        var read = new List<IExpression>();
        foreach (var statement in written)
        {
            var expression = reader.Read(statement);
            if (keeper == Keeper.Caller)
                variables[expression.Name] = expression;
            read.Add(expression);
        }

        Assert.Equal<IExpression>([x1, y, x2], read);
        var readX2 = (AdditionExpression)read[2];
        Assert.Same(read[1], readX2.Operands.First());
        Assert.Same(read[0], readX2.Operands.Last());
        Assert.Equal(["x", "y"], reader.References!.Keys.Order());
        Assert.Same(read[2], reader.References["x"]);
        Assert.Same(read[1], reader.References["y"]);
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void WithReferencesTheConverterStoresNothing(ExpressionJsonLibrary library)
    {
        var variables = new Dictionary<string, IExpression>();
        var reader = library.Converter().WithReferences(variables);

        reader.Read(Writer(library).Write(X));

        Assert.Empty(variables);
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void AManagingConverterReadsNamesTheCallerAddsBetweenReads(ExpressionJsonLibrary library)
    {
        var variables = new Dictionary<string, IExpression> { ["a"] = X };
        var reader = library.Converter().WithManagedReferences(variables);
        var writer = Writer(library);

        var readB = (NegateExpression)reader.Read(writer.Write(new NegateExpression(new ConcreteCurveExpression(new RateLatencyServiceCurve(2, 3), "a"), "b")));
        var c = new ConcreteCurveExpression(new ConstantCurve(4), "c");
        variables["c"] = c;
        var readD = (AdditionExpression)reader.Read(writer.Write(new AdditionExpression([readB, c], "d")));

        Assert.Same(X, readB.Operand);
        Assert.Same(readB, readD.Operands.First());
        Assert.Same(c, readD.Operands.Last());
        Assert.Equal(["a", "b", "c", "d"], variables.Keys.Order());
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void AManagingConverterStoresOnlyTheExpressionItReturns(ExpressionJsonLibrary library)
    {
        var reader = library.Converter().WithManagedReferences();
        var fullCopy = library.Converter();

        reader.Read(fullCopy.Write(new NegateExpression(X, "y")));
        reader.Read(fullCopy.Write(new NegateExpression(X)));

        Assert.Equal(["y"], reader.References!.Keys);
    }

    public static TheoryData<ExpressionJsonLibrary, string> ReferenceFactories()
        => ExpressionJsonLibrary.WithEach(["WithReferences", "WithManagedReferences()", "WithManagedReferences(references)"]);

    [Theory]
    [MemberData(nameof(ReferenceFactories))]
    public void AConverterWithReferencesKeepsTheSettingsOfTheOneItCopies(ExpressionJsonLibrary library, string factory)
    {
        var settings = new ExpressionSettings();
        var origin = library.Converter(settings: settings, testSubAdditivity: false);
        var references = new Dictionary<string, IExpression>();

        var converter = factory switch
        {
            "WithReferences" => origin.WithReferences(references),
            "WithManagedReferences()" => origin.WithManagedReferences(),
            "WithManagedReferences(references)" => origin.WithManagedReferences(references),
            _ => throw new ArgumentOutOfRangeException(nameof(factory))
        };

        Assert.Same(settings, converter.Settings);
        Assert.False(converter.TestSubAdditivity);
        Assert.True(converter.NamedOperandsAsReferences);
        Assert.Equal(factory != "WithReferences", converter.ManageReferences);
        Assert.False(origin.NamedOperandsAsReferences);
        Assert.Null(origin.References);
    }

    private static readonly (string Json, string[] Names)[] UnresolvedReferenceCases =
    [
        ("""{ "type": "negate", "operand": { "type": "reference", "name": "z" } }""", ["x"]),
        ("""{ "type": "negate", "operand": { "type": "reference" } }""", ["x"]),
        ("""{ "type": "negate", "operand": { "type": "reference", "name": "" } }""", ["x"]),
        ("""{ "type": "negate", "operand": { "type": "reference", "name": 5 } }""", ["5"]),
        ("""{ "type": "negate", "operand": { "type": "reference", "name": "n" } }""", ["n"])
    ];

    public static TheoryData<ExpressionJsonLibrary, string, string[]> UnresolvedReferences()
    {
        var data = new TheoryData<ExpressionJsonLibrary, string, string[]>();
        foreach (var library in ExpressionJsonLibrary.All)
        foreach (var (json, names) in UnresolvedReferenceCases)
            data.Add(library, json, names);
        return data;
    }

    [Theory]
    [MemberData(nameof(UnresolvedReferences))]
    public void AReferenceThatDoesNotResolveToAnOperandIsRejected(ExpressionJsonLibrary library, string json, string[] names)
    {
        var references = new Dictionary<string, IExpression>();
        foreach (var name in names)
            references[name] = name == "n" ? new RationalNumberExpression(1, "n") : X;
        var reader = library.Converter().WithReferences(references);

        Assert.Throws(library.Exception, () => reader.Read(json));
    }

    [Theory]
    [MemberData(nameof(Libraries))]
    public void AReferenceWithoutReferencesIsRejected(ExpressionJsonLibrary library)
    {
        var json = Writer(library).Write(new NegateExpression(X));

        Assert.Throws(library.Exception, () => library.Converter().Read(json));
    }

    // Newtonsoft.Json reads a string that looks like a date as a date, unless told not to.
    [Fact]
    public void AReferenceToANameThatLooksLikeADateResolvesInNewtonsoftJson()
    {
        const string name = "2020-01-01T00:00:00";
        var writer = new ExpressionNewtonsoftJsonConverter { NamedOperandsAsReferences = true };
        var text = JsonConvert.SerializeObject(new NegateExpression(new ConcreteCurveExpression(new RateLatencyServiceCurve(2, 3), name)), writer);
        var reader = new ExpressionNewtonsoftJsonConverter().WithReferences(new Dictionary<string, IExpression> { [name] = X });

        var read = JsonConvert.DeserializeObject<NegateExpression>(text, reader)!;

        Assert.Same(X, read.Operand);
    }
}
