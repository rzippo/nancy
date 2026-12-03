using System.IO;
using System.Text.Json;
using Newtonsoft.Json;
using Unipi.Nancy.Expressions.Json;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.Numerics;
using Xunit;
using SystemJson = System.Text.Json.JsonSerializer;

namespace Unipi.Nancy.Expressions.Tests.Json;

public class ExpressionJsonDepth
{
    private static RationalExpression NestedSum(int levels)
    {
        RationalExpression tree = new RationalNumberExpression(new Rational(1, 2), "x");
        for (int i = 0; i < levels; i++)
            tree = new RationalAdditionExpression([tree]);
        return tree;
    }

    [Theory]
    [InlineData(32, 4, 48)]
    [InlineData(160, 48, 128)]
    public void ConfiguredLimitsAdmitShallowTreesAndRejectDeepTrees(int limit, int shallowLevels, int deepLevels)
    {
        IExpression[] shallow = [NestedSum(shallowLevels)];
        IExpression[] deep = [NestedSum(deepLevels)];
        var system = new JsonSerializerOptions { MaxDepth = limit };
        var newtonsoft = new JsonSerializerSettings { MaxDepth = limit, Converters = { new ExpressionNewtonsoftJsonConverter() } };
        string shallowJson = SystemJson.Serialize(shallow, system);
        Assert.Equal(shallow, JsonConvert.DeserializeObject<IExpression[]>(shallowJson, newtonsoft));
        Assert.Equal(shallow, SystemJson.Deserialize<IExpression[]>(JsonConvert.SerializeObject(shallow, newtonsoft), system));

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
            SystemJson.Serialize(writer, shallow, system);
        Assert.Equal(shallow, SystemJson.Deserialize<IExpression[]>(buffer.ToArray(), system));

        Assert.ThrowsAny<Newtonsoft.Json.JsonException>(() => JsonConvert.SerializeObject(deep, newtonsoft));
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => SystemJson.Serialize(deep, system));
        using var deepWriter = new Utf8JsonWriter(Stream.Null);
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => SystemJson.Serialize(deepWriter, deep, system));

        string deepJson = SystemJson.Serialize(deep, new JsonSerializerOptions { MaxDepth = 512 });
        Assert.ThrowsAny<Newtonsoft.Json.JsonException>(() => JsonConvert.DeserializeObject<IExpression[]>(deepJson, newtonsoft));
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => SystemJson.Deserialize<IExpression[]>(deepJson, system));
    }

    [Fact]
    public void TheDefaultShortcutsAndSystemTextJsonAdmitShallowTreesAndRejectDeepTrees()
    {
        var shallow = NestedSum(8);
        Assert.Equal(shallow, RationalExpression.FromJson(SystemJson.Serialize(shallow)));
        Assert.Equal(shallow, SystemJson.Deserialize<RationalExpression>(shallow.ToJson()));

        var deep = NestedSum(64);
        Assert.ThrowsAny<Newtonsoft.Json.JsonException>(() => deep.ToJson());
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => SystemJson.Serialize(deep));
        var json = SystemJson.Serialize(deep, new JsonSerializerOptions { MaxDepth = 256 });
        Assert.ThrowsAny<Newtonsoft.Json.JsonException>(() => RationalExpression.FromJson(json));
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => SystemJson.Deserialize<RationalExpression>(json));
    }

    [Fact]
    public void NewtonsoftJsonAcceptsDeepTreesWithAnExplicitlyUnlimitedDepth()
    {
        var expression = NestedSum(64);
        var settings = new JsonSerializerSettings { MaxDepth = null, Converters = { new ExpressionNewtonsoftJsonConverter() } };
        var json = JsonConvert.SerializeObject(expression, settings);
        Assert.Equal(expression, JsonConvert.DeserializeObject<IExpression>(json, settings));
    }
}
