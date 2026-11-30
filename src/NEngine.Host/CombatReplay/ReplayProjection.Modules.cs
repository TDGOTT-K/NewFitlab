using NEngine.Dogma.Fit;
using System.Diagnostics;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Damp;
using NEngine.Rules.Eve.Combat.Disruption;
using NEngine.Rules.Eve.Combat.Ecm;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Injection;
using NEngine.Rules.Eve.Combat.Neutralizers;
using NEngine.Rules.Eve.Combat.Nos;
using NEngine.Rules.Eve.Combat.Painter;
using NEngine.Rules.Eve.Combat.RemoteCapacitor;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Warp;
using NEngine.Rules.Eve.Combat.Web;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayProjection
{
    private readonly Dictionary<string, string?> blocked = new(StringComparer.Ordinal);

    private readonly record struct ModuleProjectionSlot(string Path, NEngine.Dogma.Fit.ModuleState InitialModuleState,
        string InitialState, string? InitialTarget, int? ChargeTypeId, int? InitialCharges, EntityId Entity,
        bool HasEntity, int ThermalIndex, ThermalMember? Thermal, bool CanOverload, string BlockedKey);

    // Reporting only: read once outside Step from admitted runtime and initialized projection metadata.
    internal (int Slots, int RuntimeModules, int MatchedSlots, int DroneWeapons) ModuleProjectionCounts
    {
        get
        {
            var drones = 0;
            foreach (var module in runtime.Definition.Modules)
                if (module.IsDroneWeapon) drones++;
            return (moduleSlots.Sum(slots => slots.Length), runtime.Definition.Modules.Length,
                moduleSlots.Sum(slots => slots.Count(slot => slot.HasEntity)), drones);
        }
    }

    private ModuleProjectionSlot[][] BuildModuleSlots()
    {
        var definition = runtime.Definition;
        var entityByPath = new Dictionary<string, EntityId>[definition.Ships.Length];
        for (var s = 0; s < entityByPath.Length; s++)
            entityByPath[s] = new(StringComparer.Ordinal);
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            var module = definition.Modules[m];
            if (!module.IsDroneWeapon) entityByPath[module.Ship][module.Id] = definition.Module(m);
        }
        var initialByShip = setup.InitialState.Ships.ToDictionary(s => s.Id, StringComparer.Ordinal);
        var result = new ModuleProjectionSlot[definition.Ships.Length][];
        for (var s = 0; s < result.Length; s++)
        {
            var ship = definition.Ships[s];
            var initial = initialByShip[ship.Id];
            var initialByPath = initial.Modules.ToDictionary(m => m.Path, StringComparer.Ordinal);
            var thermalInput = ship.Fitted?.Thermal;
            var thermalByPath = new Dictionary<string, int>(StringComparer.Ordinal);
            if (thermalInput is not null)
                for (var t = 0; t < thermalInput.Members.Length; t++)
                    thermalByPath[thermalInput.Members[t].Path] = t;
            var fit = setup.Fits[ship.Id];
            var slots = new List<ModuleProjectionSlot>();
            foreach (var item in fit.Items)
            {
                if (item.Kind != ItemKind.Module) continue;
                var path = item.Path!;
                var hasEntity = entityByPath[s].TryGetValue(path, out var entity);
                var thermalIndex = thermalByPath.GetValueOrDefault(path, -1);
                var member = thermalIndex < 0 ? null : thermalInput!.Members[thermalIndex];
                var charges = initial.Supplies.TryGetValue(path, out var supply) ? supply.Loaded : (int?)null;
                var chargeTypeId = item.Other >= 0 ? fit.Items[item.Other].TypeId : (int?)null;
                slots.Add(new(path, item.State, item.State.ToString().ToLowerInvariant(), initialByPath[path].TargetId,
                    chargeTypeId, charges, entity, hasEntity, thermalIndex, member,
                    hasEntity && thermal.CanOverload(entity), ship.Id + "/" + path));
            }
            result[s] = slots.ToArray();
        }
        return result;
    }

    private IReadOnlyList<ReplayModule> Modules(int ship)
    {
        var shipEntity = runtime.Definition.Ship(ship);
        var slots = moduleSlots[ship];
        var result = new List<ReplayModule>(slots.Length);
        var measure = MeasureModules;
        var startedAt = measure is null ? 0 : Stopwatch.GetTimestamp();
        var allocatedBefore = measure is null ? 0 : GC.GetAllocatedBytesForCurrentThread();
        foreach (var slot in slots)
        {
            var state = slot.InitialState;
            var charges = slot.InitialCharges;
            long? start = null, cycle = null;
            var target = slot.InitialTarget;
            ReplayReload? reload = null;
            var desired = false;
            var repeat = true;
            var cycling = false;
            var deactivating = false;
            var moduleThermal = slot.ThermalIndex < 0 ? (ThermalRow?)null
                : thermal.Read(shipEntity, slot.ThermalIndex);
            var canOverload = slot.CanOverload;
            if (slot.HasEntity && runtime.Definition.ModuleOf(slot.Entity).Kind == ModuleKind.MicroJumpDrive)
            {
                var drive = fitted.Resolve(slot.Entity);
                var jump = Api<NEngine.Rules.Eve.Combat.Space.MicroJumpApi>(EveModule.Space).Read(slot.Entity);
                repeat = false;
                desired = cycling = jump.Spooling;
                state = cycling ? "active" : drive.Online ? "online" : "offline";
                cycle = drive.CycleUs;
                start = cycling ? jump.StartedAtUs : null;
            }
            else if (slot.HasEntity && runtime.Definition.ModuleOf(slot.Entity).Kind == ModuleKind.Smartbomb)
            {
                var module = fitted.Resolve(slot.Entity);
                var paid = Api<NEngine.Rules.Eve.Combat.Space.SmartbombApi>(EveModule.Space).Read(slot.Entity);
                repeat = false;
                desired = cycling = paid.EndUs > runtime.World.TimeUs;
                state = cycling ? "active" : module.Online ? "online" : "offline";
                cycle = module.CycleUs;
                start = cycling ? paid.StartUs : null;
            }
            else if (slot.HasEntity)
            {
                var module = fitted.Resolve(slot.Entity);
                var row = ModuleState(module, slot.Entity);
                var control = Api<NEngine.Rules.Eve.Combat.Cycles.CycleControlApi>(
                    ControlOwner(module.Kind)).Read(slot.Entity);
                desired = control.DesiredActive;
                repeat = control.AutoRepeat;
                cycling = row.Active && control.EndUs > runtime.World.TimeUs;
                deactivating = cycling && (!desired || !repeat);
                var appliedOverload = canOverload ? moduleThermal?.Applied == true
                    : slot.InitialModuleState == NEngine.Dogma.Fit.ModuleState.Overload;
                state = row.Active ? appliedOverload ? "overload" : "active"
                    : slot.InitialModuleState == NEngine.Dogma.Fit.ModuleState.Offline ? "offline" : "online";
                cycle = module.CycleUs;
                start = cycling ? control.StartUs : null;
                target = row.Active && row.Target >= 0 ? runtime.Definition.Ships[row.Target].Id : null;
                if (module.Kind is ModuleKind.Turret or ModuleKind.Missile)
                {
                    var weapon = Api<TurretApi>(EveModule.Turrets).Read(slot.Entity);
                    charges = weapon.Ammo;
                    if (weapon.ReloadDueUs >= 0)
                        reload = new(weapon.ReloadDueUs - module.ReloadDurationUs, weapon.ReloadDueUs,
                            module.ReloadChargeTypeId);
                }
                else if (module.Kind == ModuleKind.Injection)
                    charges = Api<InjectionApi>(EveModule.Injection).Read(slot.Entity).Ammo;
            }
            if (moduleThermal?.BurnedAtUs >= 0) state = "burnedOut";
            result.Add(new(slot.Path, state, target, start, cycle, slot.ChargeTypeId, charges, reload, null,
                moduleThermal is { } tr ? 1 - tr.Hitpoints / slot.Thermal!.Capacity : null,
                blocked.GetValueOrDefault(slot.BlockedKey), desired, repeat, cycling, deactivating,
                canOverload ? moduleThermal?.Requested : null, canOverload ? moduleThermal?.Applied : null,
                moduleThermal is { } burn ? burn.BurnedAtUs >= 0 : null,
                moduleThermal?.Hitpoints, slot.Thermal?.Capacity, canOverload));
        }
        var projected = result.AsReadOnly();
        if (measure is not null)
            measure(Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds,
                GC.GetAllocatedBytesForCurrentThread() - allocatedBefore, slots.Length);
        return projected;
    }

    private static EveModule ControlOwner(ModuleKind kind) => kind switch
    {
        ModuleKind.Turret or ModuleKind.Missile => EveModule.Turrets,
        ModuleKind.LocalRepair or ModuleKind.RemoteRepair => EveModule.Repairs,
        ModuleKind.Neutralizer => EveModule.Neutralizers, ModuleKind.Nos => EveModule.Nos,
        ModuleKind.Injection => EveModule.Injection, ModuleKind.Ecm => EveModule.Ecm,
        ModuleKind.SensorDamp => EveModule.Damp, ModuleKind.TrackingDisruption => EveModule.Disruption,
        ModuleKind.WarpDisruption => EveModule.Warp, ModuleKind.StasisWeb => EveModule.Web,
        ModuleKind.TargetPainter => EveModule.Painter, ModuleKind.RemoteCapacitor => EveModule.RemoteCapacitor,
        _ => throw new InvalidOperationException("Unadmitted cycle owner."),
    };

    private (bool Active, long Ready, long Activations, int Target) ModuleState(FittedModule m, EntityId e)
    {
        switch (m.Kind)
        {
            case ModuleKind.Turret: case ModuleKind.Missile:
                var t = Api<TurretApi>(EveModule.Turrets).Read(e);
                return (t.Active, t.ReadyAtUs, t.Activations, t.Target);
            case ModuleKind.LocalRepair: case ModuleKind.RemoteRepair:
                var r = Api<RepairApi>(EveModule.Repairs).Read(e);
                return (r.Active, r.ReadyAtUs, r.Activations, m.Target);
            case ModuleKind.Neutralizer:
                var n = Api<NeutralizerApi>(EveModule.Neutralizers).Read(e);
                return (n.Active, n.ReadyAtUs, n.Activations, m.Target);
            case ModuleKind.Nos:
                var nos = Api<NosApi>(EveModule.Nos).Read(e);
                return (nos.Active, nos.ReadyAtUs, nos.Activations, m.Target);
            case ModuleKind.RemoteCapacitor:
                var c = Api<RemoteCapacitorApi>(EveModule.RemoteCapacitor).Read(e);
                return (c.Active, c.ReadyAtUs, c.Activations, m.Target);
            case ModuleKind.Injection:
                var i = Api<InjectionApi>(EveModule.Injection).Read(e);
                return (i.Active, i.ReadyAtUs, i.Activations, m.Target);
            case ModuleKind.Ecm:
                var ecm = Api<EcmApi>(EveModule.Ecm).Read(e);
                return (ecm.Active, ecm.ReadyAtUs, ecm.Activations, m.Target);
            case ModuleKind.SensorDamp:
                var d = Api<DampApi>(EveModule.Damp).Read(e);
                return (d.Active, d.ReadyAtUs, d.Activations, m.Target);
            case ModuleKind.TrackingDisruption:
                var td = Api<DisruptionApi>(EveModule.Disruption).Read(e);
                return (td.Active, td.ReadyAtUs, td.Activations, m.Target);
            case ModuleKind.WarpDisruption:
                var w = Api<WarpApi>(EveModule.Warp).Read(e);
                return (w.Active, w.ReadyAtUs, w.Activations, m.Target);
            case ModuleKind.StasisWeb:
                var web = Api<WebApi>(EveModule.Web).Read(e);
                return (web.Active, web.ReadyAtUs, web.Activations, m.Target);
            case ModuleKind.TargetPainter:
                var p = Api<PainterApi>(EveModule.Painter).Read(e);
                return (p.Active, p.ReadyAtUs, p.Activations, m.Target);
            default: throw new InvalidOperationException("Unadmitted module kind.");
        }
    }
}
