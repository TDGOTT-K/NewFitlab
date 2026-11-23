using System.Collections.Generic;
using NEngine.Data;
using NEngine.Kernel.Attributes;

namespace NEngine.Dogma.Fit;

/// <summary>Effects that modifierInfo cannot express, keyed by effect id. A handler only adds edges;
/// the SDE is trusted, so handlers do not validate their inputs. Keep each one short.</summary>
public static class SpecialEffects
{
    private const int Mass = 4, MaxVelocity = 37, SpeedFactor = 20, SpeedBoostFactor = 567, MassAddition = 796,
        SignatureRadius = 552, SignatureRadiusBonus = 554,
        TurretSlots = 102, LauncherSlots = 101;

    /// <summary>Effects that are deliberately ignored in static fitting.</summary>
    public static readonly IReadOnlySet<int> Ignored = new HashSet<int>
    {
        132, // skillEffect: derives skillLevel from skill points; the skill profile sets skillLevel directly
    };

    // These skill handlers select their own recipients by item kind and can run without a hull.
    private static readonly Dictionary<int, EffectHandler> ItemFilteredSkills = new()
    {
        // The skill's bonus attribute is already multiplied by skillLevel through its own modifierInfo.
        [1730] = DroneDamageBonus,
        [1851] = SelfSkill(ItemKind.Module, 51, 293),     // selfRof: speed += rofBonus%
        [660] = SelfSkill(ItemKind.Charge, 114, 292),     // missileEMDmgBonus
        [661] = SelfSkill(ItemKind.Charge, 116, 292),     // missileExplosiveDmgBonus
        [662] = SelfSkill(ItemKind.Charge, 118, 292),     // missileThermalDmgBonus
        [668] = SelfSkill(ItemKind.Charge, 117, 292),     // missileKineticDmgBonus2
        [848] = RequiringSkill(11579, ItemKind.Module, 560, 619), // cloaking targeting delay, Cloaking skill
    };

    public static readonly IReadOnlyDictionary<int, EffectHandler> Handlers =
        new Dictionary<int, EffectHandler>(ItemFilteredSkills)
    {
        [6731] = Afterburner,
        [6730] = Microwarpdrive,
        [FitSlots.SubsystemSlotEffect] = SubsystemSlots,
        [FitHardpoints.SubsystemHardpointEffect] = SubsystemHardpoints,
        [16] = Online,
        [6484] = EmergencyHullEnergizer,
        [12916] = BreacherPodDamageControl,
        [4928] = ReactiveArmorInitial,
        [6734] = SkirmishCommandBurst.SelfReception,
        [6753] = TitanPhenomena.SelfReception,
        [Panic.EffectId] = Panic.SelfReception,
        [ShieldCommandBurst.EffectId] = ShieldCommandBurst.SelfReception,
        [6732] = ArmorCommandBurst.SelfReception,
        [6735] = InformationBurst.SelfReception,
        [MiningBurst.EffectId] = MiningBurst.SelfReception,
        [EntosisLink.EffectId] = EntosisLink.Apply,
        [InterdictionField.EffectId] = InterdictionField.Apply,
        [17] = MiningDroneYield,
    };

    internal static bool TryApplyPilotSkill(StaticData data, EdgeSink sink, int effectId)
    {
        if (sink.Source.Kind != ItemKind.Skill || !ItemFilteredSkills.TryGetValue(effectId, out var handler))
            return false;
        handler(data, sink);
        return true;
    }

    /// <summary>PostPercent on every item of <paramref name="kind"/> that requires the source skill.</summary>
    private static EffectHandler SelfSkill(ItemKind kind, int target, int bonus) => (data, sink) =>
        BoostRequiring(sink, sink.Source.TypeId, kind, target, bonus);

    private static EffectHandler RequiringSkill(int skill, ItemKind kind, int target, int bonus) => (data, sink) =>
        BoostRequiring(sink, skill, kind, target, bonus);

    private static void BoostRequiring(EdgeSink sink, int skill, ItemKind kind, int target, int bonus)
    {
        foreach (var item in sink.Items)
            if (item.Kind == kind && item.Skills.Contains(skill))
                sink.Add(item.Index, target, ModifierOperation.PostPercent, bonus);
    }

    /// <summary>1730 applies only to combat drones requiring its source skill, including sentries.
    /// CCP's skill 60515 description excludes mining drones from its damage bonus (#232).
    /// The bonus attribute is already skill-scaled; deployment does not affect this passive edge.</summary>
    private static void DroneDamageBonus(StaticData data, EdgeSink sink)
    {
        const int DroneCategory = 18, CombatDroneGroup = 100, DamageMultiplier = 64, DamageBonus = 292;
        var skill = sink.Source.TypeId;
        foreach (var drone in sink.Items)
        {
            if (drone.Kind != ItemKind.Drone) continue;
            // The target class remains independent of required skill and mutation rolls.
            if (drone.CategoryId != DroneCategory || drone.GroupId != CombatDroneGroup) continue;
            // Retain specialization eligibility instead of boosting every combat drone.
            if (!drone.Skills.Contains(skill)) continue;
            sink.Add(drone.Index, DamageMultiplier, ModifierOperation.PostPercent, DamageBonus);
        }
    }

