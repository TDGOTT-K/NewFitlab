using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryEffectDispatch
{
    internal readonly record struct Classification(EveOrdinaryEffectState State, string? Code = null,
        int? MissileDamageAttribute = null, bool MissileSpecialization = false,
        EveDeclarativeEffectResult? Propulsion = null, bool CloakingSkill = false, bool CombatDroneSkill = false,
        EveDeclarativeEffectResult? LocalSensorBoost = null, EveDeclarativeEffectResult? WarpStabilizer = null,
        EveDeclarativeEffectResult? LocalRepair = null, EveDeclarativeEffectResult? EnergySource = null,
        EveDeclarativeEffectResult? EwarSource = null, EveDeclarativeEffectResult? EcmSource = null,
        EveDeclarativeEffectResult? RemoteSensorBoost = null, EveDeclarativeEffectResult? DisruptionSource = null,
        EveDeclarativeEffectResult? RemoteRepair = null, EveDeclarativeEffectResult? WarpDisruption = null,
        EveDeclarativeEffectResult? ScannerSource = null, EveDeclarativeEffectResult? TargetingUtility = null,
        EveDeclarativeEffectResult? MiningSource = null, EveDeclarativeEffectResult? ExplorationSource = null,
        EveDeclarativeEffectResult? BurstJammer = null, EveDeclarativeEffectResult? Nullifier = null,
        EveDeclarativeEffectResult? SmartbombSource = null, EveDeclarativeEffectResult? RemoteTracking = null,
        EveDeclarativeEffectResult? PersonalMicroJump = null);
    private static Classification Unsupported(string code = "ORDINARY_SPECIAL_CAPABILITY_UNSUPPORTED")
        => new(EveOrdinaryEffectState.Unsupported, code);

    internal static Classification Classify(EveFitInstancePlan plan, AdmittedEveStaticData data,
        EveFitInstance item, EveTypeEffect reference, EveEffectMetadata effect, bool active)
    {
        var id = effect.Record.Id;
        var category = effect.CategoryId;
        if (id == 132 && item.CategoryId == 16) return new(EveOrdinaryEffectState.ExternalSkillState);
        if (id is 12 or 13 or 11 or 2663 or 16 or 40 or 42)
            return new(EveOrdinaryEffectState.InstallationMarker);

        // Frozen local sensor validation precedes inactive handling and uses its own fixed edge producer.
        if (item.CategoryId == 7 && id == 2670)
        {
            var error = EveOrdinaryLocalSensorBoost.Validate(plan, item, reference, effect);
            if (error is not null)
                return new(EveOrdinaryEffectState.AppliedStatic, LocalSensorBoost: new(null, error, []));
            return active ? new(EveOrdinaryEffectState.AppliedStatic,
                LocalSensorBoost: new(EveDeclarativeEffectPlan.LocalSensorBoost(plan, data, item, effect), null, []))
                : new(EveOrdinaryEffectState.InactiveState);
        }

        // Frozen stabilizer source validation also precedes inactive handling.
        if (item.CategoryId == 7 && id == 8121)
        {
            var error = EveOrdinaryWarpStabilizer.Validate(plan, item, reference, effect);
            if (error is not null)
                return new(EveOrdinaryEffectState.AppliedStatic, WarpStabilizer: new(null, error, []));
            return active ? new(EveOrdinaryEffectState.AppliedStatic,
                WarpStabilizer: new(EveDeclarativeEffectPlan.WarpStabilizer(plan, data, item, effect), null, []))
                : new(EveOrdinaryEffectState.InactiveState);
        }

        // Frozen nullifier validation precedes inactive handling and binds only its static immunity edge.
        if (item.CategoryId == 7 && id == 8117)
        {
            var error = EveOrdinaryNullifier.Validate(plan, item, reference, effect);
            if (error is not null)
                return new(EveOrdinaryEffectState.AppliedStatic, Nullifier: new(null, error, []));
            return active ? new(EveOrdinaryEffectState.AppliedStatic,
                Nullifier: new(EveDeclarativeEffectPlan.Nullifier(plan, data, item, effect), null, []))
                : new(EveOrdinaryEffectState.InactiveState);
        }

        // Frozen smartbomb source validation precedes inactive handling, without spatial damage delivery.
        if (id == 38)
        {
            var error = EveOrdinarySmartbombs.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, SmartbombSource: new(null, error, []));
        }

        // Conventional local repairs validate their sources before the state gate, but emit no static HP edge.
        if (item.CategoryId == 7 && id is 4 or 26 or 27)
        {
            var error = EveOrdinaryLocalRepairs.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, LocalRepair: new(null, error, []));
        }

        // Energy sources validate before inactive handling without applying energy to a target.
        if (item.CategoryId == 7 && id is 6184 or 6187 or 6197)
        {
            var error = EveOrdinaryEnergy.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, EnergySource: new(null, error, []));
        }

        // Targeted web/painter/grappler source qualification does not apply an effect to this fitted ship.
        if (item.CategoryId == 7 && id is 6425 or 6426)
        {
            var error = EveOrdinaryEwar.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, EwarSource: new(null, error, []));
        }

        // ECM source validation retains its metadata/attribute precedence without target probability.
        if (item.CategoryId == 7 && id == 6470)
        {
            var error = EveOrdinaryEcm.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, EcmSource: new(null, error, []));
        }

        // Remote sensor assistance qualifies only fitted source inputs, without receiver edges.
        if (item.CategoryId == 7 && id == 6427)
        {
            var error = EveOrdinaryRemoteSensorBoost.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, RemoteSensorBoost: new(null, error, []));
        }

        // Sensor/weapon disruptors qualify source channels; scripts and target effects remain separate.
        if (item.CategoryId == 7 && id is 6422 or 6423 or 6424)
        {
            var error = EveOrdinaryDisruption.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, DisruptionSource: new(null, error, []));
        }

        // Conventional remote repairs qualify amount/range sources without static HP restoration.
        if (item.CategoryId == 7 && id is 6185 or 6186 or 6188)
        {
            var error = EveOrdinaryRemoteRepairs.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, RemoteRepair: new(null, error, []));
        }

        // Warp target-rule signatures qualify source inputs only; no target rule or stopper is executed.
        if (item.CategoryId == 7 && id is 39 or 5934)
        {
            var error = EveOrdinaryWarpDisruption.Validate(plan, data, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, WarpDisruption: new(null, error, []));
        }

        // Frozen dispatch performs these validations BEFORE the ordinary state gate.
        // Until their adapters are implemented, even an inactive source is a capability rejection.
        if (BeforeGate(item, id)) return Unsupported();
        if (item.CategoryId == 8 && item.GroupId is 90 or 863 or 864 && id == 2971)
            return new(EveOrdinaryEffectState.OutsideStaticProjection);
        if (item.CategoryId == 8 && item.TypeId == 32782 && id == 103)
        {
            var launcher = plan.Instances.SingleOrDefault(i => i.Id == item.OtherId);
            if (launcher?.TypeId != 44102 || effect.Name != "defenderMissileLaunching" || category != 1)
                return Unsupported("EVE_DEFENDER_SOURCE");
            return new(item.Online ? EveOrdinaryEffectState.OutsideStaticProjection
                : EveOrdinaryEffectState.InactiveState);
        }
        if (item.CategoryId == 7 && item.GroupId == 4807 && id == 101
            || item.CategoryId == 8 && item.GroupId == 4808 && id == 12174)
            return new(item.Online ? EveOrdinaryEffectState.OutsideStaticProjection
                : EveOrdinaryEffectState.InactiveState);

        if (category == 4 && !item.Online || category == 5 && !item.Overheated
            || category is 1 or 2 && (!active || !reference.IsDefault
                && !(id is 2152 or 3674 && EveOrdinaryJumpPortal.Reviewed(data, item) == id)))
            return new(EveOrdinaryEffectState.InactiveState);

        // Scanner validation follows the state gate: inactive/nondefault activations never reach it.
        if (item.CategoryId == 7 && id is 46 or 47)
        {
            var error = EveOrdinaryScanners.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, ScannerSource: new(null, error, []));
        }
        // Other targeting utilities likewise validate only after the ordinary state gate.
        if (item.CategoryId == 7 && id is 54 or 55 or 2255)
        {
            var error = EveOrdinaryTargetingUtilities.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, TargetingUtility: new(null, error, []));
        }
        // Mining/gas source signatures and roles share the same post-state utility wrapper.
        if (item.CategoryId == 7 && id is 67 or 2726)
        {
            var error = EveOrdinaryMiningSources.Validate(item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, MiningSource: new(null, error, []));
        }
        // Analyzer/salvager source roles and signatures also follow the ordinary state gate.
        if (item.CategoryId == 7 && id is 1738 or 2757)
        {
            var error = EveOrdinaryExplorationSources.Validate(item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, ExplorationSource: new(null, error, []));
        }
        // Burst-jammer source qualification emits no receiving ECM effect and follows the state gate.
        if (item.CategoryId == 7 && id == 6714)
        {
            var error = EveOrdinaryBurstJammers.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, BurstJammer: new(null, error, []));
        }
        // Unscripted remote tracking qualifies only its local source after the ordinary state gate.
        if (item.CategoryId == 7 && id == 6428)
        {
            var error = EveOrdinaryRemoteTracking.Validate(plan, item, reference, effect);
            return error is null ? new(EveOrdinaryEffectState.OutsideStaticProjection)
                : new(EveOrdinaryEffectState.AppliedStatic, RemoteTracking: new(null, error, []));
        }
        // Only conventional personal MJD signatures are admitted; capital and field variants remain unsupported.
        if (item.CategoryId == 7 && id == 4921 && item.GroupId != 4769)
        {
            var error = EveOrdinaryPersonalMicroJump.Validate(plan, item, reference, effect);
            return new(EveOrdinaryEffectState.AppliedStatic, PersonalMicroJump: error is null
                ? new(EveDeclarativeEffectPlan.PersonalMicroJump(plan, data, item, effect), null, [])
                : new(null, error, []));
        }
        if (item.CategoryId == 7 && AfterGate(id)) return Unsupported();
        if (item.CategoryId == 8 && category == 1
            && (item.GroupId is 394 or 395 or 396 && id == 104 && effect.Name == "fofMissileLaunching"
                || item.GroupId == 479 && id == 3793 && effect.Name == "probeLaunching"
                || item.GroupId is 548 or 4088 && id == 127 && effect.Name == "torpedoLaunching"))
            return new(EveOrdinaryEffectState.OutsideStaticProjection);
        if (id is 9 or 34 or 101 && category is 1 or 2)
            return new(EveOrdinaryEffectState.OutsideStaticProjection);
        if (category is not (0 or 1 or 2 or 4 or 5)) return Unsupported("EFFECT_CATEGORY");
        if (effect.Modifiers.Count == 0)
        {
            if (EveImperativeCombatDroneSkills.Supports(item, effect))
                return new(EveOrdinaryEffectState.AppliedStatic, CombatDroneSkill: true);
            if (EveImperativeCloakingSkill.Recognizes(item, effect))
                return EveImperativeCloakingSkill.ValidMetadata(effect)
                    ? new(EveOrdinaryEffectState.AppliedStatic, CloakingSkill: true)
                    : Unsupported("EVE_CLOAK_SKILL_METADATA");
            if (id is 6730 or 6731)
                return new(EveOrdinaryEffectState.AppliedStatic,
                    Propulsion: EveOrdinaryPropulsion.Bind(plan, data, item, effect));
            if (EveImperativeMissileSpecializations.Supports(item, effect))
                return new(EveOrdinaryEffectState.AppliedStatic, MissileSpecialization: true);
            var attribute = EveImperativeMissileSkills.DamageAttribute(item, id);
            return attribute.HasValue ? new(EveOrdinaryEffectState.AppliedStatic,
                MissileDamageAttribute: attribute) : Unsupported("IMPERATIVE_EFFECT_ADAPTER_MISSING");
        }
        return new(EveOrdinaryEffectState.AppliedStatic);
    }

    private static bool BeforeGate(EveFitInstance item, int id)
        => id is 8037 or 6995
        || item.CategoryId == 8 && item.GroupId == 908 && id is 6848 or 6849
        || item.CategoryId == 7 && (item.GroupId == 53 && id == 10
            || item.GroupId == 862 && id == 101 || item.GroupId == 76 && id == 48
            || item.GroupId == 1770 && id is 6732 or 6733 or 6734 or 6735 or 6736
            || id is 3380
                or 7166 or 4936 or 5275 or 6651 or 6652);

    private static bool AfterGate(int id)
        => id is 4921 or 6208 or 12126 or 6063 or 4928 or 6484 or 12916
            or 8364
            or 6476 or 6477 or 6478 or 6479 or 6481 or 6482 or 6513;
}
