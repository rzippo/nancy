using System.Globalization;
using System.Numerics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.NetworkCalculus.Json;
using static Unipi.Nancy.Expressions.Json.ExpressionJsonTypes;

namespace Unipi.Nancy.Expressions.Json;

/// <summary>
/// Newtonsoft.Json converter for expressions, which writes an expression as the tree of its nodes.
/// </summary>
/// <remarks>
/// Each node is written as an object with its <c>type</c>, its <c>name</c> when it has one, its <c>generation</c> when it is not 0,
/// its operands as <c>operand</c>, <c>left</c> and <c>right</c>, or <c>operands</c>, and any state the node has beyond its operands.
/// A concrete curve, sequence or number is written as its <c>value</c>, and an interval as its <c>interval</c>, through the converters of Nancy.
/// Computed values, known properties and <see cref="ExpressionSettings"/> are not written:
/// they are caches and runtime configuration, not part of the expression.
/// Every expression read is given <see cref="Settings"/>.
/// <see cref="IExpression.ToJson"/> and the <c>FromJson</c> methods of <see cref="CurveExpression"/>, <see cref="RationalExpression"/> and <see cref="SequenceExpression"/> use this converter with its defaults.
/// <para>
/// The expression shortcuts use the depth in <see cref="JsonConvert.DefaultSettings"/>, normally 64 nested objects and arrays.
/// When registering this converter directly, set <see cref="JsonSerializerSettings.MaxDepth"/> to a positive value to bound both reads and writes.
/// An explicit null allows unlimited depth. If the setting is omitted, Json.NET gives the converter a null write limit and the reader its usual depth limit.
/// The writer counts from the expression root, and the reader counts from the document root.
/// </para>
/// </remarks>
public class ExpressionNewtonsoftJsonConverter : JsonConverter
{
    /// <summary>
    /// The settings given to every expression read.
    /// </summary>
    public ExpressionSettings? Settings { get; init; }

    /// <summary>
    /// Whether a concrete curve read as <see cref="NetworkCalculus.SubAdditiveCurve"/> is tested to be sub-additive with $f(0) = 0$; true by default.
    /// </summary>
    /// <remarks>
    /// The test costs a convolution of the curve with itself.
    /// Skip it only for documents known to hold such curves: the optimizations of <see cref="NetworkCalculus.SubAdditiveCurve"/> rely on it, and give wrong results for any other curve.
    /// </remarks>
    public bool TestSubAdditivity { get; init; } = true;

    private static readonly JsonSerializer ValueSerializer = JsonSerializer.Create(new JsonSerializerSettings
    {
        Converters = [new GenericCurveNewtonsoftJsonConverter()]
    });

    private static readonly JsonSerializer ValueSerializerWithoutSubAdditivityTest = JsonSerializer.Create(new JsonSerializerSettings
    {
        Converters = [new GenericCurveNewtonsoftJsonConverter(testSubAdditivity: false)]
    });

    internal static string ToJson(IExpression expression)
    {
        var settings = JsonConvert.DefaultSettings?.Invoke() ?? new JsonSerializerSettings();
        var serializer = JsonSerializer.Create(settings);
        // The settings retain the default depth of 64 and an explicitly unlimited depth as distinct values.
        serializer.MaxDepth = settings.MaxDepth;
        serializer.Converters.Insert(0, new ExpressionNewtonsoftJsonConverter());
        using var text = new StringWriter(CultureInfo.InvariantCulture);
        serializer.Serialize(text, expression);
        return text.ToString();
    }

    /// <inheritdoc />
    public override bool CanConvert(Type objectType)
        => typeof(IExpression).IsAssignableFrom(objectType);

