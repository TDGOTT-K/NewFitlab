using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Turrets;

namespace NEngine.Host;

/// <summary>Cold projection of existing combat APIs. Does not introduce combat mechanics.</summary>
public static class CombatCaseRunner
{
    private static readonly EveEvent[] SchemaV1Events =
    [
        EveEvent.Activated, EveEvent.ActivationFailed, EveEvent.AmmunitionConsumed, EveEvent.WeaponSampled,
        EveEvent.TurretResolved, EveEvent.ReloadStarted, EveEvent.ReloadCompleted, EveEvent.RepairScheduled,
        EveEvent.RepairApplied, EveEvent.RepairCancelled, EveEvent.DamageRequested, EveEvent.DamageAdjusted,
        EveEvent.LayeredDamageResolved,
    ];

    public static IReadOnlyDictionary<string, double> Run(CombatCase scenario)
    {
        var admitted = CombatAdmission.Compile(scenario.Input.Scenario());
        var session = admitted.Value
            ?? throw new InvalidDataException($"{admitted.Error}: {admitted.Location}");
        var definition = session.Definition;
        var simulation = new Simulation(session.Simulation);
        var defense = simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var capacitor = simulation.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        var turrets = simulation.Api<TurretApi>(EveModules.Id(EveModule.Turrets));
        var repairs = simulation.Api<RepairApi>(EveModules.Id(EveModule.Repairs));
        var result = new SortedDictionary<string, double>(StringComparer.Ordinal);
        var eventCounts = new Dictionary<EveEvent, int>();
        foreach (var time in scenario.ObserveAtUs)
        {
            simulation.AdvanceTo(time);
            foreach (var e in simulation.DrainEvents())
            {
                var kind = (EveEvent)e.Code;
                eventCounts[kind] = eventCounts.GetValueOrDefault(kind) + 1;
            }
            var prefix = time.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/";
            foreach (var kind in SchemaV1Events)
                result[prefix + "events/" + kind] = eventCounts.GetValueOrDefault(kind);
            for (var i = 0; i < definition.Ships.Length; i++)
            {
                var ship = definition.Ship(i);
                var hp = defense.Hitpoints(ship, time);
                var path = prefix + "ships/" + definition.Ships[i].Id + "/";
                result[path + "shield"] = hp.Shield;
                result[path + "armor"] = hp.Armor;
                result[path + "hull"] = hp.Hull;
                result[path + "capacitor"] = capacitor.Amount(ship, time);
            }
            for (var i = 0; i < definition.Modules.Length; i++)
            {
                var module = definition.Modules[i];
                var path = prefix + "modules/" + definition.Ships[module.Ship].Id + "/" + module.Id + "/";
                var entity = definition.Module(i);
                if (module.Kind == ModuleKind.Turret)
                {
                    var row = turrets.Read(entity);
                    result[path + "activations"] = row.Activations;
                    result[path + "ammo"] = row.Ammo;
                    result[path + "readyAtUs"] = row.ReadyAtUs;
                }
                else
                {
                    var row = repairs.Read(entity);
                    result[path + "activations"] = row.Activations;
                    result[path + "readyAtUs"] = row.ReadyAtUs;
                    result[path + "pendingDueUs"] = row.PendingDueUs;
                }
            }
        }
        return result;
    }
}
