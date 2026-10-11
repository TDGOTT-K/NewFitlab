using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>Physical rack capacity, resolved before any module or charge enters the attribute program.</summary>
internal static class FitSlots
{
    internal const int SubsystemSlotEffect = 3774;

    // Rack enum order also preserves the existing rack-first diagnostic order.
    internal static readonly (Rack Rack, int Attribute, int SubsystemBonus)[] Racks =
    [
        (Rack.Low, 12, 1376),
        (Rack.Med, 13, 1375),
        (Rack.High, 14, 1374),
        (Rack.Rig, 1137, -1),
        (Rack.Sub, 1367, -1),
    ];

    /// <summary>SDE 3503375: only passive slotModifier changes rack capacities; neither capacities nor
    /// its bonus attributes have modifierInfo dependencies. Subsystem capacity itself comes from the hull.
    /// Use the shared admission decisions, including for offline subsystems; never reselect occupants.</summary>
    public static int[] Resolve(StaticData data, FitInput fit, bool[] positions, bool[] subsystems,
        List<FitIssue> issues)
    {
        var capacity = new double[Racks.Length];
        ref readonly var hull = ref data.Type(fit.HullTypeId);
        foreach (var (rack, attribute, _) in Racks)
            capacity[(int)rack] = FitHullLayout.Slot(data, hull, rack) ?? data.Attribute(attribute).DefaultValue;

        // Resolve subsystems first, even when they follow regular modules in the input.
        // An excluded subsystem cannot create slots for itself or for other items.
        for (var i = 0; i < fit.Modules.Count; i++)
        {
            if (!subsystems[i]) continue;
            var module = fit.Modules[i];
            if (module.TypeId < 0) continue;
            ref readonly var type = ref data.Type(module.TypeId);
            foreach (var effect in data.TypeEffects(type))
            {
                if (effect.EffectId != SubsystemSlotEffect) continue;
                foreach (var (rack, _, bonus) in Racks)
                    if (bonus >= 0) capacity[(int)rack] += Base(data, type, bonus);
            }
        }

        var slots = new int[Racks.Length];
        foreach (var (rack, _, _) in Racks)
        {
            var count = (int)capacity[(int)rack];
            slots[(int)rack] = count;
            // Upper overflow remains independent of physical eligibility, but malformed positions
            // never enter capacity admission. Use the original input ordinals rather than filtering.
            for (var i = 0; i < fit.Modules.Count; i++)
            {
                if (!positions[i]) continue;
                var module = fit.Modules[i];
                if (module.Rack != rack || module.Index < count) continue;
                var name = rack.ToString().ToLowerInvariant();
                issues.Add(new(IssueSeverity.Error, "SLOT_OVERFLOW", FitInput.Path(module),
                    $"hull has {count} {name} slots"));
            }
        }
        return slots;
    }

    private static double Base(StaticData data, in TypeRow type, int attribute)
        => data.TryGetTypeAttribute(type, attribute, out var value) ? value : data.Attribute(attribute).DefaultValue;
}
