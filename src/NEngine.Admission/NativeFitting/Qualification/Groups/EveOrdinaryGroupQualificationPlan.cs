using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public sealed class EveOrdinaryHardpointMember
{
    internal EveOrdinaryHardpointMember(EveInstallationModule origin, EveTypeEffect marker,
        EveEffectMetadata source)
    { Origin = origin; MarkerReference = marker; MarkerSource = source; }
    public EveInstallationModule Origin { get; }
    public EveTypeEffect MarkerReference { get; }
    public EveEffectMetadata MarkerSource { get; }
}

public sealed class EveOrdinaryHardpointPlan
{
    internal EveOrdinaryHardpointPlan(string label, int attribute, EveOrdinaryHardpointMember[] members)
    { Label = label; AttributeId = attribute; Members = Array.AsReadOnly(members); }
    public string Label { get; }
    public int AttributeId { get; }
    public IReadOnlyList<EveOrdinaryHardpointMember> Members { get; }
}

public sealed class EveOrdinaryGroupRangePlan
{
    internal EveOrdinaryGroupRangePlan(int attribute, string code, EveInstallationModule[] members)
    { AttributeId = attribute; Code = code; Members = Array.AsReadOnly(members); }
    public int AttributeId { get; }
    public string Code { get; }
    public IReadOnlyList<EveInstallationModule> Members { get; }
}

public sealed class EveOrdinaryEquipmentGroupPlan
{
    internal EveOrdinaryEquipmentGroupPlan(int group, EveInstallationModule[] members)
    {
        GroupId = group;
        Ranges = Array.AsReadOnly(new EveOrdinaryGroupRangePlan[]
        {
            new(1544, "QUANTITY_LIMIT", members),
            new(978, "ONLINE_GROUP_LIMIT", members.Where(m => m.Module.Online).ToArray()),
            new(763, "ACTIVE_GROUP_LIMIT", members.Where(m => m.DeclaredState.Active).ToArray()),
        });
    }
    public int GroupId { get; }
    public IReadOnlyList<EveOrdinaryGroupRangePlan> Ranges { get; }
}

/// <summary>Concrete rule ranges retaining original installation, state and marker objects.</summary>
public sealed class EveOrdinaryGroupQualificationPlan
{
    private EveOrdinaryGroupQualificationPlan(EveOrdinaryHardpointPlan[] hardpoints,
        EveOrdinaryEquipmentGroupPlan[] groups)
    { Hardpoints = Array.AsReadOnly(hardpoints); Groups = Array.AsReadOnly(groups); }
    public IReadOnlyList<EveOrdinaryHardpointPlan> Hardpoints { get; }
    public IReadOnlyList<EveOrdinaryEquipmentGroupPlan> Groups { get; }

    internal static EveOrdinaryGroupQualificationPlan Create(EveInstallationValidationResult installation)
    {
        var modules = installation.Slots.Select(s => s.Origin).ToArray();
        var effects = installation.Instances.Data.Effects.ToDictionary(e => e.Record.Id);
        var hardpoints = new List<EveOrdinaryHardpointPlan>();
        foreach (var (marker, attribute, label) in new[] { (40, 101, "launcher"), (42, 102, "turret") })
        {
            var members = new List<EveOrdinaryHardpointMember>();
            foreach (var module in modules)
            {
                var reference = module.TypeDogma!.Effects.FirstOrDefault(e => e.EffectId == marker);
                if (reference is not null) members.Add(new(module, reference, effects[marker]));
            }
            hardpoints.Add(new(label, attribute, members.ToArray()));
        }
        var groups = modules.GroupBy(m => m.Module.GroupId)
            .Select(g => new EveOrdinaryEquipmentGroupPlan(g.Key, g.ToArray())).ToArray();
        return new(hardpoints.ToArray(), groups);
    }

    internal void AppendRoots(List<EveNativeQualificationRoot> roots)
    {
        foreach (var hardpoint in Hardpoints) roots.Add(new("ship", hardpoint.AttributeId));
        foreach (var group in Groups)
            foreach (var range in group.Ranges)
                foreach (var member in range.Members) roots.Add(new(member.Module.Id, range.AttributeId));
    }
}
