using NEngine.Rules.Eve.Combat;

namespace NEngine.Admission.Combat;

public static partial class CombatAdmission
{
    private static CombatAdmissionError Module(CombatModuleInput m, string shipId, int shipOrdinal,
        Dictionary<string, int> shipIndex, ulong seed, out FittedModule module)
    {
        module = default;
        if (m.CycleUs <= 0 || !NonNegative(m.CapacitorCost) || !NonNegative(m.Range))
            return CombatAdmissionError.Value;
        var target = -1;
        if (m.Kind == ModuleKind.Turret)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (!NonNegative(m.Damage) || !Positive(m.Tracking) || !Positive(m.SignatureResolution)
                || !NonNegative(m.Falloff) || !Profile(m.Profile))
                return CombatAdmissionError.Value;
            // Frozen AmmunitionSystem/ReloadSystem definitions: a fitted turret always uses charges.
            if (m.AmmoPerActivation <= 0 || m.Ammo < 0 || m.ReloadCapacity < m.AmmoPerActivation
                || m.Ammo > m.ReloadCapacity || m.ReloadDurationUs <= 0 || m.ReloadReserve < 0)
                return CombatAdmissionError.Ammunition;
        }
        else if (m.Target is not null || !Positive(m.RepairAmount) || m.Ammo != 0 || m.AmmoPerActivation != 0)
            return CombatAdmissionError.Value;
        var key = m.Kind != ModuleKind.Turret ? null : SampleKeyCompiler.Compile([
            new("domain", Text: TurretSampleDomain), new("seed", Unsigned: seed), new("source", Text: shipId),
            new("ability", Text: m.Id), new("target", Text: m.Target!),
        ], "ordinal");
        module = new FittedModule(m.Id, shipOrdinal, m.Kind, m.Active, target, m.Damage, m.CycleUs, m.Range,
            m.CapacitorCost, m.Profile, m.Tracking, m.SignatureResolution, m.Falloff, m.Ammo, m.AmmoPerActivation,
            m.ReloadCapacity, m.ReloadDurationUs, m.AutomaticReload, m.ReloadReserve, m.RepairLayer, m.RepairAmount,
            m.RepairAtEnd, key);
        return CombatAdmissionError.None;
    }

    /// <summary>Profiles arrive normalized (frozen DamageProfile.Normalize); admission only checks the shape.</summary>
    private static bool Profile(DamageVector p) => NonNegativeVector(p) && p.Total > 0;
}
