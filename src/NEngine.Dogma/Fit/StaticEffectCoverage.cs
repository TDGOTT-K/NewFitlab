using System.Collections.Generic;
using NEngine.Data;
using NEngine.Data.Export;
namespace NEngine.Dogma.Fit;
/// <summary>S1 static attribute coverage, distinct from the compiler's runtime exclusions.</summary>
public static partial class StaticEffectCoverage {
    /// <summary>Pinned SDE category names; #136 scope decision, not gameplay admission rules.</summary>
    public static IReadOnlyList<EffectCoverageScope> Scope { get; } = [
        new(6, "Ship", true, "S1 ships"),
        new(7, "Module", true, "S1 modules"),
        new(8, "Charge", true, "S1 charges"),
        new(16, "Skill", false, "section 5 historical inventory; not in the explicit S1 fitting class list"),
        new(18, "Drone", true, "S1 drones"),
        new(20, "Implant", true, "S1 implants and boosters (group 303) share category 20"),
        new(22, "Deployable", false, "non-fitting deployable/world objects outside S1 building fits"),
        new(23, "Starbase", true, "S1 buildings, including control towers and starbase fitting types"),
        new(32, "Subsystem", true, "S1 subsystems"),
        new(40, "Sovereignty Structures", false, "non-fitting deployable/world objects outside S1 building fits"),
        new(46, "Orbitals", false, "non-fitting deployable/world objects outside S1 building fits"),
        new(65, "Structure", true, "S1 Upwell structures"),
        new(66, "Structure Module", true, "S1 structure modules"),
        new(87, "Fighter", false, "section 5 historical inventory; not in the explicit S1 fitting class list"),
    ];
    public static EffectCoverageStatus Classify(StaticData data, in EffectDef effect,
        EffectCoverageCategory category, string detail, out string reason) {
        if (effect.EffectId == ShieldCommandBurst.EffectId) return ShieldCommandBurst.StaticCoverage(out reason);
        if (effect.EffectId is 6732 or 6734 or 6753 or 6672 or 6481 or 6482)
            return AttributedCoverage(effect.EffectId, out reason);
        reason = detail; if (effect.EffectId == 6719) return PanicStaticCoverage(out reason);
        if (category is EffectCoverageCategory.Generic or EffectCoverageCategory.Handler
            || category == EffectCoverageCategory.Marker && effect.EffectId == 132) // skillLevel substitution
            return EffectCoverageStatus.Implemented;
        if (category == EffectCoverageCategory.Marker) return EffectCoverageStatus.NoStaticAttributeEffect;
        if (category == EffectCoverageCategory.Gap) return EffectCoverageStatus.Unimplemented;
        if (effect.EffectId is 4491 or 4492) return GallenteMinmatarSourceCoverage(effect.EffectId, out reason);
        if (effect.EffectId == 6427) // #188: 11 audited bearers; published/script captures; independent bonuses.
        {
            reason = "SDE 3503375 remoteSensorBoostFalloff binds fitted source 6/73/54/2044; "
                + "all eight published bearers have unchanged Pyfa Effect6427 and legacy EveSensorBoost "
                + "source dispatch; 24 legitimate online/active controls preserve fitted attributes; "
                + "scripts 3597/3598/6488, skills/rigs/implants 1360/1445/1449 and overload 5757 "
                + "independently modify source attributes through the generic compiler; "
                + "hull effect 12277 has no SDE bearer; recipient range/scan/sensor assistance, "
                + "falloff, resistance, immunity, payment and lifecycle remain unimplemented runtime";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // #169: 35 bearers, nine source pairs including both bound Abyssal families; Target write still needs C7.
        if (effect.EffectId == 39)
        {
            reason = "SDE 3503375 warpDisrupt has only targetID ItemModifier 105 -> 104 (ModAdd); "
                + "recipient warp prevention remains unimplemented C7; Pyfa Effect39 returns outside "
                + "projected context and frozen legacy validates/projects final source parameters "
                + "without source attribute writes; all 29 published references are default group52 modules; "
                + "genuine online/active civilian, conventional, heavy/officer and source-bound Abyssal "
                + "controls preserve fitted source values; independent skill/hull effects 1410/3495/3514/1922 "
                + "and overload effect 3174 calculate source bonuses through the generic compiler";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        if (effect.EffectId is 1022 or 1023) return ClassifyStarbaseAnchoring(out reason);
        if (effect.EffectId == 1738) return ClassifyHacking(out reason);
        if (effect.EffectId == 2481) return WarpStructureStaticCoverage(out reason);
        if (effect.EffectId is 4489 or 4490) return AmarrCaldariSuperweaponStaticCoverage(effect.EffectId, out reason);
        if (effect.EffectId == 5934) { // #170 /6072106214: five recipient rules are C7, not source fitting.
            reason = "SDE 3503375 warpScrambleBlockMWDWithNPCEffect has five recipient rules: "
                + "targetID 105 -> 104 ModAdd, skill3454 1350 -> 1349 ModAdd, 1470 -> 1470 PostAssignment "
                + "and EffectStopper 6441/6442; complete 30-bearer audit retains 28 published default "
                + "group52 modules; unchanged Pyfa Effect5934 returns outside projected context, "
                + "while frozen legacy validates/projects all five rules without source writes; "
                + "genuine online/active conventional, named/storyline, faction, heavy/officer, "
                + "Keres/Garmur and both native bound Abyssal controls preserve fitted source values; "
                + "all twelve official dynamic mappings and complete legal rolls use unchanged real APIs; "
                + "source bonuses remain independent generic effects 1410/3367/3371/4620/3174; "
                + "Pyfa omits 1470 assignment and explicit stoppers: adopt complete SDE/legacy target set "
                + "at medium confidence; recipient warp/MWD/MJD/MJFG/fighter stopping and lifecycle "
                + "remain unimplemented C7, with no static source write or admission expansion";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        if (effect.EffectId == 6222) return StructureScrambleStaticCoverage(out reason);
        if (effect.EffectId == 6422) return SensorDampStaticCoverage(out reason);
        if (effect.EffectId == 6423) return GuidanceDisruptorStaticCoverage(out reason);
        if (effect.EffectId == 6424) return TrackingDisruptorStaticCoverage(out reason);
        if (effect.EffectId == 6425) return TargetPainterStaticCoverage(out reason);
        if (effect.EffectId is 6848 or 6849) return FocusedWarpScriptStaticCoverage(out reason);
        foreach (var modifier in data.Modifiers(effect))
        {
            if (modifier.Func == ModifierFunc.EffectStopper) continue;
            reason = $"attribute modifier {modifier.ModifyingAttributeId} -> {modifier.ModifiedAttributeId} "
                + $"in {modifier.Domain} domain is excluded from static fitting; {detail}";
            return EffectCoverageStatus.Unimplemented;
        }
        // Auto-decision #152 / 6071720495; current 12.1 step 5, not proof of a negative.
        if (effect.EffectId == 901)
        {
            reason = "SDE 3503375 onlineForStructures has no modifierInfo, attribute bindings or expressions; "
                + "complete 192-bearer audit retains all 178 published category23 Starbase references; "
                + "unchanged Pyfa v2.68.0 uses DummyEffect and frozen legacy has no static 901 implementation; "
                + "both reference admission routes reject Starbases, so paired captures remain unsupported "
                + "and no base or final values are certified; public POS documentation describes operation, "
                + "not static attribute writes; auto-decision #152 / 6071720495 and current 12.1 step 5 "
                + "classify no-static at medium confidence; CPU/PG load, fuel, reinforcement and online-state "
                + "consequences remain separate runtime structure behavior and unimplemented; "
                + "independent installation effects, tower bonuses and all existing attributes remain unchanged";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        if (effect.EffectId is 10 or 34)
        {
            reason = "SDE 3503375 has no modifierInfo; discharge/duration/range/falloff/tracking "
                + "bind firing parameters, not attribute transformations; Pyfa Effect10/34 set reload metadata "
                + "without attribute writes; frozen legacy excludes weapon/drone attack lifecycles; "
                + "damage output uses final attributes via existing derived statistics";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        if (effect.EffectId == 12174) return DotLauncherStaticCoverage(out reason);
        if (effect.EffectId == 9)
        {
            reason = "SDE 3503375 missileLaunching has no modifierInfo or attribute bindings; "
                + "184 published missile charges reference this deployment action; Pyfa v2.68.0 uses "
                + "DummyEffect without attribute writes; frozen legacy excludes weapon activation lifecycle; "
                + "paired loaded-launcher captures preserve static attributes and existing damage readouts; "
                + "missile flight timing, acceleration, arrival and expiry remain unresolved in #147";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        if (effect.EffectId == 263)
        {
            reason = "SDE 3503375 barrage has no modifierInfo; discharge 6, duration 51, range 54, "
                + "falloff 328 and tracking 160 bind attack parameters, not attribute transformations; "
                + "all 168 published references are non-default (167 projectile weapons and one energy weapon); "
                + "Pyfa v2.68.0 uses DummyEffect without attribute writes; frozen legacy leaves the "
                + "non-default action inactive; paired captures preserve static attributes; "
                + "separate passive effects 253/254 write barrage aliases through the generic compiler; "
                + "no barrage damage formula or runtime attack support is added";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // #189: all ten bearers audited; twelve genuine paired controls cover all eight published variants.
        if (effect.EffectId == 6428)
        {
            reason = "SDE 3503375 shipModuleRemoteTrackingComputer has no modifierInfo; "
                + "6/73/54/2044 bind source activation/range, 2135 binds recipient assistance impedance; "
                + "all eight published references are default group209 modules (two unpublished bearers); "
                + "actual Pyfa Effect6428 returns in fitted module context and frozen legacy "
                + "EveStaticUtilityActivation/EveRemoteTracking validates final source parameters without writes; "
                + "twelve genuine online/active pairs cover every published variant, both scripts and "
                + "Scimitar/Oneiros bonuses; common source attributes and statistics remain unchanged; "
                + "legacy activation additionally reads unchanged declared default maxGroupActive=0; "
                + "separate generic 1360/1445/1449 skill, 3599/3600/3686 script, "
                + "2489/2490/3568/3569/3570/3571/4576/4577 hull and 5754 overload effects supply source bonuses; "
                + "recipient Gunnery tracking/optimal/falloff application, range and lifecycle remain unimplemented C7";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // #178: all 12 bearers and 14 genuine online/active source pairs; no recipient simulation.
        if (effect.EffectId == 6714)
        {
            reason = "SDE 3503375 ECMBurstJammer has no modifierInfo; discharge 6, duration 73 and radius 142 "
                + "bind source activation parameters, resistance 2253 binds the recipient; "
                + "all 11 published references are default group80 modules, with one unpublished bearer; "
                + "actual Pyfa Effect6714 returns outside projected context, while frozen legacy "
                + "EveBurstJammer validates final source parameters without attribute writes; "
                + "genuine online/active captures of every published variant and skill/hull/rig/implant "
                + "controls preserve fitted source attributes and statistics; separate generic effects "
                + "1318/2491/2492/1434/2812/4799 provide source bonuses, 3182 supplies overload strength "
                + "and 6660 writes fitted bubble immunity; area ECM recipients and lock breaking remain "
                + "unimplemented C7, and the source cycle is not a recipient jam duration";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // #168 decision6072063144: source fitting and recipient application are distinct.
        // Current 12.1 step 5 covers families without admitted reference implementations;
        // rejected Starbase/civilian probes are capture limits, not no-write measurements.
        if (effect.EffectId == 6426)
        {
            reason = "SDE 3503375 remoteWebifierFalloff has no modifierInfo or expression; "
                + "6/73/54/2044 bind source activation/range, not attribute writes; complete 33-bearer "
                + "audit finds 30 published default references: 19 group65 webs (including civilian30328 "
                + "and dynamic47702), eight group1672 grapplers and three category23/group441 batteries; "
                + "three unpublished group65 bearers include15419 with separate target-write effect586; "
                + "actual Pyfa v2.68.0 Effect6426 is active/projected, returns outside projected context "
                + "and only writes recipient maxVelocity from final source speedFactor/range/falloff; "
                + "frozen legacy EveEwar validates supported ship sources as outside_static_projection "
                + "and reads final parameters without source edges, with separate runtime EWAR delivery; "
                + "five genuine online/active ship pairs preserve common source attributes and statistics, "
                + "including Huginn range, Vindicator strength, ordinary and officer grapplers; "
                + "skill1410, hull1921/4485 and overload3174 independently modify source cost/range/strength; "
                + "installation/online13/16/901/1022/1023 remain separate effects; "
                + "both references reject Starbase fits, Pyfa rejects battery Module construction, "
                + "and legacy rejects civilian30328 with EVE_EWAR_METADATA; paired Starbase/civilian "
                + "captures remain unsupported, with no battery fitted values certified; "
                + "plain EFT dynamic47702 lacks a bound mutated instance, so no Abyssal values are certified; "
                + "public POS/EWAR documentation describes recipient speed/range, not a source write; "
                + "decision6072063144/current 12.1 step5 establishes whole-effect static no-write "
                + "at medium confidence without widening admission; recipient movement, range/falloff, "
                + "resistance, stacking, payment and lifecycle remain runtime for later C7";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        if (effect.EffectId == 6690) return ClassifyRemoteWebifierEntity(out reason);
        if (effect.EffectId == 6692) return TargetPaintEntityStaticCoverage(out reason);
        if (effect.EffectId == 6693) return ClassifyRemoteSensorDampEntity(out reason);
        if (effect.EffectId == 569) return MissileEntityStaticCoverage(out reason);
        // #155: ship controls establish source-only parameters; category-23 batteries remain uncapturable.
        if (effect.EffectId == 6470)
        {
            reason = "SDE 3503375 remoteECMFalloff has no modifierInfo; discharge 6, duration 73, range 54, "
                + "falloff 2044 and recipient resistance 2253 bind ECM activation and target inputs, not source "
                + "attribute writes; 60 bearers include 43 published group201 ship ECM modules, 12 published "
                + "category23/group439 batteries and five unpublished modules, all with 6470 as default; "
                + "paired online/active controls across five fitted ship ECMs preserve strength, range, falloff, "
                + "cycle and cost while Pyfa Effect6470 and frozen legacy EveEcm only project recipient ECM; "
                + "installation/online, generic source bonuses and overload remain separate effects; battery fits "
                + "are rejected by both reference admission paths, so no battery pair is claimed; recipient ECM "
                + "delivery, probability, locks, timing and battery lifecycle remain unimplemented C7/runtime";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        if (effect.EffectId == 6185) return RemoteHullStaticCoverage(out reason);
        if (effect.EffectId is 6188 or 6186)
        {
            reason = "SDE 3503375 has no modifierInfo; discharge 6, duration 73, range 54, falloff 2044 "
                + "and recipient resistance 2116 bind remote repair parameters, not attribute writes; "
                + "45 armor / 44 shield published module references are default actions; "
                + "Pyfa v2.68.0 Effect6188/6186 return outside projected context and only append recipient "
                + "repair readouts there; frozen legacy EveRepairs reads final source amount 84/68 and "
                + "activation/range parameters without static writes; paired online/active source captures "
                + "retain static attributes and zero local repair output, including generic skill/hull bonuses; "
                + "recipient HP restoration, range application and repair lifecycle remain unimplemented C8";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // 自动判定 #153: literal fitted activation cost and assumed NOS credit are distinct.
        // Whole pinned families and unchanged native source handlers, including bound mutations, are audited.
        if (effect.EffectId is 6197 or 6187)
        {
            reason = "SDE 3503375 has no modifierInfo; 6/73/54/2044/2045 bind fitted energy parameters; "
                + "58 NOS / 57 neutralizer published default group68/71 modules include eight Abyssal outputs; "
                + "complete 65/65 bearer audit and unchanged Pyfa Effect6197/6187 / legacy EveEnergy dispatch; "
                + "genuine ordinary and native bound online/active controls retain canonical source parameters; "
                + "Pyfa active NOS explicitly writes capacitorNeed=-powerTransferAmount as assumed credit; "
                + "auto-decision #153 adopts actual fitted activation cost from SDE/legacy, preserves raw Pyfa "
                + "evidence and excludes only that Pyfa source value through the existing comparison mechanism; "
                + "independent generic skill/hull/rig/implant and overload3002 modifiers remain applied; "
                + "neutralizer cost and drain capability remain separate, with no source write in Effect6187; "
                + "target-dependent NOS success, credit/drain, distance/resistance and lifecycle remain "
                + "unimplemented C6; this verdict does not establish runtime capacitor delivery";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // #159: complete pinned records, genuine handlers and paired hull/skill source controls.
        if (effect.EffectId == 6184)
        {
            reason = "SDE 3503375 has no modifierInfo; discharge 6, duration 73, range 54, falloff 2044 "
                + "and recipient resistance 2116 bind remote capacitor transfer parameters, not attribute writes; "
                + "all 37 published module references are default actions; Pyfa v2.68.0 Effect6184 returns "
                + "outside projected context and only adds a recipient capacitor drain/fill readout there; "
                + "frozen legacy EveEnergy reads final source amount 90 and activation/range parameters "
                + "without static writes; paired online/active source captures preserve static attributes "
                + "and statistics, including generic skill/hull bonuses 5607/5121/2133/1181/1182/1183/1184; "
                + "recipient capacitor delivery, distance application and lifecycle remain unimplemented C8";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // #177: complete pinned 15-bearer audit and loaded, legal paired source captures for every type.
        if (effect.EffectId == 8037)
        {
            reason = "SDE 3503375 ChainLightning has no modifierInfo; discharge 6, duration 51 and range 54 "
                + "bind activation parameters, not attribute transformations; all 15 published references "
                + "are default group4060 modules; Pyfa Effect8037 inherits BaseEffect.handler and frozen "
                + "legacy EveVorton validates/projects final source parameters without static writes; "
                + "loaded online/active controls on the three eligible hulls preserve source attributes, "
                + "including independent charge 596/804, skill 8034/8035/8036/8039/8041/8042/8044/8045/8046/8065 "
                + "and hull 8048/8053/8054/8056 modifiers; target damage/application and arcs remain "
                + "unimplemented; existing exclusions of unsupported total damage remain unchanged";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // Auto-decision #172: preserve the official fitted default; legacy's synthetic zero is not adopted.
        // tools/capture/disintegrator_actions.py audits all bearers and unchanged source handlers.
        if (effect.EffectId == 6995)
        {
            reason = "SDE 3503375 targetDisintegratorAttack has no modifierInfo or expression; "
                + "6/51/54/160 bind activation/range/tracking, with no falloff binding; all 241 bearers "
                + "include 20 published default group1986 modules (six small/medium/large, two capital) "
                + "and 221 unpublished NPCs outside S1; genuine loaded online/active controls cover "
                + "every published variant on permitted hulls, with unchanged source charge/hull/skill bonuses; "
                + "actual Pyfa Effect6995 only sets reload metadata=1000 ms; frozen legacy EveEntropic "
                + "validation synthesizes missing falloff158=0 in both states; auto-decision #172 adopts "
                + "SDE default158=1 and generic effect298 (All5=1.25), rejecting that synthetic static override; "
                + "raw reference disagreement remains retained; no comparison policy changes; separate generic "
                + "charge/hull/skill effects calculate source cost/period/range/damage/tracking/ramp inputs; "
                + "hard optimal cutoff, target damage, spool-up and activation lifecycle remain unimplemented "
                + "runtime/weapon projection; fitted falloff default does not establish a combat range tail; "
                + "existing unsupported total-damage exclusions remain unchanged";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // #166: audited reload/action boundary; incomplete dynamic EFT captures certify neither mutation nor runtime.
        if (effect.EffectId == 67)
        {
            reason = "SDE 3503375 miningLaser binds discharge 6, duration 73 and range 54; "
                + "complete 42-bearer audit includes 34 published default group54/464/483/2004 modules; "
                + "actual unchanged Pyfa Effect67 assigns only private reload metadata=1000 ms, "
                + "while mining readouts consume final source attributes; frozen legacy "
                + "EveStaticUtilityActivation/MiningModules validates source parameters without writes; "
                + "27 genuine ordinary/crystal-loaded online/active pairs preserve fitted source values; "
                + "separate effect1212, crystal, skill and hull modifiers remain applied; "
                + "nine dynamic templates lack native bound instances in EFT and have no successful captures; "
                + "approved decision6072004465 establishes the common source-static boundary, "
                + "not mutation admission or values; reload, extraction, residue, critical output, "
                + "payment and mining lifecycle remain runtime and unimplemented";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        if (effect.EffectId == 2726)
        {
            reason = "SDE 3503375 miningClouds binds discharge 6, duration 73 and range 54; "
                + "all ten published references are default gas scoop/harvester modules, including two "
                + "Abyssal outputs; actual Pyfa Effect2726 inherits BaseEffect.handler and frozen legacy "
                + "EveStaticUtilityActivation validates the retained gas source without attribute writes; "
                + "legal online/active controls for every ordinary variant and both native bound mutations "
                + "preserve fitted source values; independent 2727/8313/8315/8229/8300/8301/12331/12557/12538/12541 "
                + "calculate skill/hull source bonuses; Pyfa mining-rate and legacy assumed-cycle capacitor "
                + "readouts are derived source outputs, not cloud extraction, payment or delivery; "
                + "gas sites, range eligibility, residue, critical yields and extraction lifecycle "
                + "remain unimplemented";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // SDE 3503375 debuffLance: offensive/active without modifierInfo; 6/73 are activation inputs.
        // Type descriptions place damage, capacitor waves, recipient debuffs and self restrictions after firing.
        // The four published lances separately reference passive effect 11714: 5425 -> ship/2454.
        // That fitted cloaking write belongs to the generic compiler, not to firing effect 11691.
        if (effect.EffectId == 11691 && data.Modifiers(effect).IsEmpty)
        {
            reason = "SDE 3503375 debuffLance has no modifierInfo; discharge 6 and duration 73 "
                + "bind activation parameters, not static attribute writes; "
                + "published lance descriptions place damage, capacitor wave, recipient debuffs and timed "
                + "self restrictions after firing; these runtime actions are not implemented; "
                + "the separate passive effect 11714 applies fitted cloaking modifier 5425 -> ship/2454 "
                + "through the generic compiler";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // #167 decision6072029371 / 12.1(5), medium confidence: rejected POS probes do not certify fitted values.
        if (effect.EffectId == 1199 && data.Modifiers(effect).IsEmpty)
        {
            reason = "SDE 3503375 targetAttackForStructures has no modifierInfo or expression; "
                + "6/51/54/158/160 bind attack parameters; complete 31-bearer audit finds "
                + "30 published default category23/group430 mobile laser sentries and one unpublished bearer; "
                + "no Module or Upwell bearer provides an alternative admitted control; "
                + "Pyfa v2.68.0 has no Effect1199 and uses DummyEffect; frozen legacy has no 1199 "
                + "handler/modifier path and rejects real Starbase fits before effect evaluation; "
                + "public POS documentation describes attack, tower and ammunition inputs, "
                + "not a static attribute write by 1199; decision6072029371/current 12.1 step5 "
                + "classifies no-static at medium confidence; genuine control-tower/battery "
                + "paired captures remain unsupported in both references, with no fitted values certified; "
                + "installation/online 901/1022/1023, tower bonuses and crystal/ammunition effects "
                + "remain separate, while targeting, "
                + "damage and firing lifecycle remain runtime and unimplemented";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        // Auto-decision6071974091 (#165); tools/capture/projectile_entities_audit.py checks pinned routes.
        if (effect.EffectId == 1086 && data.Modifiers(effect).IsEmpty)
        {
            reason = "SDE 3503375 projectileFiredForEntities has no modifierInfo or expression; all 36 "
                + "published category-23/group-426 and group-449 batteries use it as a default effect; "
                + "pinned Pyfa has no POS fitting route or handler and frozen legacy rejects starbase fits; "
                + "public POS documentation gives no static attribute contribution for this effect; "
                + "decision6071974091 and 12.1 step 5 establish whole-effect no-static at medium confidence; "
                + "separate tower/ammunition effects remain unchanged; unsupported POS capture boundary "
                + "is a limitation, not evidence of base or final values; firing lifecycle remains unimplemented";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        if (effect.EffectId == 2413 && data.Modifiers(effect).IsEmpty)
        {
            reason = "SDE 3503375 snowBallLaunching has no modifierInfo or attribute bindings; all 42 "
                + "published category-8 festival-charge bearers are audited alongside two unpublished "
                + "charges and two expired special-edition charges; pinned Pyfa dispatches the missing "
                + "effect through its empty fallback and frozen legacy has no static adapter; public "
                + "festival documentation establishes no attribute write; decision6071721551 and 12.1 step 5 "
                + "classify no-static at medium confidence, not successful reference coverage; ordinary loaded "
                + "legacy controls fail SDE_ATTRIBUTE_MISSING (33571/114); the two category-8 "
                + "structure charges require unsupported Starbase/Upwell admission and remain inventory "
                + "limitations, not fabricated captures; effect 598 ammoSpeedMultiplier independently "
                + "writes 204 -> 51 through the generic compiler; missile flight and launch lifecycle "
                + "remain runtime behavior and #147 is unchanged";
            return EffectCoverageStatus.NoStaticAttributeEffect;
        }
        if (effect.EffectId == 54) return ClassifyPassiveTargeting(out reason);
        if (effect.EffectId is 6476 or 6477) return AreaWebOrNeutStaticCoverage(effect.EffectId, out reason);
        if (effect.EffectId == 6735) return InformationBurstStaticCoverage(out reason);
        if (effect.EffectId == 2255) return TractorBeamStaticCoverage(out reason);
        if (effect.EffectId == 6694) return NpcWeaponDisruptorStaticCoverage(out reason);
        if (effect.EffectId == 6687) return NpcRemoteArmorRepairStaticCoverage(out reason);
        if (effect.EffectId == 6688) return NpcRemoteShieldBoosterStaticCoverage(out reason);
        if (effect.EffectId == 6689) return NpcRemoteHullRepairStaticCoverage(out reason);
        if (effect.EffectId == 6691) return EntityEnergyNeutralizerStaticCoverage(out reason);
        if (effect.EffectId == 6216) return StructureNeutralizerStaticCoverage(out reason);
        if (effect.EffectId == 6685) return StructureEcmStaticCoverage(out reason);
        if (effect.EffectId is 6682 or 6683 or 6686) return StructureEwarStaticCoverage(effect.EffectId, out reason);
        if (effect.EffectId == 7166) return MutadaptiveRepairStaticCoverage(out reason);
        if (effect.EffectId == 6652) return AncillaryRemoteShieldStaticCoverage(out reason);
        if (effect.EffectId == 6695) return EntityEcmStaticCoverage(out reason);
        if (effect.EffectId == 6696) return StarbaseNeutralizerStaticCoverage(out reason);
        if (effect.EffectId == 47) return CargoScanStaticCoverage(out reason);
        if (effect.EffectId == 46) return ShipScanStaticCoverage(out reason);
        if (effect.EffectId == 6651) return AncillaryArmorStaticCoverage(out reason);
        if (effect.EffectId is 2757 or 5163) return SalvagingFamilyStaticCoverage(effect.EffectId, out reason);
        if (effect.EffectId is 4 or 26 or 27 or 4936 or 5275 or 48 or 38 or 101 or 103 or 104 or 127
            or 2971 or 6443 or 6472 or 6473 or 6474 or 6485 or 55 or 3793 or 4921 or 6208
            or 12126 or 6201 or 7120 or 8093 or 8364)
            return EffectCoverageStatus.NoStaticAttributeEffect;
        return RuntimeResidualCoverage(effect.EffectId, detail, out reason);
    }
}
