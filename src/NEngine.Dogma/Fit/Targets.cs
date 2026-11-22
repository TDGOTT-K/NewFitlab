using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>The two generic rules of the pipeline: whether an effect is live for an item's state,
/// and which items a modifierInfo entry reaches.</summary>
internal static class Targets
{
    /// <summary>Static fitting only: target/area effects need a target (stage 2), dungeon effects never apply.
    /// The "online" effect is filed as an activation but is what an online module runs.
    /// Mining 17 has an evidenced passive source-yield projection despite its Target category.
    /// Owner ruling #549 projects 6063's active self attributes, not its target/cycle lifecycle.
    /// #349: loaded charges inherit their parent's state; passive charge effects require it online.</summary>
    public static bool EffectLive(in EffectDef effect, FitItem item) => effect.EffectId == FitModuleStates.OnlineEffect
        ? item.State >= ModuleState.Online
        : effect.EffectId == 17 && item.Kind == ItemKind.Drone ? true
        : effect.EffectId == EntosisLink.EffectId ? item.State >= ModuleState.Active
        : effect.Category switch
    {
        EffectCategory.Passive => item.Kind != ItemKind.Charge || item.State >= ModuleState.Online,
        EffectCategory.System => true,
        EffectCategory.Online => item.State >= ModuleState.Online,
        EffectCategory.Active => item.State >= ModuleState.Active,
        EffectCategory.Overload => item.State == ModuleState.Overload,
        _ => false,
    };

    public static void Resolve(in Modifier m, FitItem source, TargetItems items, List<int> result, bool shipFit = true)
    {
        result.Clear();
        var domain = DomainItem(m.Domain, source, shipFit);
        if (domain < 0) return;
        switch (m.Func)
        {
            case ModifierFunc.ItemModifier:
                result.Add(domain);
                return;
            case ModifierFunc.LocationModifier:
            case ModifierFunc.LocationGroupModifier:
            case ModifierFunc.LocationRequiredSkillModifier:
                foreach (var item in items.Location(domain))
                    if (Matches(m, item)) result.Add(item.Index);
                return;
            case ModifierFunc.OwnerRequiredSkillModifier:
                if (domain != FitItems.Character) return;
                foreach (var item in items.Owned)
                    if (item.Skills.Contains(m.Filter)) result.Add(item.Index);
                return;
            default:
                return; // EffectStopper acts on runtime effects only
        }
    }

    private static int DomainItem(ModifierDomain domain, FitItem source, bool shipFit) => domain switch
    {
        ModifierDomain.Ship or ModifierDomain.Structure => shipFit ? FitItems.Hull : -1,
        ModifierDomain.Char => FitItems.Character,
        ModifierDomain.Item => source.Index,
        ModifierDomain.Other => source.Other,
        _ => -1, // Target: stage 2
    };

    private static bool Matches(in Modifier m, FitItem item) => m.Func switch
    {
        ModifierFunc.LocationGroupModifier => item.GroupId == m.Filter,
        ModifierFunc.LocationRequiredSkillModifier => item.Skills.Contains(m.Filter),
        _ => true,
    };
}

/// <summary>Resolve location membership once per compilation, retaining original item/edge order.</summary>
internal sealed class TargetItems
{
    private readonly List<FitItem> hull = [], character = [], empty = [];
    public List<FitItem> Owned { get; } = [];

    public TargetItems(IReadOnlyList<FitItem> items)
    {
        foreach (var item in items)
        {
            if (item.InHull) hull.Add(item);
            if (item.OnCharacter) character.Add(item);
            if (item.Owned) Owned.Add(item);
        }
    }

    public IReadOnlyList<FitItem> Location(int domain) => domain switch
    {
        FitItems.Hull => hull,
        FitItems.Character => character,
        _ => empty,
    };
}
