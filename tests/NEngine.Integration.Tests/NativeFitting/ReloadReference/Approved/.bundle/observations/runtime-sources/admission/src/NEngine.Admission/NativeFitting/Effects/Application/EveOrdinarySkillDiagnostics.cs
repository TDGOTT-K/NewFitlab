using System.Globalization;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public sealed record EveOrdinarySkillDetails(string FieldPath, int TypeId, string InstanceId,
    string ResourceId, double Used, double Limit, int SkillTypeId, IReadOnlyList<string> Dependencies);

public sealed record EveOrdinarySkillOrigin(EveFitInstance Target, EveFitInstance Skill,
    int AttributeId, int LevelAttributeId, EveFitInstanceValue RequiredSkill, EveFitInstanceValue RequiredLevel,
    EveAttributeMetadata SkillDefinition, EveAttributeMetadata LevelDefinition,
    EveFitInstanceValue SkillLevel, EveAttributeMetadata SkillLevelDefinition);

public sealed record EveOrdinarySkillDiagnostic(EveFitInstanceDiagnostic Diagnostic, string Code,
    string Message, string InstanceId, EveOrdinarySkillDetails Details, EveOrdinarySkillOrigin Origin);

internal static class EveOrdinarySkillDiagnostics
{
    internal static IReadOnlyList<EveOrdinarySkillDiagnostic> Project(EveFitInstancePlan plan)
    {
        var result = new List<EveOrdinarySkillDiagnostic>();
        var instances = plan.Instances.ToDictionary(i => i.Id, StringComparer.Ordinal);
        var definitions = plan.Definitions.ToDictionary(d => d.Record.Id);
        foreach (var diagnostic in plan.Diagnostics)
        {
            var target = instances[diagnostic.InstanceId];
            var skillId = "skill." + diagnostic.SkillTypeId.ToString(CultureInfo.InvariantCulture);
            var skill = instances[skillId];
            // Admission already guarantees a unique required-skill pair and its reachable skill instance.
            var pair = new[] { (182, 277), (183, 278), (184, 279), (1285, 1286),
                (1289, 1287), (1290, 1288) }.First(p => target.Attributes.TryGetValue(p.Item1, out var value)
                    && value.Value == diagnostic.SkillTypeId);
            var details = new EveOrdinarySkillDetails(diagnostic.Path, target.TypeId, diagnostic.InstanceId,
                "skill_level", diagnostic.ActualLevel, diagnostic.RequiredLevel, diagnostic.SkillTypeId,
                Array.AsReadOnly(new[] { target.Id, skill.Id }));
            var origin = new EveOrdinarySkillOrigin(target, skill, pair.Item1, pair.Item2,
                target.Attributes[pair.Item1], target.Attributes[pair.Item2], definitions[pair.Item1],
                definitions[pair.Item2], skill.Attributes[280], definitions[280]);
            var message = string.Create(CultureInfo.InvariantCulture,
                $"{diagnostic.InstanceId} requires {diagnostic.SkillTypeId} level {diagnostic.RequiredLevel}.");
            result.Add(new(diagnostic, "SKILL_REQUIRED", message, diagnostic.InstanceId, details, origin));
        }
        return result.AsReadOnly();
    }
}
