using System;
using System.Collections.Generic;
using System.Linq;
using NEngine.Data;
using NEngine.Data.Export;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>A fit compiled to one attribute program. Shared read-only; evaluate with <see cref="Evaluate"/>.</summary>
public sealed class CompiledFit
{
    internal CompiledFit(StaticData data, IReadOnlyList<FitItem> items, IReadOnlyList<Edge> edges,
        Dictionary<ItemAttribute, int> slots, AttributeProgram? program, IReadOnlyList<FitIssue> issues,
        FitLayout layout)
    {
        Data = data; Items = items; Edges = edges; Slots = slots; Program = program; Issues = issues;
        Layout = layout;
    }

    internal FitLayout Layout { get; }
    public StaticData Data { get; }
    public IReadOnlyList<FitItem> Items { get; }
    public IReadOnlyList<Edge> Edges { get; }
    public IReadOnlyDictionary<ItemAttribute, int> Slots { get; }
    /// <summary>Null only when compilation failed; <see cref="Issues"/> says why.</summary>
    public AttributeProgram? Program { get; }
    public IReadOnlyList<FitIssue> Issues { get; }
    public bool RuntimeStates { get; internal init; }

    public void InitializeGuards(AttributeState state)
    {
        if (!RuntimeStates) return;
        foreach (var item in Items)
            for (var stage = 0; stage < 3; stage++)
                if (item.Index * 3 + stage < Program!.GuardCount)
                    state.SetGuard(item.Index * 3 + stage, (int)item.State > stage);
        state.Settle();
    }

    public FitResult Evaluate() => FitResult.From(this);
}

public static class FitCompiler
{
    public static CompiledFit Compile(StaticData data, FitInput fit) => Compile(data, fit, null);

    /// <summary>Optional hull roots expose runtime defaults through the same modifier program.</summary>
    public static CompiledFit Compile(StaticData data, FitInput fit, IReadOnlyList<int>? hullAttributes,
        bool runtimeStates = false)
    {
        var issues = new List<FitIssue>();
        var items = FitItems.Build(data, fit, issues, out var layout);
        var edges = new List<Edge>();
        FitSkills.Check(data, items, fit.Skills, issues);
        var targets = new List<int>();
        var targetItems = new TargetItems(items);
        foreach (var item in items)
        {
            if (item.TypeId < 0) continue;
            ref readonly var type = ref data.Type(item.TypeId);
            foreach (var te in data.TypeEffects(type))
            {
                if (SpecialEffects.Ignored.Contains(te.EffectId) || !data.TryGetEffect(te.EffectId, out var effect))
                    continue;
                var runtimeEffect = runtimeStates && RuntimeEffect(item, effect.Category);
                if (!Targets.EffectLive(effect, item) && !runtimeEffect)
                    continue;
                if (!FitSkills.Applies(data, items[FitItems.Hull], item, te.EffectId)) continue;
                var sink = new EdgeSink(edges, items, item.Index, te.EffectId);
                if (te.EffectId == ExpeditionBurst.EffectId && ExpeditionBurst.TryApply(sink)) continue;
                if (SpecialEffects.Handlers.TryGetValue(te.EffectId, out var handler))
                {
                    handler(data, sink);
                    continue;
                }
                foreach (var m in data.Modifiers(effect))
                {
                    var support = ModifierSupport.Classify(m, out var reason);
                    if (support != EffectCoverageCategory.Generic)
                    {
                        if (support == EffectCoverageCategory.Gap)
                            issues.Add(FitIssue.Unsupported(item, $"effect {te.EffectId}: {reason}"));
                        sink.Skip();
                        continue;
                    }
                    Targets.Resolve(m, item, targetItems, targets);
                    // #176: Pyfa 6663 writes drone 428, consumed by mining17. Preserve the independent
                    // skill ownership and all other 6663 targets; do not also boost miningAmount directly.
                    var attribute = te.EffectId == 6663 && m.ModifiedAttributeId == 77
                        ? 428 : m.ModifiedAttributeId;
                    // Automatic decision #303: Ishkur's published drone HP trait is a percentage.
                    // Correct only its generated shield channel; all other ModAdd semantics stay intact.
                    var operation = te.EffectId == 4898 && item.Kind == ItemKind.Hull && item.TypeId == 12042
                        && effect.Category == EffectCategory.Passive
                        && m.Func == ModifierFunc.OwnerRequiredSkillModifier
                        && m.Domain == ModifierDomain.Char && m.Filter == 3436 && m.ModifiedAttributeId == 263
                        && m.ModifyingAttributeId == 586 && m.Operation == (int)ModifierOperation.ModAdd
                        ? ModifierOperation.PostPercent : (ModifierOperation)m.Operation;
                    foreach (var t in targets)
                        sink.Add(t, attribute, operation, m.ModifyingAttributeId);
                    if (targets.Count == 0) sink.Skip();
                }
            }
        }
        var slots = AllocateSlots(data, items, edges, hullAttributes);
        var program = Build(data, items, edges, slots, issues, runtimeStates);
        return new CompiledFit(data, items, edges, slots, program, issues, layout) { RuntimeStates = runtimeStates };
    }

