using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using System.Text.Json;
using Unipi.Nancy.Expressions.Json;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.MinPlusAlgebra;
using Unipi.Nancy.NetworkCalculus;
using Xunit;

namespace Unipi.Nancy.Expressions.Tests.Json;

// Every JSON library with an expression converter writes the same document for an expression, and reads the documents of the others.
public class ExpressionJsonLibraries
{
    private static readonly CurveExpression X = new ConcreteCurveExpression(new RateLatencyServiceCurve(2, 3), "x");

    /// <summary>
    /// One expression of each node type, and expressions with a generation, a generic curve and a sequence of every element kind.
    /// </summary>
    private static IEnumerable<IExpression> Expressions()
        => ExpressionJsonRoundTrip.OneOfEachType()
            .Concat([
                new ConvolutionExpression([X, X.WithGeneration(2)], "y").WithGeneration(3),
                new ConcreteCurveExpression(new Curve(new Sequence([Point.Origin(), new Segment(0, 2, 1, 1)]), 0, 2, 3), "c"),
                new ConcreteSequenceExpression(new Sequence([new Point(1, 2), new Segment(1, 3, 2, -1), new Point(3, 0)]), "s")
            ]);

    public static TheoryData<IExpression> ExpressionsToCompare() => new(Expressions());

    [Theory]
    [MemberData(nameof(ExpressionsToCompare))]
    public void SystemTextJsonUsesTheExpressionFormatByDefault(IExpression expression)
    {
        var document = JToken.Parse(expression.ToJson());
        var type = expression.GetType();
        var declarations = type.GetInterfaces()
            .Where(i => i.IsPublic && typeof(IExpression).IsAssignableFrom(i))
            .ToList();
        for (var declared = type; declared != null && typeof(IExpression).IsAssignableFrom(declared); declared = declared.BaseType)
            declarations.Add(declared);

        foreach (var declared in declarations)
        {
            var json = JsonSerializer.Serialize(expression, declared);
            Assert.True(JToken.DeepEquals(document, JToken.Parse(json)));
            Assert.Equal(expression, JsonSerializer.Deserialize(json, declared));
        }
    }

    [Fact]
    public void SystemTextJsonUsesTheConfiguredConverterForCollectionElements()
    {
        IExpression[] expressions = [new NegateExpression(X)];
        var json = JsonSerializer.Serialize(expressions);
        Assert.Equal(expressions, JsonSerializer.Deserialize<IExpression[]>(json));
        var lookup = new Dictionary<string, IExpression> { [X.Name] = X };
        var options = new JsonSerializerOptions
        {
            Converters = { new ExpressionSystemJsonConverter().WithReferences(lookup) }
        };
        var references = JsonSerializer.Serialize(expressions, options);
        Assert.Equal("reference", (string)JArray.Parse(references)[0]["operand"]?["type"]);
        var read = JsonSerializer.Deserialize<IExpression[]>(references, options);
        Assert.Same(X, Assert.IsType<NegateExpression>(Assert.Single(read!)).Operand);
    }

    [Theory]
    [MemberData(nameof(ExpressionsToCompare))]
    public void EveryLibraryWritesTheSameDocument(IExpression expression)
    {
        foreach (var namedOperandsAsReferences in new[] { false, true })
        {
            var documents = ExpressionJsonLibrary.All
                .Select(library => library.Converter(namedOperandsAsReferences: namedOperandsAsReferences).WriteObject(expression))
                .ToList();

            foreach (var document in documents.Skip(1))
                Assert.True(JToken.DeepEquals(documents[0], document), $"{documents[0]}\nand\n{document}");
        }
    }

    [Theory]
    [MemberData(nameof(ExpressionsToCompare))]
    public void EveryLibraryReadsTheDocumentsOfTheOthers(IExpression expression)
    {
        foreach (var writer in ExpressionJsonLibrary.All)
        foreach (var reader in ExpressionJsonLibrary.All.Where(reader => reader != writer))
        {
            var read = reader.Converter().Read(writer.Converter().Write(expression));

            Assert.Equal(expression, read);
            Assert.Equal(expression.Name, read.Name);
            Assert.Equal(expression.Generation, read.Generation);
        }
    }
}
