using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayProjection
{
    private readonly SortedDictionary<int, ActiveEffect> active = [];
    private bool EffectEvent(DomainEvent e, Dictionary<string, object?> details)
    {
        var module = runtime.Definition.ModuleOf(e.Subject);
        var key = e.Subject.Index;
        if (e.Code == (int)EveEvent.EffectStarted)
        {
            var old = active.GetValueOrDefault(key);
            var magnitude = new Dictionary<string, double>();
            switch (module.Kind)
            {
                case ModuleKind.StasisWeb: magnitude.Add("maxSpeed", module.WebPercent!.Value / 100); break;
                case ModuleKind.TargetPainter:
                    magnitude.Add("signatureRadius", module.PainterPercent!.Value / 100); break;
                case ModuleKind.WarpDisruption: magnitude.Add("warpStatus", module.Warp!.Strength); break;
                case ModuleKind.SensorDamp:
                    magnitude.Add("lockRange", module.Damp!.RangePercent / 100);
                    magnitude.Add("scanResolution", module.Damp.ScanPercent / 100); break;
                case ModuleKind.TrackingDisruption:
                    magnitude.Add("tracking", module.Disruption!.Tracking / 100);
                    magnitude.Add("optimal", module.Disruption.Optimal / 100);
                    magnitude.Add("falloff", module.Disruption.Falloff / 100); break;
                case ModuleKind.Ecm: magnitude.Add("jamStrength", module.Ecm!.Strength(
                    runtime.Definition.Ships[module.Target].EcmReceiver!.Channel)); break;
                default: throw new InvalidOperationException("Unadmitted sustained effect.");
            }
            var current = new ActiveEffect(old?.EffectId ?? "fx-" + ++nextEffect, Channel(module.Kind),
                runtime.Definition.Ships[module.Ship].Id, ModulePath(module),
                runtime.Definition.Ships[module.Target].Id, old?.StartUs ?? e.TimeUs,
                e.TimeUs, module.CycleUs, e.TimeUs + module.CycleUs, Frozen(magnitude));
            active[key] = current;
            details["effectId"] = current.EffectId; details["channel"] = current.Channel;
            return old is null; // A refresh is not another instance; only true lifetime transitions are events.
        }
        if (!active.TryGetValue(key, out var effect)) return false;
        // Old-cycle expiry after a paid refresh must not end the live instance.
        if (e.Reason == (int)EveReason.Expired && e.TimeUs < effect.EndUs) return false;
        active.Remove(key);
        details["effectId"] = effect.EffectId; details["channel"] = effect.Channel;
        return true;
    }
    private IReadOnlyList<ActiveEffect> Effects() => Array.AsReadOnly(active.Values.ToArray());
}
