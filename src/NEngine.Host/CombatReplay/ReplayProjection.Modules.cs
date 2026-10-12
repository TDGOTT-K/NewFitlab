using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Damp;
using NEngine.Rules.Eve.Combat.Disruption;
using NEngine.Rules.Eve.Combat.Ecm;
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

    private IReadOnlyList<ReplayModule> Modules(int ship)
    {
        var id = runtime.Definition.Ships[ship].Id;
        var result = new List<ReplayModule>();
        foreach (var item in setup.Fits[id].Items)
        {
            if (item.Kind != ItemKind.Module) continue;
            var state = item.State.ToString().ToLowerInvariant();
            int? charges = null;
            long? start = null, cycle = null;
            var initial = setup.InitialState.Ships.Single(s => s.Id == id);
            string? target = initial.Modules.Single(m => m.Path == item.Path).TargetId;
            ReplayReload? reload = null;
            var charge = item.Other >= 0 ? setup.Fits[id].Items[item.Other].TypeId : (int?)null;
            if (initial.Supplies.TryGetValue(item.Path!, out var supply)) charges = supply.Loaded;
            for (var m = 0; m < runtime.Definition.Modules.Length; m++)
            {
                var module = Api<NEngine.Rules.Eve.Combat.Fitted.FittedApi>(EveModule.Fitted)
                    .Resolve(runtime.Definition.Module(m));
                if (module.Ship != ship || ModulePath(module) != item.Path || module.IsDroneWeapon) continue;
                var entity = runtime.Definition.Module(m);
                var row = ModuleState(module, entity);
                state = row.Active ? item.State == NEngine.Dogma.Fit.ModuleState.Overload ? "overload" : "active"
                    : item.State == NEngine.Dogma.Fit.ModuleState.Offline ? "offline" : "online";
                cycle = module.CycleUs;
                start = row.Active && row.Activations > 0 ? row.Ready - module.CycleUs : null;
                target = row.Target >= 0 ? runtime.Definition.Ships[row.Target].Id : null;
                if (module.Kind is ModuleKind.Turret or ModuleKind.Missile)
                {
                    var weapon = Api<TurretApi>(EveModule.Turrets).Read(entity);
                    charges = weapon.Ammo;
                    if (weapon.ReloadDueUs >= 0)
                        reload = new(weapon.ReloadDueUs - module.ReloadDurationUs, weapon.ReloadDueUs,
                            module.ReloadChargeTypeId);
                }
                else if (module.Kind == ModuleKind.Injection)
                    charges = Api<InjectionApi>(EveModule.Injection).Read(entity).Ammo;
            }
            result.Add(new(item.Path!, state, target, start, cycle, charge, charges, reload, null, null,
                blocked.GetValueOrDefault(id + "/" + item.Path)));
        }
        return result.AsReadOnly();
    }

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
