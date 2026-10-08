using NEngine.Kernel.Admission;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError Module(CombatModuleInput m, string shipId, int shipOrdinal,
        Dictionary<string, int> shipIndex, ulong seed, out FittedModule module)
    {
        module = default;
        if (!Enum.IsDefined(m.Kind) || !Enum.IsDefined(m.RepairLayer)) return CombatAdmissionError.Value;
        if (m.CycleUs <= 0 || !NonNegative(m.CapacitorCost) || !NonNegative(m.Range))
            return CombatAdmissionError.Value;
        var target = -1;
        var profile = default(DamageVector);
        if (m.Kind == ModuleKind.Turret)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (!NonNegative(m.Damage) || !Positive(m.Tracking) || !Positive(m.SignatureResolution)
                || !NonNegative(m.Falloff) || !NormalizeProfile(m.Profile, out profile))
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
            m.CapacitorCost, profile, m.Tracking, m.SignatureResolution, m.Falloff, m.Ammo, m.AmmoPerActivation,
            m.ReloadCapacity, m.ReloadDurationUs, m.AutomaticReload, m.ReloadReserve, m.RepairLayer, m.RepairAmount,
            m.RepairAtEnd, key);
        return CombatAdmissionError.None;
    }

    /// <summary>Frozen DamageProfile.Normalize, including finite weights whose sum overflows.</summary>
    private static bool NormalizeProfile(DamageVector p, out DamageVector normalized)
    {
        normalized = default;
        if (!NonNegativeVector(p)) return false;
        var sum = 0d + p.Em + p.Explosive + p.Kinetic + p.Thermal;
        if (sum == 0) return false;
        if (double.IsPositiveInfinity(sum))
        {
            var maximum = Math.Max(Math.Max(p.Em, p.Explosive), Math.Max(p.Kinetic, p.Thermal));
            p = new(p.Em / maximum, p.Explosive / maximum, p.Kinetic / maximum, p.Thermal / maximum);
            sum = 0d + p.Em + p.Explosive + p.Kinetic + p.Thermal;
        }
        normalized = new(p.Em / sum, p.Explosive / sum, p.Kinetic / sum, p.Thermal / sum);
        return true;
    }
}
