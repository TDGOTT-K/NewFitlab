using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

namespace NEngine.Check;

internal sealed partial record ReferenceExclusions
{
    /// <summary>Automatic decisions #217/#280: frozen legacy implements explicit SDE self-status
    /// additions omitted by Pyfa. Only the adopted fitted target is a Pyfa implementation gap;
    /// this policy does not define runtime warp/gate admission or industrial-core lifecycle.</summary>
    private static void ExcludeUnmodeledCapitalTravel(CompiledFit fit, StaticData data,
        HashSet<ItemAttribute> attributes)
    {
        const int IndustrialCore = 4575, NetworkedSensorArray = 6567, Triage = 6581;
        const int WarpStatus = 104, WarpStrength = 105, GateStatus = 1973, GateStrength = 1974;
        var hull = fit.Items.Single(item => item.Kind == ItemKind.Hull);
        foreach (var module in fit.Items)
        {
            if (module.Kind != ItemKind.Module || module.State < ModuleState.Active) continue;
            foreach (var typeEffect in data.TypeEffects(data.Type(module.TypeId)))
            {
                if (typeEffect.EffectId == IndustrialCore && !module.InHull) continue;
                var (target, source) = typeEffect.EffectId switch
                {
                    IndustrialCore => (GateStatus, GateStrength),
                    NetworkedSensorArray => (WarpStatus, WarpStrength),
                    Triage => (GateStatus, GateStrength),
                    _ => (0, 0),
                };
                if (target == 0) continue;
                var effect = data.Effect(typeEffect.EffectId);
                // Active SDE category plus admitted source state decides enablement independently of
                // compiler edges and evaluated/reference values. Missing or malformed compiled edges
                // cannot restore a dispute and hide an incorrect engine target (#222).
                if (effect.Category != EffectCategory.Active) continue;
                foreach (var modifier in data.Modifiers(effect))
                {
                    if (modifier.Func != ModifierFunc.ItemModifier || modifier.Domain != ModifierDomain.Ship
                        || modifier.Operation != (int)ModifierOperation.ModAdd
                        || modifier.ModifiedAttributeId != target || modifier.ModifyingAttributeId != source)
                        continue;
                    // Keep the other industrial-core/triage channels, including 852 -> 104, compared.
                    // NSA's independent hull warp-strength bonus6593 stays in legacy's final value.
                    // Missing legacy remains a counted reference gap, never a synthesized status.
                    attributes.Add(new(hull.Index, target));
                }
            }
        }
    }
}
