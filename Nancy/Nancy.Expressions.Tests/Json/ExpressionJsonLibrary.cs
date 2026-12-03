#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unipi.Nancy.Expressions.Json;
using Xunit;
using SystemJson = System.Text.Json;

namespace Unipi.Nancy.Expressions.Tests.Json;

/// <summary>
/// A JSON library, and the expression converter it has, for the tests that hold in every library.
/// </summary>
public abstract class ExpressionJsonLibrary
{
    /// <summary>
    /// Every JSON library that has an expression converter.
    /// </summary>
    public static IReadOnlyList<ExpressionJsonLibrary> All { get; } = [new NewtonsoftJson(), new SystemTextJson()];

    /// <summary>
    /// Every library, as theory data.
    /// </summary>
    public static TheoryData<ExpressionJsonLibrary> Libraries() => new(All);

    /// <summary>
    /// Every library with every one of <paramref name="cases"/>, as theory data.
    /// </summary>
    public static TheoryData<ExpressionJsonLibrary, T> WithEach<T>(IEnumerable<T> cases)
    {
        var data = new TheoryData<ExpressionJsonLibrary, T>();
        foreach (var library in All)
        foreach (var @case in cases)
            data.Add(library, @case);
        return data;
    }

    /// <summary>
    /// The exception the library throws for a document it cannot read.
    /// </summary>
    public abstract Type Exception { get; }

    /// <summary>
    /// A converter of this library, set as the parameters say.
    /// </summary>
    public abstract ExpressionJsonConverterUnderTest Converter(
        ExpressionSettings? settings = null,
        bool testSubAdditivity = true,
        bool namedOperandsAsReferences = false);

    private sealed class NewtonsoftJson : ExpressionJsonLibrary
    {
        public override Type Exception => typeof(JsonSerializationException);

        public override ExpressionJsonConverterUnderTest Converter(ExpressionSettings? settings, bool testSubAdditivity, bool namedOperandsAsReferences)
            => new NewtonsoftConverter(new ExpressionNewtonsoftJsonConverter
            {
                Settings = settings,
                TestSubAdditivity = testSubAdditivity,
                NamedOperandsAsReferences = namedOperandsAsReferences
            });

        public override string ToString() => "Newtonsoft.Json";
    }

    private sealed class NewtonsoftConverter(ExpressionNewtonsoftJsonConverter converter) : ExpressionJsonConverterUnderTest
    {
        public override string WriteAs<T>(T value) => JsonConvert.SerializeObject(value, converter);

        public override T? Read<T>(string json) where T : class => JsonConvert.DeserializeObject<T>(json, converter);

        public override ExpressionSettings? Settings => converter.Settings;
        public override bool TestSubAdditivity => converter.TestSubAdditivity;
        public override bool NamedOperandsAsReferences => converter.NamedOperandsAsReferences;
        public override IDictionary<string, IExpression>? References => converter.References;
        public override bool ManageReferences => converter.ManageReferences;

        public override ExpressionJsonConverterUnderTest WithReferences(IDictionary<string, IExpression> references)
            => new NewtonsoftConverter(converter.WithReferences(references));

        public override ExpressionJsonConverterUnderTest WithManagedReferences()
            => new NewtonsoftConverter(converter.WithManagedReferences());

        public override ExpressionJsonConverterUnderTest WithManagedReferences(IDictionary<string, IExpression> references)
            => new NewtonsoftConverter(converter.WithManagedReferences(references));
    }

    private sealed class SystemTextJson : ExpressionJsonLibrary
    {
        public override Type Exception => typeof(SystemJson.JsonException);

        public override ExpressionJsonConverterUnderTest Converter(ExpressionSettings? settings, bool testSubAdditivity, bool namedOperandsAsReferences)
            => new SystemConverter(new ExpressionSystemJsonConverter
            {
                Settings = settings,
                TestSubAdditivity = testSubAdditivity,
                NamedOperandsAsReferences = namedOperandsAsReferences
            });

        public override string ToString() => "System.Text.Json";
    }

    private sealed class SystemConverter(ExpressionSystemJsonConverter converter) : ExpressionJsonConverterUnderTest
    {
        private readonly SystemJson.JsonSerializerOptions options = new() { Converters = { converter } };

        public override string WriteAs<T>(T value) => SystemJson.JsonSerializer.Serialize(value, options);

        public override T? Read<T>(string json) where T : class => SystemJson.JsonSerializer.Deserialize<T>(json, options);

        public override ExpressionSettings? Settings => converter.Settings;
        public override bool TestSubAdditivity => converter.TestSubAdditivity;
        public override bool NamedOperandsAsReferences => converter.NamedOperandsAsReferences;
        public override IDictionary<string, IExpression>? References => converter.References;
        public override bool ManageReferences => converter.ManageReferences;

        public override ExpressionJsonConverterUnderTest WithReferences(IDictionary<string, IExpression> references)
            => new SystemConverter(converter.WithReferences(references));

        public override ExpressionJsonConverterUnderTest WithManagedReferences()
            => new SystemConverter(converter.WithManagedReferences());

        public override ExpressionJsonConverterUnderTest WithManagedReferences(IDictionary<string, IExpression> references)
            => new SystemConverter(converter.WithManagedReferences(references));
    }
}

/// <summary>
/// An expression converter of one JSON library, used through its library's serializer.
/// </summary>
public abstract class ExpressionJsonConverterUnderTest
{
    /// <summary>
    /// Writes <paramref name="value"/> as its declared type <typeparamref name="T"/>.
    /// </summary>
    public abstract string WriteAs<T>(T value);

    /// <summary>
    /// Writes <paramref name="expression"/>.
    /// </summary>
    public string Write(IExpression expression) => WriteAs<IExpression>(expression);

    /// <summary>
    /// Writes <paramref name="expression"/>, as an object to inspect.
    /// </summary>
    public JObject WriteObject(IExpression expression)
        => (JObject)JToken.ReadFrom(new JsonTextReader(new StringReader(Write(expression))) { DateParseHandling = DateParseHandling.None });

    /// <summary>
    /// Reads a document as the declared type <typeparamref name="T"/>.
    /// </summary>
    public abstract T? Read<T>(string json) where T : class;

    /// <summary>
    /// Reads an expression.
    /// </summary>
    public IExpression Read(string json) => Read<IExpression>(json)!;

    /// <summary>
    /// Reads an expression from an object.
    /// </summary>
    public IExpression Read(JObject json) => Read(json.ToString(Formatting.None));

    public abstract ExpressionSettings? Settings { get; }
    public abstract bool TestSubAdditivity { get; }
    public abstract bool NamedOperandsAsReferences { get; }
    public abstract IDictionary<string, IExpression>? References { get; }
    public abstract bool ManageReferences { get; }

    public abstract ExpressionJsonConverterUnderTest WithReferences(IDictionary<string, IExpression> references);
    public abstract ExpressionJsonConverterUnderTest WithManagedReferences();
    public abstract ExpressionJsonConverterUnderTest WithManagedReferences(IDictionary<string, IExpression> references);
}
