using NEngine.Kernel.Determinism;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Admission.Combat;

public static partial class CombatAdmission
{
    /// <summary>
    /// One fitted module. The kind switch is exhaustive: a kind with no owning module is rejected here, so it
    /// can never be admitted and then silently skipped at runtime. Fields of other kinds must stay at their
    /// defaults, so an input cannot carry values that look meaningful but are ignored.
    /// </summary>
    private static FittedModule Module(AdmissionReader read, CombatModuleInput m, string shipId, int ship,
        Dictionary<string, int> shipIndex, ulong seed)
    {
        read.Scope($"ships[{shipId}].modules[{m.Id}]");
        var kind = read.Defined(m.Kind, "kind");
        var cycle = read.Integer(m.CycleUs, "cycleUs", AdmissionReader.MinCycleUs, AdmissionReader.MaxDurationUs,
            CombatAdmissionError.Value);
        var cost = read.Number(m.CapacitorCost, "capacitorCost");
        var range = read.Number(m.Range, "range");
        return kind switch
        {
            ModuleKind.Turret => Turret(read, m, shipId, ship, shipIndex, seed, cycle, cost, range),
            ModuleKind.LocalRepair => LocalRepair(read, m, ship, cycle, cost, range),
            _ => default,
        };
    }

    private static FittedModule Turret(AdmissionReader read, CombatModuleInput m, string shipId, int ship,
        Dictionary<string, int> shipIndex, ulong seed, long cycle, double cost, double range)
    {
        var target = -1;
        read.Require(m.Target is not null && shipIndex.TryGetValue(m.Target, out target) && target != ship,
            CombatAdmissionError.Target, "target");
        var damage = read.Number(m.Damage, "damage");
        var profile = read.Profile(m.Profile, "profile");
        var tracking = read.Positive(m.Tracking, "tracking");
        var resolution = read.Positive(m.SignatureResolution, "signatureResolution");
        var falloff = read.Number(m.Falloff, "falloff");
        // Frozen AmmunitionSystem/ReloadSystem.ValidateDefinition: a fitted turret always uses charges.
        const CombatAdmissionError ammo = CombatAdmissionError.Ammunition;
        var capacity = read.Integer(m.ReloadCapacity, "reloadCapacity", 1, AdmissionReader.MaxCharges, ammo);
        var perActivation = read.Integer(m.AmmoPerActivation, "ammoPerActivation", 1, capacity, ammo);
        var loaded = read.Integer(m.Ammo, "ammo", 0, capacity, ammo);
        var reserve = read.Integer(m.ReloadReserve, "reloadReserve", 0, AdmissionReader.MaxCharges, ammo);
        var reload = read.Integer(m.ReloadDurationUs, "reloadDurationUs", 1, AdmissionReader.MaxDurationUs, ammo);
        RepairFieldsUnused(read, m);
        if (read.Failed) return default;
        var key = SampleKeyCompiler.Compile([
            new("domain", Text: TurretSampleDomain), new("seed", Unsigned: seed), new("source", Text: shipId),
            new("ability", Text: m.Id), new("target", Text: m.Target!),
        ], "ordinal");
        return new FittedModule(m.Id, ship, ModuleKind.Turret, m.Active, target, damage, cycle, range, cost, profile,
            tracking, resolution, falloff, (int)loaded, (int)perActivation, (int)capacity, reload, m.AutomaticReload,
            (int)reserve, default, 0, false, key);
    }

    private static FittedModule LocalRepair(AdmissionReader read, CombatModuleInput m, int ship, long cycle,
        double cost, double range)
    {
        read.Require(m.Target is null, CombatAdmissionError.Target, "target");
        read.Require(m.RepairLayer is not null, CombatAdmissionError.Value, "repairLayer");
        var layer = read.Defined(m.RepairLayer ?? default, "repairLayer");
        var amount = read.Positive(m.RepairAmount, "repairAmount");
        TurretFieldsUnused(read, m);
        return new FittedModule(m.Id, ship, ModuleKind.LocalRepair, m.Active, -1, 0, cycle, range, cost, default, 0, 0,
            0, 0, 0, 0, 0, false, 0, layer, amount, m.RepairAtEnd, null);
    }

    private static void TurretFieldsUnused(AdmissionReader read, CombatModuleInput m) => read.Require(
        m.Damage == 0 && m.Profile == default && m.Tracking == 0 && m.SignatureResolution == 0 && m.Falloff == 0
        && m.Ammo == 0 && m.AmmoPerActivation == 0 && m.ReloadCapacity == 0 && m.ReloadDurationUs == 0
        && !m.AutomaticReload && m.ReloadReserve == 0, CombatAdmissionError.Value, "turretFields");

    private static void RepairFieldsUnused(AdmissionReader read, CombatModuleInput m) => read.Require(
        m.RepairLayer is null && m.RepairAmount == 0 && !m.RepairAtEnd, CombatAdmissionError.Value,
        "repairFields");
}
