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
        var flightTimeMs = m.ExplosionDelayMs;
        if (m.Kind is ModuleKind.Turret or ModuleKind.Missile)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (!NonNegative(m.Damage) || !NormalizeProfile(m.Profile, out profile))
                return CombatAdmissionError.Value;
            if (m.Kind == ModuleKind.Turret && (!Positive(m.Tracking) || !Positive(m.SignatureResolution)
                || !NonNegative(m.Falloff))) return CombatAdmissionError.Value;
            if (m.Kind == ModuleKind.Missile && (!Positive(m.Mass) || !Positive(m.Agility)
                || !Positive(m.MaxVelocity) || !Positive(flightTimeMs) || !Positive(m.ExplosionRadius)
                || !Positive(m.ExplosionVelocity) || !Positive(m.DamageReductionFactor)))
                return CombatAdmissionError.Value;
            if (m.Kind == ModuleKind.Missile && (flightTimeMs > 1_800_000
                || !Positive(m.Mass * m.Agility / 1_000_000d)
                || !NonNegative(m.MaxVelocity * (flightTimeMs / 1000 + 1))))
                return CombatAdmissionError.Value;
            // Frozen AmmunitionSystem/ReloadSystem definitions: a fitted turret always uses charges.
            if (m.AmmoPerActivation <= 0 || m.Ammo < 0 || m.ReloadCapacity < m.AmmoPerActivation
                || m.Ammo > m.ReloadCapacity || m.ReloadDurationUs <= 0 || m.ReloadReserve < 0)
                return CombatAdmissionError.Ammunition;
        }
        else if (m.Target is not null || !Positive(m.RepairAmount) || m.Ammo != 0 || m.AmmoPerActivation != 0)
            return CombatAdmissionError.Value;
        var key = m.Kind is not (ModuleKind.Turret or ModuleKind.Missile) ? null : SampleKeyCompiler.Compile([
            new("domain", Text: m.Kind == ModuleKind.Missile ? "missile-flight-v1" : TurretSampleDomain),
            new("seed", Unsigned: seed), new("source", Text: shipId),
            new("ability", Text: m.Id), new("target", Text: m.Target!),
        ], "ordinal");
        module = new FittedModule(m.Id, shipOrdinal, m.Kind, m.Active, target, m.Damage, m.CycleUs, m.Range,
            m.CapacitorCost, profile, m.Tracking, m.SignatureResolution, m.Falloff, m.Ammo, m.AmmoPerActivation,
            m.ReloadCapacity, m.ReloadDurationUs, m.AutomaticReload, m.ReloadReserve, m.RepairLayer, m.RepairAmount,
            m.RepairAtEnd, key, m.Mass, m.Agility, m.MaxVelocity, flightTimeMs, m.ExplosionRadius,
            m.ExplosionVelocity, m.DamageReductionFactor);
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
