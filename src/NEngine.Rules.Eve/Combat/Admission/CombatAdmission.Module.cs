using NEngine.Kernel.Admission;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError Module(CombatModuleInput m, string shipId, int shipOrdinal,
        Dictionary<string, int> shipIndex, ulong seed, out FittedModule module, bool drone = false,
        int droneOrdinal = -1)
    {
        module = default;
        if (!Enum.IsDefined(m.Kind) || !Enum.IsDefined(m.RepairLayer)) return CombatAdmissionError.Value;
        if (m.CycleUs <= 0 || !NonNegative(m.CapacitorCost) || !NonNegative(m.Range))
            return CombatAdmissionError.Value;
        var target = -1;
        var profile = default(DamageVector);
        if ((m.Kind == ModuleKind.Missile) != (m.Missile is not null)) return CombatAdmissionError.Value;
        if ((m.Kind == ModuleKind.Neutralizer) != (m.Neutralizer is not null)) return CombatAdmissionError.Value;
        if ((m.Kind == ModuleKind.Nos) != (m.Nos is not null)) return CombatAdmissionError.Value;
        if ((m.Kind == ModuleKind.RemoteCapacitor) != (m.RemoteCapacitor is not null))
            return CombatAdmissionError.Value;
        if ((m.Kind == ModuleKind.Injection) != (m.Injection is not null)) return CombatAdmissionError.Value;
        if ((m.Kind == ModuleKind.Ecm) != (m.Ecm is not null)) return CombatAdmissionError.Value;
        if ((m.Kind == ModuleKind.SensorDamp) != (m.Damp is not null)) return CombatAdmissionError.Value;
        if ((m.Kind == ModuleKind.WarpDisruption) != (m.Warp is not null)) return CombatAdmissionError.Value;
        if ((m.Kind == ModuleKind.TrackingDisruption) != (m.Disruption is not null)
            || (m.StopAtUs is not null && m.Kind is not
                (ModuleKind.TrackingDisruption or ModuleKind.WarpDisruption
                    or ModuleKind.StasisWeb or ModuleKind.TargetPainter)))
            return CombatAdmissionError.Value;
        if ((m.Kind == ModuleKind.StasisWeb) != (m.WebPercent is not null)) return CombatAdmissionError.Value;
        if ((m.Kind == ModuleKind.TargetPainter) != (m.PainterPercent is not null)) return CombatAdmissionError.Value;
        if (m.Missile is { } flight && (!Positive(flight.MaxVelocity) || !Positive(flight.FlightSeconds)
            || flight.FlightSeconds < 0.000001 || flight.FlightSeconds > 3600
            || !Positive(flight.Mass) || !Positive(flight.Agility)
            || !Positive(flight.Mass * flight.Agility / 1_000_000) || !Positive(flight.ExplosionRadius)
            || !Positive(flight.ExplosionVelocity) || !Positive(flight.ReductionFactor)
            || !NonNegative(flight.LaunchRadius)
            || flight.FlightSeconds + flight.LaunchRadius / flight.MaxVelocity > 1e9
            || !double.IsFinite(flight.MaxVelocity * (flight.FlightSeconds + 1) + flight.LaunchRadius)))
            return CombatAdmissionError.Value;
        if (m.Kind is ModuleKind.Turret or ModuleKind.Missile)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (!NonNegative(m.Damage) || !NormalizeProfile(m.Profile, out profile)
                || (m.Kind == ModuleKind.Turret && (!Positive(m.Tracking) || !Positive(m.SignatureResolution)
                    || !NonNegative(m.Falloff))))
                return CombatAdmissionError.Value;
            // Existing AmmunitionSystem/ReloadSystem contract: fitted turrets and launchers use charges.
            if (drone ? m.Kind != ModuleKind.Turret || m.Active || m.CapacitorCost != 0 || m.Ammo != 0
                || m.AmmoPerActivation != 0 || m.ReloadCapacity != 0 || m.ReloadDurationUs != 0
                || m.AutomaticReload || m.ReloadReserve != 0
                : m.AmmoPerActivation <= 0 || m.Ammo < 0 || m.ReloadCapacity < m.AmmoPerActivation
                || m.Ammo > m.ReloadCapacity || m.ReloadDurationUs <= 0 || m.ReloadReserve < 0)
                return CombatAdmissionError.Ammunition;
        }
        else if (m.Kind == ModuleKind.Neutralizer)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (!Positive(m.Neutralizer!.Amount) || !NonNegative(m.Neutralizer.Falloff)
                || m.Range + 3 * m.Neutralizer.Falloff > 1e9 || m.Ammo != 0 || m.AmmoPerActivation != 0)
                return CombatAdmissionError.Value;
        }
        else if (m.Kind == ModuleKind.RemoteCapacitor)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (m.Ammo != 0 || m.AmmoPerActivation != 0 || m.ReloadCapacity != 0 || m.ReloadDurationUs != 0
                || m.AutomaticReload || m.ReloadReserve != 0) return CombatAdmissionError.Ammunition;
        }
        else if (m.Kind == ModuleKind.Nos)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (!Positive(m.Nos!.Amount) || !NonNegative(m.Nos.Falloff)
                || m.Range + 3 * m.Nos.Falloff > 1e9 || m.Ammo != 0 || m.AmmoPerActivation != 0)
                return CombatAdmissionError.Value;
        }
        else if (m.Kind == ModuleKind.Ecm)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            var p = m.Ecm!;
            if (!NonNegative(p.Radar) || !NonNegative(p.Ladar) || !NonNegative(p.Magnetometric)
                || !NonNegative(p.Gravimetric) || p.Radar + p.Ladar + p.Magnetometric + p.Gravimetric == 0
                || !NonNegative(p.Falloff) || m.Range + 3 * p.Falloff > 1e9
                || m.Ammo != 0 || m.AmmoPerActivation != 0 || m.AutomaticReload || m.ReloadReserve != 0)
                return CombatAdmissionError.Value;
        }
        else if (m.Kind == ModuleKind.TrackingDisruption)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            var p = m.Disruption!;
            if (!double.IsFinite(p.Tracking) || p.Tracking is <= -100 or >= 0
                || !double.IsFinite(p.Optimal) || p.Optimal is <= -100 or >= 0
                || !double.IsFinite(p.Falloff) || p.Falloff is <= -100 or >= 0
                || m.Ammo != 0 || m.AmmoPerActivation != 0 || m.AutomaticReload || m.ReloadReserve != 0
                || m.StopAtUs is < 0 or > 3600_000_000L
                || (m.StopAtUs is { } stop && stop % 1_000_000 != 0)) return CombatAdmissionError.Value;
        }
        else if (m.Kind == ModuleKind.TargetPainter)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (!Positive(m.PainterPercent!.Value) || m.PainterPercent > 1e9
                || m.Ammo != 0 || m.AmmoPerActivation != 0 || m.AutomaticReload || m.ReloadReserve != 0
                || m.StopAtUs is not > 0 or > 3600_000_000L || m.StopAtUs.Value % 1_000_000 != 0)
                return CombatAdmissionError.Value;
        }
        else if (m.Kind == ModuleKind.StasisWeb)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (!double.IsFinite(m.WebPercent!.Value) || m.WebPercent is <= -100 or >= 0
                || m.Ammo != 0 || m.AmmoPerActivation != 0 || m.AutomaticReload || m.ReloadReserve != 0
                || m.StopAtUs is not > 0 or > 3600_000_000L || m.StopAtUs.Value % 1_000_000 != 0)
                return CombatAdmissionError.Value;
        }
        else if (m.Kind == ModuleKind.WarpDisruption)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (m.Warp!.Strength is < 1 or > 1_000_000_000
                || m.Ammo != 0 || m.AmmoPerActivation != 0 || m.AutomaticReload || m.ReloadReserve != 0
                || m.StopAtUs is < 0 or > 3600_000_000L
                || (m.StopAtUs is { } stop && stop % 1_000_000 != 0)) return CombatAdmissionError.Value;
        }
        else if (m.Kind == ModuleKind.SensorDamp)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (m.Ammo != 0 || m.AmmoPerActivation != 0 || m.AutomaticReload || m.ReloadReserve != 0)
                return CombatAdmissionError.Value;
        }
        else if (m.Kind == ModuleKind.Injection)
        {
            if (m.Target is not null || !Positive(m.Injection!.Amount) || m.Injection.Amount > 1e9
                || m.Ammo < 0 || m.Ammo > m.ReloadCapacity || m.ReloadCapacity is < 1 or > 100000
                || m.AmmoPerActivation != 1 || m.AutomaticReload || m.ReloadReserve != 0
                || m.CapacitorCost != 0 || m.Range != 0 || m.ReloadDurationUs <= 0)
                return CombatAdmissionError.Ammunition;
        }
        else if (m.Kind == ModuleKind.RemoteRepair)
        {
            if (m.Target is null || !shipIndex.TryGetValue(m.Target, out target) || target == shipOrdinal)
                return CombatAdmissionError.Target;
            if (!Positive(m.RepairAmount) || m.RepairAmountSlot < 0 || !NonNegative(m.Falloff)
                || m.Range + 3 * m.Falloff > 1e9 || m.Ammo != 0 || m.AmmoPerActivation != 0
                || m.ReloadCapacity != 0 || m.ReloadDurationUs != 0 || m.AutomaticReload || m.ReloadReserve != 0)
                return CombatAdmissionError.Value;
        }
        else if (m.Target is not null || !Positive(m.RepairAmount) || m.Ammo != 0 || m.AmmoPerActivation != 0)
            return CombatAdmissionError.Value;
        var key = m.Kind is ModuleKind.LocalRepair or ModuleKind.Neutralizer or ModuleKind.Nos
            or ModuleKind.Injection or ModuleKind.Ecm or ModuleKind.SensorDamp or ModuleKind.TrackingDisruption
            or ModuleKind.StasisWeb or ModuleKind.TargetPainter or ModuleKind.RemoteRepair or ModuleKind.RemoteCapacitor
            or ModuleKind.WarpDisruption
            ? null : SampleKeyCompiler.Compile([
            new("domain", Text: m.Kind == ModuleKind.Turret ? TurretSampleDomain : "missile-lifetime-v1"),
            new("seed", Unsigned: seed), new("source", Text: shipId),
            new("ability", Text: m.Id), new("target", Text: m.Target!),
        ], "ordinal");
        if (m.Kind == ModuleKind.Ecm)
            key = SampleKeyCompiler.Compile([
                new("version", Text: "sha256-canonical-v1"), new("seed", Unsigned: seed),
                new("source", Text: shipId), new("ability", Text: m.Id),
                new("rule", Text: "ecm"), new("target", Text: m.Target!),
            ], "ordinal");
        module = new FittedModule(m.Id, shipOrdinal, m.Kind, m.Active, target, m.Damage, m.CycleUs, m.Range,
            m.CapacitorCost, profile, m.Tracking, m.SignatureResolution, m.Falloff, m.Ammo, m.AmmoPerActivation,
            m.ReloadCapacity, m.ReloadDurationUs, m.AutomaticReload, m.ReloadReserve, m.RepairLayer, m.RepairAmount,
            m.RepairAtEnd, key, m.Missile, droneOrdinal, Neutralizer: m.Neutralizer, Nos: m.Nos,
            Injection: m.Injection, Ecm: m.Ecm, Damp: m.Damp, Disruption: m.Disruption,
            TurretSlots: m.TurretSlots, StopAtUs: m.StopAtUs, Warp: m.Warp, WebPercent: m.WebPercent,
            PainterPercent: m.PainterPercent, RepairAmountSlot: m.RepairAmountSlot, RemoteCapacitor: m.RemoteCapacitor,
            ReloadChargeTypeId: m.ReloadChargeTypeId);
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
