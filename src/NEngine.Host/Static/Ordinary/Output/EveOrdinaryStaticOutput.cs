using System.Text.Json;

namespace NEngine.Host.Static.Output;

/// <summary>Complete cold projection of the original ordinary stages; no evaluation or file access.</summary>
public static class EveOrdinaryStaticOutput
{
    public static byte[] Serialize(EveNativeStaticResult result)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("format", "native-ordinary-static-output-v1");
            writer.WritePropertyName("result");
            writer.WriteRawValue(EveNativeStaticOutput.Serialize(result));
            Field("chargeValidation", OrdinaryProjection.Charge(result.ChargeValidation));
            Field("application", OrdinaryProjection.Application(result.Application));
            Field("qualificationPlanning", OrdinaryProjection.Planning(result.QualificationPlanning));
            Field("qualification", OrdinaryProjection.Qualification(result.Qualification, result.Evaluation));
            writer.WriteEndObject();

            void Field(string name, object? value)
            { writer.WritePropertyName(name); JsonSerializer.Serialize(writer, value); }
        }
        return stream.ToArray();
    }
}
