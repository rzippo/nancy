using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Unipi.Nancy.Expressions.Nodes;
using Unipi.Nancy.NetworkCalculus.Json;
using static Unipi.Nancy.Expressions.Json.ExpressionJsonTypes;

namespace Unipi.Nancy.Expressions.Json;

/// <summary>
/// System.Text.Json converter for expressions, which writes an expression as the tree of its nodes.
/// </summary>
/// <remarks>
/// System.Text.Json uses this converter for the built-in expression types and their public expression interfaces.
/// Register a configured instance in <see cref="JsonSerializerOptions.Converters"/> to use its settings instead.
/// Writes and reads the same documents as <see cref="ExpressionNewtonsoftJsonConverter"/>, whose documentation describes them.
/// <para>
/// The default maximum depth is 64 nested JSON objects and arrays.
/// Each operation adds an object, and an n-ary operation also adds its array of operands.
/// Set <see cref="JsonSerializerOptions.MaxDepth"/> to a larger positive value for deeper trees.
/// System.Text.Json counts enclosing containers as part of the document.
/// When supplying a <see cref="Utf8JsonReader"/>, set its depth limit through <see cref="JsonReaderOptions.MaxDepth"/>.
/// </para>
/// <para>
/// <see cref="WithReferences"/>, <see cref="WithManagedReferences()"/> and <see cref="WithManagedReferences(IDictionary{string, IExpression})"/> make a converter that writes named operands as references and reads them,
/// and choose who keeps <see cref="References"/> up to date: the caller, the converter, or both.
/// Such a converter belongs to one script: its <see cref="References"/> are shared by every use of it, and of the serializer options it is in.
/// </para>
/// </remarks>
public class ExpressionSystemJsonConverter : JsonConverter<IExpression>
{
    /// <inheritdoc cref="ExpressionNewtonsoftJsonConverter.Settings"/>
    public ExpressionSettings? Settings { get; init; }

    /// <inheritdoc cref="ExpressionNewtonsoftJsonConverter.TestSubAdditivity"/>
    public bool TestSubAdditivity { get; init; } = true;

    /// <inheritdoc cref="ExpressionNewtonsoftJsonConverter.NamedOperandsAsReferences"/>
    public bool NamedOperandsAsReferences { get; init; }

    /// <summary>
    /// The expressions that references read resolve to, by name, or null if references are not read.
    /// </summary>
    /// <remarks>
    /// Read at each reference, so a caller reading expressions one at a time can add each named one before reading the next.
    /// Shared by every use of this converter, and of the serializer options it is in.
    /// </remarks>
    public IDictionary<string, IExpression>? References { get; private init; }

    /// <inheritdoc cref="ExpressionNewtonsoftJsonConverter.ManageReferences"/>
    public bool ManageReferences { get; private init; }

    /// <inheritdoc cref="ExpressionNewtonsoftJsonConverter.WithReferences"/>
    public ExpressionSystemJsonConverter WithReferences(IDictionary<string, IExpression> references)
        => CopyWithReferences(references, manageReferences: false);

    /// <inheritdoc cref="ExpressionNewtonsoftJsonConverter.WithManagedReferences()"/>
    public ExpressionSystemJsonConverter WithManagedReferences()
        => CopyWithReferences(new Dictionary<string, IExpression>(), manageReferences: true);

    /// <inheritdoc cref="ExpressionNewtonsoftJsonConverter.WithManagedReferences(IDictionary{string, IExpression})"/>
    public ExpressionSystemJsonConverter WithManagedReferences(IDictionary<string, IExpression> references)
        => CopyWithReferences(references, manageReferences: true);

    private ExpressionSystemJsonConverter CopyWithReferences(IDictionary<string, IExpression> references, bool manageReferences)
        => new()
        {
            Settings = Settings,
            TestSubAdditivity = TestSubAdditivity,
            NamedOperandsAsReferences = true,
            References = references,
            ManageReferences = manageReferences
        };

    private static readonly JsonSerializerOptions ValueOptions = new()
    {
        Converters = { new GenericCurveSystemJsonConverter() }
    };

