using NEngine.Kernel.Runtime;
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

namespace NEngine.Rules.Eve.Combat.Cycles;

internal readonly record struct CycleReadout(bool Active, long ReadyUs, long Activations)
{
    internal static CycleReadout Read(ModuleContext context, ModuleKind kind, EntityId entity)
    {
        switch (kind)
        {
            case ModuleKind.Turret: case ModuleKind.Missile:
                var t = context.Api<TurretApi>(EveModules.Id(EveModule.Turrets)).Read(entity);
                return new(t.Active, t.ReadyAtUs, t.Activations);
            case ModuleKind.LocalRepair: case ModuleKind.RemoteRepair:
                var r = context.Api<RepairApi>(EveModules.Id(EveModule.Repairs)).Read(entity);
                return new(r.Active, r.ReadyAtUs, r.Activations);
            case ModuleKind.Neutralizer:
                var n = context.Api<NeutralizerApi>(EveModules.Id(EveModule.Neutralizers)).Read(entity);
                return new(n.Active, n.ReadyAtUs, n.Activations);
            case ModuleKind.Nos:
                var nos = context.Api<NosApi>(EveModules.Id(EveModule.Nos)).Read(entity);
                return new(nos.Active, nos.ReadyAtUs, nos.Activations);
            case ModuleKind.Injection:
                var i = context.Api<InjectionApi>(EveModules.Id(EveModule.Injection)).Read(entity);
                return new(i.Active, i.ReadyAtUs, i.Activations);
            case ModuleKind.Ecm:
                var e = context.Api<EcmApi>(EveModules.Id(EveModule.Ecm)).Read(entity);
                return new(e.Active, e.ReadyAtUs, e.Activations);
            case ModuleKind.SensorDamp:
                var d = context.Api<DampApi>(EveModules.Id(EveModule.Damp)).Read(entity);
                return new(d.Active, d.ReadyAtUs, d.Activations);
            case ModuleKind.TrackingDisruption:
                var td = context.Api<DisruptionApi>(EveModules.Id(EveModule.Disruption)).Read(entity);
                return new(td.Active, td.ReadyAtUs, td.Activations);
            case ModuleKind.WarpDisruption:
                var w = context.Api<WarpApi>(EveModules.Id(EveModule.Warp)).Read(entity);
                return new(w.Active, w.ReadyAtUs, w.Activations);
            case ModuleKind.StasisWeb:
                var web = context.Api<WebApi>(EveModules.Id(EveModule.Web)).Read(entity);
                return new(web.Active, web.ReadyAtUs, web.Activations);
            case ModuleKind.TargetPainter:
                var p = context.Api<PainterApi>(EveModules.Id(EveModule.Painter)).Read(entity);
                return new(p.Active, p.ReadyAtUs, p.Activations);
            case ModuleKind.RemoteCapacitor:
                var c = context.Api<RemoteCapacitorApi>(EveModules.Id(EveModule.RemoteCapacitor)).Read(entity);
                return new(c.Active, c.ReadyAtUs, c.Activations);
            default: throw new InvalidOperationException("Unadmitted cycle owner.");
        }
    }
}
