using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public static class EveFitInstanceAdmission
{
    public static EveFitInstanceResult Compile(string requestJson, AdmittedEveStaticData admittedData)
        => Compile(Encoding.UTF8.GetBytes(requestJson), admittedData);

    public static EveFitInstanceResult Compile(ReadOnlyMemory<byte> requestJson, AdmittedEveStaticData admittedData)
    {
        // Own the boundary bytes so parsing and identity refer to the same original input.
        var bytes = requestJson.ToArray();
        try
        {
            using var document = JsonDocument.Parse(bytes, new() { MaxDepth = 64 });
            EveFitJson.Validate(document.RootElement, "");
            var input = EveFitInput.Read(document.RootElement, admittedData.Binding.BuildNumber);
            var hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            return new(new EveFitInstanceBuilder(admittedData, input).Build(hash), null);
        }
        catch (JsonException ex)
        { return new(null, new(EveFitInstanceFailure.Json, ex.Path ?? "", ex.Message)); }
        catch (EveFitInputException ex) { return new(null, ex.Error); }
    }
}
