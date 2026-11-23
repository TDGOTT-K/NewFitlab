using System;
using System.Collections.Generic;
using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>Passive Dogma with character location membership and an explicitly absent hull.</summary>
internal sealed class PilotPlanProgram(Dictionary<ItemAttribute, int> slots, AttributeState state)
{
    public static PilotPlanProgram? Build(StaticData data, IReadOnlyList<PilotPlanSlot> admitted,
        SkillProfile profile, List<FitIssue> issues)
    {
        var items = new List<FitItem>();
        FitItems.Add(items, data, ItemKind.Character, FitItems.CharacterType, null, ModuleState.Online, -1, 0);
        foreach (var row in admitted)
        {
            var kind = row.Kind == PilotPlanKind.Implant ? ItemKind.Implant : ItemKind.Booster;
            FitItems.Add(items, data, kind, row.TypeId, row.Path, ModuleState.Online, -1, 0);
        }
        FitItems.AddSkills(items, data, profile);

        var edges = new List<Edge>();
        var location = new TargetItems(items);
        var targets = new List<int>();
        var complete = true;
        foreach (var item in items)
            foreach (var reference in data.TypeEffects(data.Type(item.TypeId)))
            {
                var id = reference.EffectId;
                if (SpecialEffects.Ignored.Contains(id) || IsWithoutPlanTargets(item, id)) continue;
                var reason = AddEffect(data, items, location, targets, edges, item, id);
                if (reason is null) continue;
                complete = false;
                issues.Add(new(IssueSeverity.Warning, "PLAN_EFFECT_UNSUPPORTED", item.Path,
                    FormattableString.Invariant($"Type {item.TypeId}, effect {id}: {reason}.")));
            }
        if (!complete) return null;
        var slots = FitCompiler.AllocateSlots(data, items, edges, hullAttributes: null, shipFit: false);
        var program = FitCompiler.Build(data, items, edges, slots, issues, runtimeStates: false);
        return program is null ? null : new(slots, new AttributeState(program));
    }

    public PilotPlanReading Read(ItemAttribute key)
    {
        if (!slots.TryGetValue(key, out var index)) return new(null, "attributeDefinitionUnavailable");
        var fault = state.FaultOf(index);
        return fault == AttributeFault.None ? new(state.Get(index), null) : new(null, fault.ToString());
    }

    private static string? AddEffect(StaticData data, List<FitItem> items, TargetItems location, List<int> targets,
        List<Edge> edges, FitItem source, int effectId)
    {
        if (!data.TryGetEffect(effectId, out var effect)) return "Missing effect definition";
        if (SpecialEffects.Handlers.ContainsKey(effectId)) return "No independent pilot handler";
        var modifiers = data.Modifiers(effect);
        if (modifiers.IsEmpty) return "No declarative pilot projection";
        var sink = new EdgeSink(edges, items, source.Index, effectId);
        foreach (var modifier in modifiers)
        {
            // These domains cannot affect an item in the pilot graph. This also excludes the pinned
            // booster side-effect recipient modifiers, which reach a hull, modules, or owned charges.
            if (modifier.Domain is ModifierDomain.Ship or ModifierDomain.Structure
                or ModifierDomain.Target or ModifierDomain.Other)
            {
                sink.Skip();
                continue;
            }
            var support = ModifierSupport.Classify(modifier, out var reason);
            if (support != EffectCoverageCategory.Generic) return reason;
            Targets.Resolve(modifier, source, location, targets, shipFit: false);
            if (targets.Count == 0)
            {
                sink.Skip();
                continue;
            }
            if (effect.Category != EffectCategory.Passive) return "Only passive pilot modifiers are supported";
            if (!data.TryGetAttribute(modifier.ModifiedAttributeId, out _)
                || !data.TryGetAttribute(modifier.ModifyingAttributeId, out _))
                return "Modifier attribute definition is unavailable";
            foreach (var target in targets)
                sink.Add(target, modifier.ModifiedAttributeId, (ModifierOperation)modifier.Operation,
                    modifier.ModifyingAttributeId);
        }
        return null;
    }

    // The accepted handlers for these skills address only modules, charges and drones.
    private static bool IsWithoutPlanTargets(FitItem item, int effectId)
        => item.Kind == ItemKind.Skill && effectId is 660 or 661 or 662 or 668 or 848 or 1730 or 1851;
}
