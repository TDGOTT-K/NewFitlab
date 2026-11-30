using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Rules.Eve.Combat.Admission;

public static class CombatMechanisms
{
    // Runtime coverage is separate from S1's static/no-static verdicts.
    public static IReadOnlyDictionary<int, string> Effects { get; } =
        new SortedDictionary<int, string>
        {
            [4] = "local-shield", [27] = "local-armor", [10] = "turret", [34] = "turret",
            [9] = "missile-charge", [101] = "missile", [103] = "missile", [104] = "missile",
            [48] = "injection", [263] = "combat-drone", [6187] = "neut", [6197] = "nos", [6470] = "ecm",
            [6422] = "damp", [6424] = "disrupt", [39] = "scram", [6426] = "web", [6425] = "paint",
            [6188] = "remote-armor", [6186] = "remote-shield", [6184] = "transfer",
            [4921] = "large-micro-jump-drive", [5934] = "warp-scrambler-i",
            [38] = "small-emp-smartbomb-i",
        };

    public static ModuleKind? Kind(int effect) => effect switch
    {
        4 or 27 => ModuleKind.LocalRepair, 10 or 34 => ModuleKind.Turret,
        101 or 103 or 104 => ModuleKind.Missile, 48 => ModuleKind.Injection, 6187 => ModuleKind.Neutralizer,
        6197 => ModuleKind.Nos, 6470 => ModuleKind.Ecm, 6422 => ModuleKind.SensorDamp,
        6424 => ModuleKind.TrackingDisruption, 39 or 5934 => ModuleKind.WarpDisruption, 6426 => ModuleKind.StasisWeb,
        6425 => ModuleKind.TargetPainter, 6188 or 6186 => ModuleKind.RemoteRepair,
        6184 => ModuleKind.RemoteCapacitor, 4921 => ModuleKind.MicroJumpDrive, 38 => ModuleKind.Smartbomb, _ => null,
    };

    public static List<CombatMechanismDiagnostic> Check(CompiledFit fit, string ship,
        IReadOnlySet<int>? disabledEffects = null)
        => Check(fit, fit.Evaluate(), ship, disabledEffects);

    internal static List<CombatMechanismDiagnostic> Check(CompiledFit fit, FitResult result, string ship,
        IReadOnlySet<int>? disabledEffects = null)
    {
        var failures = new List<CombatMechanismDiagnostic>();
        var values = result.Items;
        foreach (var item in fit.Items)
        {
            if (item.TypeId < 0) continue;
            foreach (var reference in fit.Data.TypeEffects(fit.Data.Type(item.TypeId)))
            {
                var effect = fit.Data.Effect(reference.EffectId);
                if (!Live(effect, item)) continue;
                var category = EffectCoverage.Classify(fit.Data, effect, out var reason);
                var supported = category is EffectCoverageCategory.Generic or EffectCoverageCategory.Handler
                    or EffectCoverageCategory.Marker;
                // Adaptive armor and mining have static handlers, but also unimplemented combat actions.
                if (effect.EffectId is 4928 or 17 && item.State >= ModuleState.Active) supported = false;
                // 6734's static own-fit handler does not implement command-burst activation or reception at runtime.
                if (effect.EffectId == 6734 && item.State >= ModuleState.Active)
                { supported = false; reason = "static self-reception has no runtime command-burst action"; }
                // 6753's fitting handler is static self-reception only; its generator action is not implemented.
                if (effect.EffectId == 6753 && item.State >= ModuleState.Active)
                { supported = false; reason = "static self-reception has no runtime generator action"; }
                // #675's own-hull fitting slice does not implement PANIC runtime activation/protection.
                if (effect.EffectId == 6719 && item.State >= ModuleState.Active)
                { supported = false; reason = "static own-hull reception is supported, not PANIC runtime gameplay"; }
                if (effect.EffectId == 6733 && item.State >= ModuleState.Active)
                { supported = false; reason = "static self-reception is supported, not shield burst runtime gameplay"; }
                if (effect.EffectId is 6732 or 6736 && item.State >= ModuleState.Active)
                { supported = false; reason = "static self-reception has no runtime command-burst action"; }
                if (effect.EffectId == 6063 && item.State >= ModuleState.Active)
                { supported = false; reason = "receiver impedance is supported, not the Entosis runtime lifecycle"; }
                // #664 changes static coverage only; keep the generator's existing combat exclusion.
                if (effect.EffectId == 3380 && item.State >= ModuleState.Active)
                { supported = false; reason = "own-hull projection is supported, not the interdiction runtime action"; }
                if (category == EffectCoverageCategory.Runtime)
                    supported = Effects.ContainsKey(effect.EffectId)
                        || (effect.EffectId == 263 && !reference.IsDefault);
                if (effect.EffectId == 5934 && item.State >= ModuleState.Active)
                    supported = true;
                if (supported && item.State >= ModuleState.Active && reference.IsDefault
                    && Kind(effect.EffectId) is { } kind
                    && Variant(fit, item, kind, effect.EffectId, values[item.Path!]))
                { supported = false; reason = "variant outside C1-C8 runtime coverage"; }
                if (item.Kind == ItemKind.Drone && item.State >= ModuleState.Active && item.GroupId != 100)
                { supported = false; reason = "only conventional group 100 combat drones are implemented"; }
                if (disabledEffects?.Contains(effect.EffectId) == true)
                { supported = false; reason = "disabled by this immutable rule-set coverage policy"; }
                if (!supported)
                    failures.Add(new(ship + "/" + (item.Path ?? "skill:" + item.TypeId), item.TypeId,
                        effect.EffectId, reason));
            }
        }
        return failures;
    }

    internal static bool Variant(CompiledFit fit, FitItem item, ModuleKind kind, int effectId,
        Dictionary<int, double> values)
    {
        double A(int attr) => values.GetValueOrDefault(attr, fit.Data.Attribute(attr).DefaultValue);
        return kind is ModuleKind.SensorDamp or ModuleKind.TrackingDisruption && item.Other >= 0
            || kind is ModuleKind.LocalRepair or ModuleKind.RemoteRepair && (A(2796) != 0 || A(2797) != 0)
            || kind == ModuleKind.Nos && A(1945) != 0
            || kind == ModuleKind.Turret && item.GroupId == 53
            || kind == ModuleKind.MicroJumpDrive && item is not { TypeId: 4383, Other: -1, Mutation: null }
            || kind == ModuleKind.Smartbomb && (item is not { TypeId: 1563, Other: -1, Mutation: null }
                || item.State == ModuleState.Overload)
            || effectId == 5934 && item is not { TypeId: 447, Other: -1, Mutation: null };
    }

    private static bool Live(in EffectDef effect, FitItem item) => effect.EffectId == 16
        ? item.State >= ModuleState.Online : effect.Category switch
    {
        EffectCategory.Passive => item.Kind != ItemKind.Charge || item.State >= ModuleState.Online,
        EffectCategory.System => true,
        EffectCategory.Online => item.State >= ModuleState.Online,
        EffectCategory.Active or EffectCategory.Target or EffectCategory.Area => item.State >= ModuleState.Active,
        EffectCategory.Overload => item.State == ModuleState.Overload,
        _ => false,
    };
}
