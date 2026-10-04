using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;

namespace NEngine.Integration.Tests.NativeFitting.SkillReference;

internal static class SkillSources
{
    internal static object Project(EveFitInstancePlan plan) => new
    {
        plan.InputSha256, plan.Binding, plan.SubsetSha256, plan.SourceManifestSha256,
        plan.Diagnostics,
        Instances = plan.Instances.Select(i => new
        {
            i.Id, i.TypeId, i.CategoryId, RequiredSkills = i.RequiredSkills.ToArray(),
        }),
        SkillLevels = plan.Instances.Where(i => i.CategoryId == 16).Select(i => new
        {
            i.Id, i.TypeId, AttributeId = 280, i.Attributes[280].Value, i.Attributes[280].Origin,
            Source = Record(i.Attributes[280].Source),
            Definition = Record(plan.Definitions.Single(a => a.Record.Id == 280).Record),
        }),
        DiagnosticSources = plan.Diagnostics.Select(d =>
        {
            var target = plan.Instances.Single(i => i.Id == d.InstanceId);
            var pairs = new[] { (182, 277), (183, 278), (184, 279), (1285, 1286),
                (1289, 1287), (1290, 1288) };
            var pair = pairs.Single(p => target.Attributes.TryGetValue(p.Item1, out var v)
                && v.Value == d.SkillTypeId);
            return new
            {
                Diagnostic = d, TargetId = target.Id, target.TypeId, Target = Record(target.TypeSource!),
                Skill = Record(plan.Data.Types.Single(t => t.Record.Id == d.SkillTypeId).Record),
                SkillAttributeId = pair.Item1, LevelAttributeId = pair.Item2,
                RequiredSkill = Value(target.Attributes[pair.Item1]),
                RequiredLevel = Value(target.Attributes[pair.Item2]),
            };
        }),
        Pending = new { plan.Effects, plan.ChargeCompatibility, plan.ActivationApplicability,
            plan.Installation, plan.Resources },
    };

    private static object Value(EveFitInstanceValue value)
        => new { value.Value, value.Origin, Source = Record(value.Source) };
    // Complete raw records stay in probe sources-full.json; stable file/line identities are checked separately.
    internal static object Record(EveStaticRecord record) => new
    {
        record.Table, record.Id, record.Status,
        Sources = record.Sources.Select(s => new { s.File, s.Line }),
    };
}
