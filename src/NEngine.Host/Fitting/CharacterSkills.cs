using System.Globalization;
using System.Text.RegularExpressions;
using NEngine.Data;
using NEngine.Dogma.Fit;

namespace NEngine.Host.Fitting;

/// <summary>Stateless input admission and SDE projection; never fills prerequisites or derives levels.</summary>
public sealed partial class CharacterSkills(StaticData data)
{
    public SkillDescribeResponse Describe(SkillDescribeRequest request)
    {
        RequireVersion(request.SchemaVersion);
        CheckProfile(request.Profile);
        var seen = new HashSet<int>();
        var descriptions = new List<SkillDescription>();
        foreach (var id in request.TypeIds)
        {
            var type = RequireSkill(id);
            if (!seen.Add(id)) throw RpcFault.InvalidParams($"Duplicate skill typeId {id}.");
            var prerequisites = new List<SkillPrerequisite>();
            foreach (var requirement in data.RequiredSkills(type))
            {
                var actual = request.Profile.Level(requirement.SkillTypeId);
                prerequisites.Add(new(requirement.SkillTypeId, requirement.Level, actual,
                    actual >= requirement.Level));
            }
            descriptions.Add(new(id, request.Profile.Level(id), request.Profile.Levels.ContainsKey(id),
                null, prerequisites));
        }
        return new(CharacterSkillContract.Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256,
            0, 5, "notDerived", descriptions);
    }

    public SkillSnapshotResponse AdmitSnapshot(SkillSnapshotRequest request)
    {
        RequireVersion(request.SchemaVersion);
        if (!request.Complete) throw RpcFault.InvalidParams("Only complete skill snapshots are supported.");
        if (request.Character.CharacterId is < 1 or > CharacterSkillContract.MaxSafeInteger)
            throw RpcFault.InvalidParams("characterId must be a positive JSON-safe integer.");
        if (request.Character.Name is { } name && string.IsNullOrWhiteSpace(name))
            throw RpcFault.InvalidParams("Character name, when supplied, must not be blank.");
        if (request.Provenance.Source is not ("esi" or "file" or "external"))
            throw RpcFault.InvalidParams("Snapshot source must be esi, file or external.");
        var observedAt = request.Provenance.ObservedAt;
        if (!Timestamp().IsMatch(observedAt)
            || !DateTimeOffset.TryParse(observedAt, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            throw RpcFault.InvalidParams("observedAt must be an ISO 8601 timestamp with an explicit offset.");
        var levels = new Dictionary<int, int>();
        foreach (var skill in request.Skills)
        {
            if (skill is null) throw RpcFault.InvalidParams("skills cannot contain null.");
            RequireSkill(skill.TypeId);
            CheckLevel(skill.TrainedLevel);
            CheckLevel(skill.EffectiveLevel);
            if (skill.EffectiveLevel > skill.TrainedLevel)
                throw RpcFault.InvalidParams("effectiveLevel must not exceed trainedLevel.");
            if (skill.SkillPoints is < 0 or > CharacterSkillContract.MaxSafeInteger)
                throw RpcFault.InvalidParams("skillPoints must be a nonnegative JSON-safe integer or null.");
            if (!levels.TryAdd(skill.TypeId, skill.EffectiveLevel))
                throw RpcFault.InvalidParams($"Duplicate skill typeId {skill.TypeId}.");
        }
        return new(CharacterSkillContract.Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256,
            request.Character, request.Provenance, "callerReported", "reportedOnly", new(levels, 0), request.Skills);
    }

    private void CheckProfile(SkillProfile profile)
    {
        CheckLevel(profile.DefaultLevel);
        foreach (var (id, level) in profile.Levels)
        {
            RequireSkill(id);
            CheckLevel(level);
        }
    }

    private TypeRow RequireSkill(int id)
    {
        if (!data.TryGetType(id, out var type) || type.CategoryId != 16)
            throw RpcFault.InvalidParams($"Expected an existing skill typeId, got {id}.");
        return type;
    }

    private static void CheckLevel(int level)
    {
        if (level is < 0 or > 5) throw RpcFault.InvalidParams("Skill levels must be between 0 and 5.");
    }

    private static void RequireVersion(string version)
    {
        if (version != CharacterSkillContract.Version)
            throw RpcFault.InvalidParams($"Expected schemaVersion {CharacterSkillContract.Version}.");
    }

    [GeneratedRegex(@"\A\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d{1,7})?(?:Z|[+-]\d{2}:\d{2})\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex Timestamp();
}
