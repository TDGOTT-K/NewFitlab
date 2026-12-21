using System.Collections.Generic;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

public enum ItemKind : byte { Character, Hull, Module, Charge, Drone, Implant, Booster, Skill, Mode }

/// <summary>One item of a compiled fit. <see cref="Other"/> links a module and its charge both ways.
/// <see cref="Skills"/> are the item's own direct required skills.</summary>
public sealed record FitItem(int Index, ItemKind Kind, int TypeId, int CategoryId, int GroupId, string? Path,
    ModuleState State, int Other, int SkillLevel, IReadOnlySet<int> Skills)
{
    public WeaponOutputKind OutputKind { get; init; }
    internal int ActiveDrones { get; init; }
    /// <summary>Fitted quantity of a drone group, including members currently in the bay.</summary>
    public int DroneCount { get; init; }
    public FitMutation? Mutation { get; init; }

    /// <summary>Located in the hull: what shipID Location* modifiers reach.</summary>
    public bool InHull => Kind is ItemKind.Module or ItemKind.Charge or ItemKind.Mode;

    /// <summary>Located on the character: what charID Location* modifiers reach.</summary>
    public bool OnCharacter => Kind is ItemKind.Implant or ItemKind.Booster or ItemKind.Skill;

    /// <summary>What OwnerRequiredSkillModifier reaches: charges, drones and fighters. Fitted modules and the hull
    /// are reached through the hull location instead.</summary>
    public bool Owned => Kind is ItemKind.Charge or ItemKind.Drone;
}

internal static class FitItems
{
    public const int Character = 0, Hull = 1;
    /// <summary>SDE "CharacterType": base character attributes such as maxLockedTargets.</summary>
    public const int CharacterType = 1373;
    private const int CategorySkill = 16, TacticalDestroyerGroup = 1305;

    /// <summary>Character, hull, modules each followed by its charge, drones, implants, boosters, then every
    /// published skill, then the default tactical mode. The order is fixed so programs are reproducible.</summary>
    public static List<FitItem> Build(StaticData data, FitInput fit, List<FitIssue> issues, out FitLayout layout)
    {
        var modules = FitModuleAdmission.Resolve(data, fit, issues, out layout);
        var items = new List<FitItem>();
        Add(items, data, ItemKind.Character, CharacterType, "char", ModuleState.Online, -1, 0);
        Add(items, data, ItemKind.Hull, fit.HullTypeId, "ship", ModuleState.Online, -1, 0);
        foreach (var decision in modules)
        {
            issues.AddRange(decision.Issues);
            if (decision.Module is not { } m) continue;
            var path = FitInput.Path(m);
            // Admission retains original rack paths; instance indexes remain dense.
            var module = items.Count;
            var loaded = m.ChargeTypeId is { } charge
                && FitCharges.Admit(data, m.TypeId, charge, path + "/charge", issues);
            // Rejected charges leave their module unloaded; later instances still have dense indexes.
            Add(items, data, ItemKind.Module, m.TypeId, path, m.State, loaded ? module + 1 : -1, 0,
                charge: loaded ? m.ChargeTypeId : null, mutation: m.Mutation);
            if (loaded)
                Add(items, data, ItemKind.Charge, m.ChargeTypeId!.Value, path + "/charge", m.State, module, 0);
        }
        var droneAdmission = new FitDroneAdmission();
        for (var i = 0; i < fit.Drones.Count; i++)
        {
            if (!droneAdmission.Admit(fit, i, issues)) continue;
            var d = fit.Drones[i];
            if (!FitMutation.Matches(d.TypeId, d.Mutation, $"drone:{d.Index}", issues)) continue;
            Add(items, data, ItemKind.Drone, d.TypeId, $"drone:{d.Index}",
                d.Active > 0 ? ModuleState.Active : ModuleState.Online, -1, 0,
                activeDrones: d.Active, droneCount: d.Count, mutation: d.Mutation);
        }
        var implantSlots = new FitImplantSlots();
        for (var i = 0; i < fit.Implants.Count; i++)
        {
            // Exclude conflicts before instances and modifier edges; keep paths in original input order.
            if (!implantSlots.Admit(data, fit.Implants[i], i, issues)) continue;
            Add(items, data, ItemKind.Implant, fit.Implants[i], $"implant:{i}", ModuleState.Online, -1, 0);
        }
        var boosterSlots = new FitBoosterSlots();
        for (var i = 0; i < fit.Boosters.Count; i++)
        {
            // Booster occupancy is independent of implant slots and retains original input paths.
            if (!boosterSlots.Admit(data, fit.Boosters[i], i, issues)) continue;
            Add(items, data, ItemKind.Booster, fit.Boosters[i], $"booster:{i}", ModuleState.Online, -1, 0);
        }
        AddSkills(items, data, fit.Skills);
        AddDefaultMode(items, data, fit.HullTypeId);
        return items;
    }

    internal static void AddSkills(List<FitItem> items, StaticData data, SkillProfile profile)
    {
        foreach (var type in data.Types)
        {
            if (type.CategoryId != CategorySkill || !type.Published) continue;
            var level = profile.Level(type.TypeId);
            // Zero is an operand, not an absent effect: per-level hull carriers must be multiplied by zero.
            Add(items, data, ItemKind.Skill, type.TypeId, null, ModuleState.Online, -1, level);
        }
    }

    /// <summary>EFT omits tactical modes. Use Defense Mode, matching the reference's default;
    /// SDE names associate modes with hulls, and their modifierInfo supplies all bonuses.</summary>
    private static void AddDefaultMode(List<FitItem> items, StaticData data, int hullTypeId)
    {
        ref readonly var hull = ref data.Type(hullTypeId);
        if (hull.GroupId != TacticalDestroyerGroup) return;
        var name = data.Name(hull) + " Defense Mode";
        if (!data.TryFindType(name, out var mode))
            throw new KeyNotFoundException($"Missing tactical mode in static data: {name}.");
        Add(items, data, ItemKind.Mode, mode, "mode", ModuleState.Online, -1, 0);
    }

    internal static void Add(List<FitItem> items, StaticData data, ItemKind kind, int typeId, string? path,
        ModuleState state, int other, int level, int? charge = null, int activeDrones = 0, int droneCount = 0,
        FitMutation? mutation = null)
    {
        if (typeId < 0)
        {
            items.Add(new(items.Count, kind, -1, -1, -1, path, state, other, level, new HashSet<int>()));
            return;
        }
        ref readonly var type = ref data.Type(typeId);
        var skills = new HashSet<int>();
        if (mutation is not null)
            foreach (var s in mutation.Requirements(data)) skills.Add(s.SkillTypeId);
        else
            foreach (var s in data.RequiredSkills(type)) skills.Add(s.SkillTypeId);
        items.Add(new(items.Count, kind, typeId, type.CategoryId, type.GroupId, path, state, other, level, skills)
        {
            OutputKind = FitWeaponOutput.Classify(data, type, kind, charge),
            ActiveDrones = activeDrones,
            DroneCount = droneCount,
            Mutation = mutation,
        });
    }
}