    /// <inheritdoc />
    public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer)
    {
        if (value is not IExpression expression)
            throw new ArgumentException($"Expected an expression, got {value?.GetType().Name ?? "null"}.", nameof(value));
        Write(expression, serializer.MaxDepth).WriteTo(writer);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The object is loaded without parsing dates, so that a name that looks like a date is read as it was written;
    /// a name already loaded as a date, as by <see cref="JObject.Parse(string)"/>, is rejected.
    /// Of a field written twice in an object, the last is read, as by the converters of Nancy.
    /// </remarks>
    /// <exception cref="JsonSerializationException">
    /// The document is not an expression this converter writes, or not one of <paramref name="objectType"/>: a field is missing or of the wrong kind, a type is unknown, or an operand computes the wrong type.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <see cref="TestSubAdditivity"/> is true, and a concrete curve read as <see cref="NetworkCalculus.SubAdditiveCurve"/> is not sub-additive with $f(0) = 0$.
    /// </exception>
    public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null)
            return null;

        var dateParseHandling = reader.DateParseHandling;
        reader.DateParseHandling = DateParseHandling.None;
        JToken token;
        try
        {
            token = JToken.Load(reader);
        }
        finally
        {
            reader.DateParseHandling = dateParseHandling;
        }

        if (token is not JObject json)
            throw new JsonSerializationException(ExpressionJsonMessages.NotAnObject);
        var expression = Read(json);
        if (!objectType.IsInstanceOfType(expression))
            throw new JsonSerializationException(ExpressionJsonMessages.Expected(objectType, expression));
        return expression;
    }

    /// <summary>
    /// Writes <paramref name="expression"/> as the tree of its nodes.
    /// </summary>
    /// <param name="expression">The expression to write.</param>
    /// <param name="remainingDepth">The number of JSON containers available for this subtree, or null for unlimited depth.</param>
    /// <returns>The JSON object of the expression.</returns>
    /// <exception cref="JsonSerializationException"><paramref name="expression"/> has a node of a type this converter does not know.</exception>
    internal JObject Write(IExpression expression, int? remainingDepth)
    {
        if (remainingDepth <= 0)
            throw new JsonSerializationException("The expression exceeds the configured maximum JSON depth.");
        if (!ByType.TryGetValue(expression.GetType(), out var entry))
            throw new JsonSerializationException(ExpressionJsonMessages.NoJsonType(expression));

        var json = new JObject { { TypeName, entry.Code } };
        if (!string.IsNullOrEmpty(expression.Name))
            json.Add(NameName, expression.Name);
        if (expression.Generation != 0)
            json.Add(GenerationName, expression.Generation);

        if (expression is IExpressionNode node)
        {
            var children = node.Children;
            switch (node.Arity)
            {
                case NodeArity.Unary:
                    json.Add(OperandName, Write(children[0], remainingDepth - 1));
                    break;
                case NodeArity.Binary:
                    json.Add(LeftName, Write(children[0], remainingDepth - 1));
                    json.Add(RightName, Write(children[1], remainingDepth - 1));
                    break;
                case NodeArity.NAry:
                    json.Add(OperandsName, new JArray(children.Select(operand => Write(operand, remainingDepth - 2))));
                    break;
            }
        }

        entry.WriteState?.Invoke(expression, new NodeStateWriter(json));
        return json;
    }

    /// <summary>
    /// Reads an expression written by <see cref="Write"/>.
    /// </summary>
    /// <param name="json">The JSON object of the expression.</param>
    /// <returns>The expression, with <see cref="Settings"/>.</returns>
    /// <exception cref="JsonSerializationException">
    /// <paramref name="json"/> is not an expression written by <see cref="Write"/>: a field is missing or of the wrong kind, a type is unknown, or an operand computes the wrong type.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <see cref="TestSubAdditivity"/> is true, and a concrete curve read as <see cref="NetworkCalculus.SubAdditiveCurve"/> is not sub-additive with $f(0) = 0$.
    /// </exception>
    internal IExpression Read(JObject json)
    {
        if (json[TypeName] == null)
            throw new JsonSerializationException(ExpressionJsonMessages.NoType);
        var code = RequireString(json, TypeName, TypeName);
        if (!ByCode.TryGetValue(code, out var entry))
            throw new JsonSerializationException(ExpressionJsonMessages.UnknownType(code));

        var expression = entry.Read(new NodeReader(json, code, this));
        return RestoreGeneration(expression, OptionalInt(json, GenerationName) ?? 0);
    }

    private static JToken Require(JObject json, string code, string field)
        => json[field] ?? throw new JsonSerializationException(ExpressionJsonMessages.Needs(code, field));

    private static string RequireString(JObject json, string code, string field)
        => Require(json, code, field) is { Type: JTokenType.String } token
            ? (string)token!
            : throw new JsonSerializationException(ExpressionJsonMessages.MustBeString(field));

    private static string? OptionalString(JObject json, string code, string field)
        => json[field] == null ? null : RequireString(json, code, field);

    private static int? OptionalInt(JObject json, string field)
    {
        if (json[field] is not { } token)
            return null;
        if (token.Type != JTokenType.Integer)
            throw new JsonSerializationException(ExpressionJsonMessages.MustBeInteger(field));
        var value = token.ToObject<BigInteger>();
        if (value < int.MinValue || value > int.MaxValue)
            throw new JsonSerializationException(ExpressionJsonMessages.OutsideInt32(field));
        return (int)value;
    }

    /// <summary>
    /// Reads the fields of the JSON object of one node, whose type is <paramref name="code"/>.
    /// </summary>
    private sealed class NodeReader(JObject json, string code, ExpressionNewtonsoftJsonConverter converter) : INodeReader
    {
        public string Name => OptionalString(json, code, NameName) ?? "";

        public ExpressionSettings? Settings => converter.Settings;

        private T Expression<T>(JToken token, string field) where T : IExpression
        {
            if (token is not JObject node)
                throw new JsonSerializationException(ExpressionJsonMessages.MustBeExpressionObject(field));
            var expression = converter.Read(node);
            return expression is T typed
                ? typed
                : throw new JsonSerializationException(ExpressionJsonMessages.MustCompute(field, code, typeof(T), expression));
        }

        public T Operand<T>() where T : IExpression => Expression<T>(Require(json, code, OperandName), OperandName);

        public T Left<T>() where T : IExpression => Expression<T>(Require(json, code, LeftName), LeftName);

        public T Right<T>() where T : IExpression => Expression<T>(Require(json, code, RightName), RightName);

        public IReadOnlyCollection<T> Operands<T>() where T : IExpression
            => Require(json, code, OperandsName) is JArray array
                ? array.Select(token => Expression<T>(token, OperandsName)).ToList()
                : throw new JsonSerializationException(ExpressionJsonMessages.MustBeArray(OperandsName));

        public string String(string field) => RequireString(json, code, field);

        public bool Boolean(string field)
            => Require(json, code, field) is { Type: JTokenType.Boolean } token
                ? (bool)token
                : throw new JsonSerializationException(ExpressionJsonMessages.MustBeBoolean(field));

        public T Value<T>(string field)
            => Require(json, code, field) is { Type: not JTokenType.Null } token
                ? token.ToObject<T>(converter.TestSubAdditivity ? ValueSerializer : ValueSerializerWithoutSubAdditivityTest)!
                : throw new JsonSerializationException(ExpressionJsonMessages.MustNotBeNull(field));
    }

    /// <summary>
    /// Writes the state of one node into its JSON object.
    /// </summary>
    private sealed class NodeStateWriter(JObject json) : INodeStateWriter
    {
        public void String(string field, string value) => json.Add(field, value);

        public void Boolean(string field, bool value) => json.Add(field, value);

        public void Value<T>(string field, T value) where T : notnull => json.Add(field, JToken.FromObject(value, ValueSerializer));
    }
}
