using System.Text.Json;

namespace NEngine.Host.Static.Output;

/// <summary>Ordinary stage projection and the original sparse initial explanation body.</summary>
public static class EveOrdinaryStaticExplanationOutput
{
    public static byte[] Serialize(EveNativeStaticExplanationResult result)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("format", "native-ordinary-static-explanation-output-v1");
            writer.WritePropertyName("result");
            writer.WriteRawValue(EveOrdinaryStaticOutput.Serialize(new(result.InstanceAdmission,
                result.GraphAdmission, result.Explanation?.Evaluation, result.Application,
                result.QualificationPlanning, result.Qualification, result.ChargeValidation)));
            writer.WritePropertyName("explanation");
            EveNativeStaticExplanationOutput.WriteExplanation(writer, result.Explanation);
            writer.WriteEndObject();
        }
        return stream.ToArray();
    }
}