    /// <summary>Fitted yield only, independent of deployment. The compiler maps skill 6663 to drone 428
    /// instead of also boosting 77 directly. Consume that skill edge and bridge character 428
    /// from 5030 only for Mining Drone Operation drones, matching Pyfa's rookie hull eligibility.</summary>
    private static void MiningDroneYield(StaticData data, EdgeSink sink)
    {
        var drone = sink.Source;
        var formula = new List<Term>
        {
            new(FormulaOp.Slot, Ref: new(drone.Index, 428)),
            new(FormulaOp.Constant, 100),
            new(FormulaOp.Divide),
        };
        if (drone.Skills.Contains(3438))
        {
            formula.Add(new(FormulaOp.Slot, Ref: new(FitItems.Character, 428)));
            formula.Add(new(FormulaOp.Constant, 100));
            formula.Add(new(FormulaOp.Divide));
            formula.Add(new(FormulaOp.Multiply));
        }
        sink.AddFormula(drone.Index, 77, ModifierOperation.PostMultiply, formula, penalized: false);
    }

    /// <summary>An online module loads the hull's CPU and powergrid with its own cpu and power need.</summary>
    private static void Online(StaticData data, EdgeSink sink)
    {
        sink.Add(FitItems.Hull, 49, ModifierOperation.ModAdd, 50, penalized: false);  // cpuLoad += cpu
        sink.Add(FitItems.Hull, 15, ModifierOperation.ModAdd, 30, penalized: false);  // powerLoad += power
    }

    /// <summary>Active hull resistances use the module's SDE attributes in the normal post-mul group.</summary>
    private static void EmergencyHullEnergizer(StaticData data, EdgeSink sink)
    {
        sink.Add(FitItems.Hull, 113, ModifierOperation.PostMultiply, 974); // EM
        sink.Add(FitItems.Hull, 111, ModifierOperation.PostMultiply, 975); // explosive
        sink.Add(FitItems.Hull, 109, ModifierOperation.PostMultiply, 976); // kinetic
        sink.Add(FitItems.Hull, 110, ModifierOperation.PostMultiply, 977); // thermal
    }

    /// <summary>Pyfa Effect12916 and frozen legacy EveBreachControl agree on this active self bonus.
    /// SDE 6257 modifies the hull's damage-received multiplier (6255), independent of four-channel EHP.
    /// Pod damage delivery, activation duration and single-use burnout remain runtime behavior.</summary>
    private static void BreacherPodDamageControl(StaticData data, EdgeSink sink)
    {
        sink.Add(FitItems.Hull, 6255, ModifierOperation.PostPercent, 6257);
    }

    /// <summary>Initial, unadapted armor distribution only. The active effect uses the module's own
    /// resonances in the pre-mul group shared with Damage Control; no cycles or damage history.</summary>
    private static void ReactiveArmorInitial(StaticData data, EdgeSink sink)
    {
        sink.Add(FitItems.Hull, 267, ModifierOperation.PreMultiply, 267); // EM
        sink.Add(FitItems.Hull, 268, ModifierOperation.PreMultiply, 268); // explosive
        sink.Add(FitItems.Hull, 269, ModifierOperation.PreMultiply, 269); // kinetic
        sink.Add(FitItems.Hull, 270, ModifierOperation.PreMultiply, 270); // thermal
    }

    /// <summary>Prop mods: mass is added first, then maxVelocity grows by speedFactor * thrust / final mass.
    /// The velocity bonus stacks only with other prop-mod bonuses.</summary>
    private static void Afterburner(StaticData data, EdgeSink sink)
    {
        var module = sink.Source.Index;
        sink.Add(FitItems.Hull, Mass, ModifierOperation.ModAdd, MassAddition, penalized: false);
        sink.AddFormula(FitItems.Hull, MaxVelocity, ModifierOperation.PostPercent,
        [
            new(FormulaOp.Slot, Ref: new(module, SpeedFactor)),
            new(FormulaOp.Slot, Ref: new(module, SpeedBoostFactor)),
            new(FormulaOp.Multiply),
            new(FormulaOp.Slot, Ref: new(FitItems.Hull, Mass)),
            new(FormulaOp.Divide),
        ], penalized: true, penaltyGroup: StackingRules.PropulsionGroup);
    }

    private static void Microwarpdrive(StaticData data, EdgeSink sink)
    {
        Afterburner(data, sink);
        sink.Add(FitItems.Hull, SignatureRadius, ModifierOperation.PostPercent, SignatureRadiusBonus,
            penalized: true);
    }

    private static void SubsystemSlots(StaticData data, EdgeSink sink)
    {
        // Keep the existing high/med/low edge order (and therefore modifier IDs).
        for (var i = (int)Rack.High; i >= (int)Rack.Low; i--)
        {
            var rack = FitSlots.Racks[i];
            sink.Add(FitItems.Hull, rack.Attribute, ModifierOperation.ModAdd, rack.SubsystemBonus, penalized: false);
        }
    }

    private static void SubsystemHardpoints(StaticData data, EdgeSink sink)
    {
        sink.Add(FitItems.Hull, TurretSlots, ModifierOperation.ModAdd, 1368, penalized: false);
        sink.Add(FitItems.Hull, LauncherSlots, ModifierOperation.ModAdd, 1369, penalized: false);
    }
}
