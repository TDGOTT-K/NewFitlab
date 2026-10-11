using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Fitted;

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
            var current = new ActiveEffect(old?.EffectId ?? "fx-" + ++nextEffect, Channel(module.Kind),
                runtime.Definition.Ships[module.Ship].Id, ModulePath(module),
                runtime.Definition.Ships[module.Target].Id, old?.StartUs ?? e.TimeUs,
                e.TimeUs, module.CycleUs, e.TimeUs + module.CycleUs, Frozen(new Dictionary<string, double>()));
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
    private IReadOnlyList<ActiveEffect> Effects()
    {
        var result = new List<ActiveEffect>();
        var contributions = Api<FittedEffectsApi>(EveModule.Fitted);
        foreach (var (key, effect) in active)
        {
            var entity = new EntityId(key, 0);
            var module = runtime.Definition.ModuleOf(entity);
            var magnitude = new Dictionary<string, double>();
            switch (module.Kind)
            {
                case ModuleKind.StasisWeb: magnitude.Add("maxSpeed", contributions.Magnitude(entity, 0)); break;
                case ModuleKind.TargetPainter:
                    magnitude.Add("signatureRadius", contributions.Magnitude(entity, 0)); break;
                case ModuleKind.WarpDisruption: magnitude.Add("warpStatus", contributions.Magnitude(entity, 0)); break;
                case ModuleKind.SensorDamp:
                    magnitude.Add("lockRange", contributions.Magnitude(entity, 0));
                    magnitude.Add("scanResolution", contributions.Magnitude(entity, 1)); break;
                case ModuleKind.TrackingDisruption:
                    DisruptionMagnitude(module.Target, contributions, magnitude); break;
                case ModuleKind.Ecm: magnitude.Add("jamStrength", module.Ecm!.Strength(
                    runtime.Definition.Ships[module.Target].EcmReceiver!.Channel)); break;
                default: throw new InvalidOperationException("Unadmitted sustained effect.");
            }
            result.Add(effect with { Magnitude = Frozen(magnitude) });
        }
        return result.AsReadOnly();
    }

    private void DisruptionMagnitude(int target, FittedEffectsApi contributions, Dictionary<string, double> magnitude)
    {
        var weapons = new List<(string Path, double[] Values)>();
        for (var m = 0; m < runtime.Definition.Modules.Length; m++)
        {
            var weapon = runtime.Definition.Modules[m];
            if (weapon.Ship != target || weapon.TurretSlots is null) continue;
            var entity = runtime.Definition.Module(m);
            weapons.Add((ModulePath(weapon), [contributions.DisruptionMagnitude(entity, 0),
                contributions.DisruptionMagnitude(entity, 1), contributions.DisruptionMagnitude(entity, 2)]));
        }
        string[] fields = ["tracking", "optimal", "falloff"];
        for (var channel = 0; channel < fields.Length; channel++)
        {
            if (weapons.Count == 0) continue; // No fitted weapon receives this channel.
            if (weapons.All(w => w.Values[channel] == weapons[0].Values[channel]))
                magnitude.Add(fields[channel], weapons[0].Values[channel]);
            else foreach (var weapon in weapons)
                magnitude.Add(weapon.Path + "/" + fields[channel], weapon.Values[channel]);
        }
    }
}
