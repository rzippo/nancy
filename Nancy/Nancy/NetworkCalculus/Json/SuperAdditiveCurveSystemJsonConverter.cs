using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Unipi.Nancy.Numerics;

namespace Unipi.Nancy.NetworkCalculus.Json;

/// <exclude />
/// <summary>
/// Custom System.Text.Json JsonConverter for <see cref="SuperAdditiveCurve"/>.
/// </summary>
public class SuperAdditiveCurveSystemJsonConverter : JsonConverter<SuperAdditiveCurve>
{
    /// <inheritdoc cref="JsonConverter{T}.Read"/>
    public override SuperAdditiveCurve Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        var plain = JsonSerializer.Deserialize(ref reader, NancyJsonSerializerContext.Default.PlainCurve);
        if (plain?.type != SuperAdditiveCurve.TypeCode)
            throw new JsonException();
        if (plain.baseSequence == null)
            throw new JsonException("SuperAdditiveCurve cannot be deserialized: baseSequence cannot be null.");
        return new SuperAdditiveCurve(plain.baseSequence, plain.pseudoPeriodStart, plain.pseudoPeriodLength, plain.pseudoPeriodHeight);
    }

    /// <inheritdoc cref="JsonConverter{T}.Write"/>
    public override void Write(
        Utf8JsonWriter writer,
        SuperAdditiveCurve value,
        JsonSerializerOptions options)
    {
        var plain = new GenericCurveSystemJsonConverter.PlainCurve(
            SuperAdditiveCurve.TypeCode, 
            value.BaseSequence, 
            value.PseudoPeriodStart, 
            value.PseudoPeriodLength, 
            value.PseudoPeriodHeight
        );
        JsonSerializer.Serialize(writer, plain, NancyJsonSerializerContext.Default.PlainCurve);
    }
}