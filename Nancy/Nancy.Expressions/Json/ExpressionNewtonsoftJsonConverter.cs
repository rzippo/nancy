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
/// Writes and reads the same documents as <see cref="ExpressionSystemJsonConverter"/>.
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
/// <para>
/// With <see cref="NamedOperandsAsReferences"/>, an operand that has a name is written as a reference to it, <c>{ "type": "reference", "name": … }</c>, instead of as its tree;
/// the expression itself is written whole, whatever its name.
/// Reading a reference takes the expression of that name from <see cref="References"/>.
/// A sequence of expressions, such as the statements of a script, is so written one at a time, each referring to the named expressions before it.
/// </para>
/// <para>
/// <see cref="WithReferences"/>, <see cref="WithManagedReferences()"/> and <see cref="WithManagedReferences(IDictionary{string, IExpression})"/> make a converter that does both,
/// and choose who keeps <see cref="References"/> up to date: the caller, the converter, or both.
/// Such a converter belongs to one script: its <see cref="References"/> are shared by every use of it, and of the serializer settings it is in.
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

    /// <summary>
    /// If true, an operand that has a name is written as a reference to its name, not as its tree.
    /// </summary>
    public bool NamedOperandsAsReferences { get; init; }

    /// <summary>
    /// The expressions that references read resolve to, by name, or null if references are not read.
    /// </summary>
    /// <remarks>
    /// Read at each reference, so a caller reading expressions one at a time can add each named one before reading the next.
    /// Shared by every use of this converter, and of the serializer settings it is in.
    /// </remarks>
    public IDictionary<string, IExpression>? References { get; private init; }

    /// <summary>
    /// If true, each expression read that has a name is stored in <see cref="References"/> under its name, after it is read.
    /// </summary>
    /// <remarks>
    /// Only the expression a read returns is stored, not the named expressions inside it,
    /// and only once it is read, so that its own references resolve to the expressions read before it, as <c>x</c> in <c>x := x + 1</c>.
    /// Every named expression read so counts as an assignment: reading back an expression written whole that is not one, such as a printed variable, replaces the entry with an equal copy.
    /// </remarks>
    public bool ManageReferences { get; private init; }

    /// <summary>
    /// A copy of this converter that writes named operands as references, and reads references from <paramref name="references"/>, which the caller keeps up to date.
    /// </summary>
    /// <param name="references">The expressions that references resolve to, by name.</param>
    /// <returns>The converter, which only looks names up in <paramref name="references"/>.</returns>
    public ExpressionNewtonsoftJsonConverter WithReferences(IDictionary<string, IExpression> references)
        => CopyWithReferences(references, manageReferences: false);

    /// <summary>
    /// A copy of this converter that writes named operands as references, and reads references from the expressions it has read, by name.
    /// </summary>
    /// <returns>The converter, with <see cref="References"/> empty and <see cref="ManageReferences"/>.</returns>
    public ExpressionNewtonsoftJsonConverter WithManagedReferences()
        => CopyWithReferences(new Dictionary<string, IExpression>(), manageReferences: true);

    /// <summary>
    /// A copy of this converter that writes named operands as references, and reads references from <paramref name="references"/>,
    /// to which it adds the expressions it reads, by name.
    /// </summary>
    /// <param name="references">The expressions that references resolve to, by name, which the caller may still change between reads.</param>
    /// <returns>The converter, with <see cref="ManageReferences"/>.</returns>
    public ExpressionNewtonsoftJsonConverter WithManagedReferences(IDictionary<string, IExpression> references)
        => CopyWithReferences(references, manageReferences: true);

    private ExpressionNewtonsoftJsonConverter CopyWithReferences(IDictionary<string, IExpression> references, bool manageReferences)
        => new()
        {
            Settings = Settings,
            TestSubAdditivity = TestSubAdditivity,
            NamedOperandsAsReferences = true,
            References = references,
            ManageReferences = manageReferences
        };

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
    /// With <see cref="ManageReferences"/>, the expression read is then stored in <see cref="References"/> under its name, if it has one.
    /// </remarks>
    /// <exception cref="JsonSerializationException">
    /// The document is not an expression this converter writes, or not one of <paramref name="objectType"/>: a field is missing or of the wrong kind, a type is unknown, an operand computes the wrong type, or a reference does not resolve.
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
        if (ManageReferences && !string.IsNullOrEmpty(expression.Name))
            References![expression.Name] = expression;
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
                    json.Add(OperandName, WriteOperand(children[0], remainingDepth - 1));
                    break;
                case NodeArity.Binary:
                    json.Add(LeftName, WriteOperand(children[0], remainingDepth - 1));
                    json.Add(RightName, WriteOperand(children[1], remainingDepth - 1));
                    break;
                case NodeArity.NAry:
                    json.Add(OperandsName, new JArray(children.Select(operand => WriteOperand(operand, remainingDepth - 2))));
                    break;
            }
        }

        entry.WriteState?.Invoke(expression, new NodeStateWriter(json));
        return json;
    }

    private JObject WriteOperand(IExpression operand, int? remainingDepth)
        => NamedOperandsAsReferences && !string.IsNullOrEmpty(operand.Name)
            ? new JObject { { TypeName, ReferenceType }, { NameName, operand.Name } }
            : Write(operand, remainingDepth);

    /// <summary>
    /// Reads an expression written by <see cref="Write"/>.
    /// </summary>
    /// <param name="json">The JSON object of the expression.</param>
    /// <returns>The expression, with <see cref="Settings"/>.</returns>
    /// <exception cref="JsonSerializationException">
    /// <paramref name="json"/> is not an expression written by <see cref="Write"/>: a field is missing or of the wrong kind, a type is unknown, an operand computes the wrong type, or a reference does not resolve.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <see cref="TestSubAdditivity"/> is true, and a concrete curve read as <see cref="NetworkCalculus.SubAdditiveCurve"/> is not sub-additive with $f(0) = 0$.
    /// </exception>
    internal IExpression Read(JObject json)
    {
        if (json[TypeName] == null)
            throw new JsonSerializationException(ExpressionJsonMessages.NoType);
        var code = RequireString(json, TypeName, TypeName);
        if (code == ReferenceType)
            return ReadReference(json);
        if (!ByCode.TryGetValue(code, out var entry))
            throw new JsonSerializationException(ExpressionJsonMessages.UnknownType(code));

        var expression = entry.Read(new NodeReader(json, code, this));
        return RestoreGeneration(expression, OptionalInt(json, GenerationName) ?? 0);
    }

    private IExpression ReadReference(JObject json)
    {
        var name = RequireString(json, ReferenceType, NameName);
        if (name == "")
            throw new JsonSerializationException(ExpressionJsonMessages.ReferenceNeedsName);
        if (References == null)
            throw new JsonSerializationException(ExpressionJsonMessages.NoReferences(name));
        return References.TryGetValue(name, out var expression)
            ? expression
            : throw new JsonSerializationException(ExpressionJsonMessages.NoExpressionNamed(name));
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
