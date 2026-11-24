using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Host.Fitting;

/// <summary>The v1 UI boundary, independent of transport and of Dogma's internal input evolution.</summary>
public sealed record FitEvalRequest(string SchemaVersion, int HullTypeId,
    IReadOnlyList<FitModuleRequest> Modules, IReadOnlyList<FitDroneRequest> Drones,
    IReadOnlyList<int> Implants, IReadOnlyList<int> Boosters, SkillProfile Skills,
    IReadOnlyList<FitCargoRequest>? Cargo = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IncludeStatInfo = false);

public sealed record FitModuleRequest(Rack Rack, int Index, int TypeId, ModuleState State,
    int? ChargeTypeId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull),
        JsonConverter(typeof(FitMutationRequestJson))] FitMutationRequest? Mutation = null);
public sealed record FitDroneRequest(int Index, int TypeId, int Count, int Active = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull),
        JsonConverter(typeof(FitMutationRequestJson))] FitMutationRequest? Mutation = null);
public sealed record FitCargoRequest(int TypeId, int Quantity);

public sealed record FitEvalResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    IReadOnlyDictionary<string, Dictionary<int, double>> Items,
    IReadOnlyDictionary<string, double> Stats, IReadOnlyList<FitIssue> Issues,
    IReadOnlyList<string> Unsupported,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, FitStatInfo>? StatInfo = null);

public static class FitEvalContract
{
    public const string Version = "fit-eval-v1";

    public static string EngineVersion => typeof(FittingSession).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    public static IReadOnlyList<string> Unsupported { get; } = Array.AsReadOnly(
        new[] { "cap.stability", "damage.applied", "fighters" });

    /// <summary>Strict JSON admission: numeric enums and unknown fields are rejected.</summary>
    public static JsonSerializerOptions Json { get; } = CreateJson();

    private static JsonSerializerOptions CreateJson()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            if (info.Type == typeof(RadialPulseRequest) || info.Type == typeof(DelayedRadialPulseRequest))
                info.Properties.Single(p => p.Name == "damageChannel").ShouldSerialize =
                    static (_, channel) => (PulseDamageChannel)channel! != PulseDamageChannel.Thermal;
            if (info.Type == typeof(DelayedRadialPulseRequest))
                info.Properties.Single(p => p.Name == "reportResolution").ShouldSerialize =
                    static (_, report) => (bool)report!;
        });
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectRequiredConstructorParameters = true,
            RespectNullableAnnotations = true,
            TypeInfoResolver = resolver,
        };
        options.Converters.Add(new LowercaseEnum<Rack>());
        options.Converters.Add(new LowercaseEnum<ModuleState>());
        options.Converters.Add(new LowercaseEnum<IssueSeverity>());
        options.Converters.Add(new LowercaseEnum<PulseDamageChannel>());
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }

    private sealed class LowercaseEnum<T> : JsonConverter<T> where T : struct, Enum
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
            if (text is not null && Enum.TryParse<T>(text, ignoreCase: true, out var value)
                && Enum.GetName(value)?.ToLowerInvariant() == text) return value;
            throw new JsonException($"Expected a lowercase {typeof(T).Name} string.");
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
            => writer.WriteStringValue(value.ToString().ToLowerInvariant());
    }
}
