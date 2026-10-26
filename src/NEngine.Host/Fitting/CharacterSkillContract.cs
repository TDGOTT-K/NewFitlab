using System.Globalization;
using System.Text.Json;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

public sealed record SkillDescribeRequest(string SchemaVersion, IReadOnlyList<int> TypeIds, SkillProfile Profile);
public sealed record SkillPrerequisite(int SkillTypeId, int RequiredLevel, int ActualLevel, bool Met);
public sealed record SkillDescription(int TypeId, int Level, bool Explicit, long? SkillPoints,
    IReadOnlyList<SkillPrerequisite> Prerequisites);
public sealed record SkillDescribeResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, int MinLevel, int MaxLevel, string SkillPointSemantics,
    IReadOnlyList<SkillDescription> Skills);

public sealed record SnapshotCharacter(long CharacterId, string? Name = null);
public sealed record SkillProvenance(string Source, string ObservedAt);
public sealed record SnapshotSkill(int TypeId, int TrainedLevel, int EffectiveLevel, long? SkillPoints = null);
public sealed record SkillSnapshotRequest(string SchemaVersion, SnapshotCharacter Character,
    SkillProvenance Provenance, bool Complete, IReadOnlyList<SnapshotSkill> Skills);
public sealed record SkillSnapshotResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, SnapshotCharacter Character, SkillProvenance Provenance, string Verification,
    string SkillPointSemantics, SkillProfile Profile, IReadOnlyList<SnapshotSkill> Skills);

/// <summary>Additive character boundary. Reported SP is not a level formula or authentication proof.</summary>
public static class CharacterSkillContract
{
    public const string Version = "character-skills-v1";
    public const long MaxSafeInteger = 9_007_199_254_740_991;

    internal static T Read<T>(JsonElement parameters)
    {
        if (parameters.ValueKind != JsonValueKind.Object)
            throw RpcFault.InvalidParams("Expected named parameters object.");
        CheckMembers(parameters);
        // Dictionary deserialization would otherwise accept aliases such as 03300 and +3300.
        if (parameters.TryGetProperty("profile", out var profile) && profile.ValueKind == JsonValueKind.Object
            && profile.TryGetProperty("levels", out var levels) && levels.ValueKind == JsonValueKind.Object)
            foreach (var property in levels.EnumerateObject())
                if (!int.TryParse(property.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                    || id.ToString(CultureInfo.InvariantCulture) != property.Name)
                    throw RpcFault.InvalidParams("profile.levels keys must be canonical decimal type IDs.");
        return parameters.Deserialize<T>(FitEvalContract.Json)!;
    }

    private static void CheckMembers(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in value.EnumerateObject())
            {
                if (!names.Add(property.Name)) throw RpcFault.InvalidParams("Duplicate JSON member.");
                CheckMembers(property.Value);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
            foreach (var element in value.EnumerateArray()) CheckMembers(element);
    }
}