    /// <summary>Slots for every declared attribute of output items, every edge endpoint, and attribute bounds.
    /// Sorted by (item, attribute) so slot numbers are reproducible.</summary>
    internal static Dictionary<ItemAttribute, int> AllocateSlots(StaticData data, List<FitItem> items,
        List<Edge> edges, IReadOnlyList<int>? hullAttributes, bool shipFit = true)
    {
        var needed = new HashSet<ItemAttribute>();
        // Required even without a trained Drones skill: use the SDE default, then final skill/ship modifiers.
        if (shipFit) needed.Add(new(FitItems.Character, 352));
        // Runtime capability roots include undeclared SDE defaults and still settle through the fitted program.
        if (hullAttributes is not null)
            foreach (var attribute in hullAttributes) needed.Add(new(FitItems.Hull, attribute));
        foreach (var item in items)
        {
            if (item.Path is null || item.TypeId < 0) continue;
            foreach (var a in data.TypeAttributes(data.Type(item.TypeId))) needed.Add(new(item.Index, a.AttributeId));
            if (item.Mutation is { } mutation)
            {
                foreach (var a in data.TypeAttributes(data.Type(mutation.BaseTypeId)))
                    needed.Add(new(item.Index, a.AttributeId));
                foreach (var attribute in mutation.Values.Keys) needed.Add(new(item.Index, attribute));
            }
            // NOS hull overrides modify this boolean; ordinary modules use its declared SDE default.
            if (item.Kind == ItemKind.Module && item.GroupId == 68) needed.Add(new(item.Index, 1945));
        }
        foreach (var e in edges)
        {
            needed.Add(e.Target);
            if (e.Formula is null) needed.Add(e.Source);
            else foreach (var t in e.Formula) if (t.Op == FormulaOp.Slot) needed.Add(t.Ref);
        }
        var pending = new Stack<ItemAttribute>(needed);
        while (pending.Count > 0)
        {
            var key = pending.Pop();
            if (!data.TryGetAttribute(key.Attribute, out var def)) continue;
            foreach (var bound in new[] { def.MinAttributeId, def.MaxAttributeId })
                if (bound >= 0 && needed.Add(new(key.Item, bound))) pending.Push(new(key.Item, bound));
        }
        var ordered = needed.Where(k => data.TryGetAttribute(k.Attribute, out _))
            .OrderBy(k => k.Item).ThenBy(k => k.Attribute).ToList();
        var slots = new Dictionary<ItemAttribute, int>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++) slots.Add(ordered[i], i);
        return slots;
    }

    internal static AttributeProgram? Build(StaticData data, List<FitItem> items, List<Edge> edges,
        Dictionary<ItemAttribute, int> slots, List<FitIssue> issues, bool runtimeStates)
    {
        const int SkillLevel = 280;
        var builder = new AttributeProgramBuilder();
        foreach (var (key, _) in slots.OrderBy(kv => kv.Value))
        {
            var item = items[key.Item];
            ref readonly var def = ref data.Attribute(key.Attribute);
            var value = def.DefaultValue;
            if (item.Mutation is { } mutation) value = mutation.Value(data, key.Attribute);
            else if (item.Kind == ItemKind.Skill && key.Attribute == SkillLevel) value = item.SkillLevel;
            else if (item.TypeId >= 0 && data.TryGetTypeAttribute(data.Type(item.TypeId), key.Attribute, out var own))
                value = own;
            builder.AddSlot(value, true, def.Stackable);
        }
        foreach (var (key, slot) in slots)
        {
            ref readonly var def = ref data.Attribute(key.Attribute);
            builder.SetBounds(slot, Bound(key.Item, def.MinAttributeId), Bound(key.Item, def.MaxAttributeId));
        }
        foreach (var e in edges)
        {
            if (!slots.TryGetValue(e.Target, out var target)) continue; // unknown attribute id in the SDE
            var penalized = e.Penalized ?? StackingRules.Penalized(items[e.SourceItem], e.Operation);
            var group = e.PenaltyGroup ?? StackingRules.Group(e.Operation);
            var guard = runtimeStates ? RuntimeGuard(data, items[e.SourceItem], e.EffectId) : 0;
            if (e.Formula is null)
            {
                if (slots.TryGetValue(e.Source, out var source))
                    builder.AddSlotModifier(target, e.Id, e.Operation, penalized, group, source, guard);
                continue;
            }
            var nodes = e.Formula.Select(t => new FormulaNode(t.Op, t.Constant,
                t.Op == FormulaOp.Slot ? slots[t.Ref] : 0, false)).ToList();
            builder.AddFormulaModifier(target, e.Id, e.Operation, penalized, group, nodes, guard);
        }
        var built = builder.Build();
        if (built.Error != AttributeBuildError.None)
            issues.Add(FitIssue.Unsupported(items[slots.First(kv => kv.Value == built.Slot).Key.Item],
                "attribute dependency cycle"));
        return built.Program;

        int Bound(int item, int attribute) => attribute >= 0 && slots.TryGetValue(new(item, attribute), out var s)
            ? s : -1;
    }

    private static bool RuntimeEffect(FitItem item, EffectCategory category) =>
        item.Kind is ItemKind.Module or ItemKind.Charge
            && category is EffectCategory.Online or EffectCategory.Active or EffectCategory.Overload
        || item.Kind == ItemKind.Charge && category == EffectCategory.Passive;

    private static int RuntimeGuard(StaticData data, FitItem item, int effectId)
    {
        var stage = effectId == FitModuleStates.OnlineEffect ? 0 : data.Effect(effectId).Category switch
        {
            EffectCategory.Online => 0, EffectCategory.Active => 1, EffectCategory.Overload => 2,
            EffectCategory.Passive when item.Kind == ItemKind.Charge => 0, _ => -1,
        };
        return stage >= 0 && item.Kind is ItemKind.Module or ItemKind.Charge
            ? (item.Kind == ItemKind.Charge ? item.Other : item.Index) * 3 + stage + 1 : 0;
    }
}