    private static readonly JsonSerializerOptions ValueOptionsWithoutSubAdditivityTest = new()
    {
        Converters = { new GenericCurveSystemJsonConverter(testSubAdditivity: false) }
    };

    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
        => typeof(IExpression).IsAssignableFrom(typeToConvert);

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, IExpression value, JsonSerializerOptions options)
    {
        int maxDepth = options.MaxDepth == 0 ? DefaultMaxDepth : options.MaxDepth;
        Write(value, maxDepth - writer.CurrentDepth).WriteTo(writer);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Of a field written twice in an object, the last is read, as by the converters of Nancy.
    /// With <see cref="ManageReferences"/>, the expression read is then stored in <see cref="References"/> under its name, if it has one.
    /// </remarks>
    /// <exception cref="JsonException">
    /// The document is not an expression this converter writes, or not one of <paramref name="typeToConvert"/>: a field is missing or of the wrong kind, a type is unknown, an operand computes the wrong type, or a reference does not resolve.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <see cref="TestSubAdditivity"/> is true, and a concrete curve read as <see cref="NetworkCalculus.SubAdditiveCurve"/> is not sub-additive with $f(0) = 0$.
    /// </exception>
    public override IExpression? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var json = JsonElement.ParseValue(ref reader);
        if (json.ValueKind != JsonValueKind.Object)
            throw new JsonException(ExpressionJsonMessages.NotAnObject);
        var expression = Read(json);
        if (!typeToConvert.IsInstanceOfType(expression))
            throw new JsonException(ExpressionJsonMessages.Expected(typeToConvert, expression));
        if (ManageReferences && !string.IsNullOrEmpty(expression.Name))
            References![expression.Name] = expression;
        return expression;
    }

    /// <summary>
    /// Writes <paramref name="expression"/> as the tree of its nodes.
    /// </summary>
    /// <param name="expression">The expression to write.</param>
    /// <param name="remainingDepth">The number of JSON containers available for this subtree.</param>
    /// <returns>The JSON object of the expression.</returns>
    /// <exception cref="JsonException"><paramref name="expression"/> has a node of a type this converter does not know.</exception>
    internal JsonObject Write(IExpression expression, int remainingDepth)
    {
        if (remainingDepth <= 0)
            throw new JsonException("The expression exceeds the configured maximum JSON depth.");
        if (!ByType.TryGetValue(expression.GetType(), out var entry))
            throw new JsonException(ExpressionJsonMessages.NoJsonType(expression));

        var json = new JsonObject { [TypeName] = entry.Code };
        if (!string.IsNullOrEmpty(expression.Name))
            json[NameName] = expression.Name;
        if (expression.Generation != 0)
            json[GenerationName] = expression.Generation;

        if (expression is IExpressionNode node)
        {
            var children = node.Children;
            switch (node.Arity)
            {
                case NodeArity.Unary:
                    json[OperandName] = WriteOperand(children[0], remainingDepth - 1);
                    break;
                case NodeArity.Binary:
                    json[LeftName] = WriteOperand(children[0], remainingDepth - 1);
                    json[RightName] = WriteOperand(children[1], remainingDepth - 1);
                    break;
                case NodeArity.NAry:
                    json[OperandsName] = new JsonArray(children.Select(JsonNode? (operand) => WriteOperand(operand, remainingDepth - 2)).ToArray());
                    break;
            }
        }

        entry.WriteState?.Invoke(expression, new NodeStateWriter(json));
        return json;
    }

    private JsonObject WriteOperand(IExpression operand, int remainingDepth)
        => NamedOperandsAsReferences && !string.IsNullOrEmpty(operand.Name)
            ? new JsonObject { [TypeName] = ReferenceType, [NameName] = operand.Name }
            : Write(operand, remainingDepth);

    /// <summary>
    /// Reads an expression written by <see cref="Write(IExpression, int)"/>.
    /// </summary>
    /// <param name="json">The JSON object of the expression.</param>
    /// <returns>The expression, with <see cref="Settings"/>.</returns>
    /// <exception cref="JsonException">
    /// <paramref name="json"/> is not an expression written by <see cref="Write(IExpression, int)"/>: a field is missing or of the wrong kind, a type is unknown, an operand computes the wrong type, or a reference does not resolve.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <see cref="TestSubAdditivity"/> is true, and a concrete curve read as <see cref="NetworkCalculus.SubAdditiveCurve"/> is not sub-additive with $f(0) = 0$.
    /// </exception>
    internal IExpression Read(JsonElement json)
    {
        if (!json.TryGetProperty(TypeName, out _))
            throw new JsonException(ExpressionJsonMessages.NoType);
        var code = RequireString(json, TypeName, TypeName);
        if (code == ReferenceType)
            return ReadReference(json);
        if (!ByCode.TryGetValue(code, out var entry))
            throw new JsonException(ExpressionJsonMessages.UnknownType(code));

        var expression = entry.Read(new NodeReader(json, code, this));
        return RestoreGeneration(expression, OptionalInt(json, GenerationName) ?? 0);
    }

    private IExpression ReadReference(JsonElement json)
    {
        var name = RequireString(json, ReferenceType, NameName);
        if (name == "")
            throw new JsonException(ExpressionJsonMessages.ReferenceNeedsName);
        if (References == null)
            throw new JsonException(ExpressionJsonMessages.NoReferences(name));
        return References.TryGetValue(name, out var expression)
            ? expression
            : throw new JsonException(ExpressionJsonMessages.NoExpressionNamed(name));
    }

    private static JsonElement Require(JsonElement json, string code, string field)
        => json.TryGetProperty(field, out var element)
            ? element
            : throw new JsonException(ExpressionJsonMessages.Needs(code, field));

    private static string RequireString(JsonElement json, string code, string field)
        => Require(json, code, field) is { ValueKind: JsonValueKind.String } value
            ? value.GetString()!
            : throw new JsonException(ExpressionJsonMessages.MustBeString(field));

    private static string? OptionalString(JsonElement json, string code, string field)
        => json.TryGetProperty(field, out _) ? RequireString(json, code, field) : null;

    private static int? OptionalInt(JsonElement json, string field)
    {
        if (!json.TryGetProperty(field, out var number))
            return null;
        if (number.ValueKind != JsonValueKind.Number
            || !BigInteger.TryParse(number.GetRawText(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
            throw new JsonException(ExpressionJsonMessages.MustBeInteger(field));
        if (value < int.MinValue || value > int.MaxValue)
            throw new JsonException(ExpressionJsonMessages.OutsideInt32(field));
        return (int)value;
    }

    /// <summary>
    /// Reads the fields of the JSON object of one node, whose type is <paramref name="code"/>.
    /// </summary>
    private sealed class NodeReader(JsonElement json, string code, ExpressionSystemJsonConverter converter) : INodeReader
    {
        public string Name => OptionalString(json, code, NameName) ?? "";

        public ExpressionSettings? Settings => converter.Settings;

        private T Expression<T>(JsonElement token, string field) where T : IExpression
        {
            if (token.ValueKind != JsonValueKind.Object)
                throw new JsonException(ExpressionJsonMessages.MustBeExpressionObject(field));
            var expression = converter.Read(token);
            return expression is T typed
                ? typed
                : throw new JsonException(ExpressionJsonMessages.MustCompute(field, code, typeof(T), expression));
        }

        public T Operand<T>() where T : IExpression => Expression<T>(Require(json, code, OperandName), OperandName);

        public T Left<T>() where T : IExpression => Expression<T>(Require(json, code, LeftName), LeftName);

        public T Right<T>() where T : IExpression => Expression<T>(Require(json, code, RightName), RightName);

        public IReadOnlyCollection<T> Operands<T>() where T : IExpression
            => Require(json, code, OperandsName) is { ValueKind: JsonValueKind.Array } array
                ? array.EnumerateArray().Select(token => Expression<T>(token, OperandsName)).ToList()
                : throw new JsonException(ExpressionJsonMessages.MustBeArray(OperandsName));

        public string String(string field) => RequireString(json, code, field);

        public bool Boolean(string field)
            => Require(json, code, field) is { ValueKind: JsonValueKind.True or JsonValueKind.False } value
                ? value.GetBoolean()
                : throw new JsonException(ExpressionJsonMessages.MustBeBoolean(field));

        public T Value<T>(string field)
            => Require(json, code, field) is { ValueKind: not JsonValueKind.Null } token
                ? token.Deserialize<T>(converter.TestSubAdditivity ? ValueOptions : ValueOptionsWithoutSubAdditivityTest)!
                : throw new JsonException(ExpressionJsonMessages.MustNotBeNull(field));
    }

    /// <summary>
    /// Writes the state of one node into its JSON object.
    /// </summary>
    private sealed class NodeStateWriter(JsonObject json) : INodeStateWriter
    {
        public void String(string field, string value) => json[field] = value;

        public void Boolean(string field, bool value) => json[field] = value;

        public void Value<T>(string field, T value) where T : notnull => json[field] = JsonSerializer.SerializeToNode(value, ValueOptions);
    }
}
