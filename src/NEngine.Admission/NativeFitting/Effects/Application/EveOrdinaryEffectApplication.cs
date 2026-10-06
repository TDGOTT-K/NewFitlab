using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public static class EveOrdinaryEffectApplication
{
    public static EveOrdinaryEffectResult Compile(EveFitInstancePlan instances, AdmittedEveStaticData data)
        => CompileCore(instances, data, false);

    public static EveOrdinaryEffectResult CompileWithInstallation(EveFitInstancePlan instances,
        AdmittedEveStaticData data) => CompileCore(instances, data, true);

    private static EveOrdinaryEffectResult CompileCore(EveFitInstancePlan instances, AdmittedEveStaticData data,
        bool validateInstallation)
    {
        var coverage = new List<EveOrdinaryEffectCoverage>();
        var bindings = new List<EveDeclarativeSemanticBinding>();
        var expansions = new List<EveDeclarativeEffectPlan>();
        if (instances.Binding != data.Binding || instances.SubsetSha256 != data.SubsetSha256
            || instances.SourceManifestSha256 != data.SourceManifestSha256)
            return new(null, new(EveOrdinaryEffectFailure.DataBinding, "DATA_BINDING", "data"), coverage, bindings);
        var hull = validateInstallation ? EveOrdinaryHullValidation.Validate(instances) : null;
        if (hull?.SourceFault is { } fault)
            return new(null, new(EveOrdinaryEffectFailure.Hull, fault.Code,
                $"instances[{fault.InstanceIndex}]/attributes[{fault.AttributeId}]"), coverage, bindings,
                null, null, Array.Empty<EveOrdinarySkillDiagnostic>(), hull);
        var stateDiagnostics = EveOrdinaryStateValidation.Validate(instances);
        var skillDiagnostics = validateInstallation ? EveOrdinarySkillDiagnostics.Project(instances)
            : Array.Empty<EveOrdinarySkillDiagnostic>();
        var installation = validateInstallation ? EveOrdinaryInstallationValidation.Validate(instances) : null;
        EveOrdinaryEffectError? firstError = hull is { Status: EveOrdinaryHullStatus.Rejected }
            ? new(EveOrdinaryEffectFailure.Hull, hull.Diagnostics[0].Code, hull.Diagnostics[0].Details.FieldPath)
            : null;
        if (stateDiagnostics.Count != 0)
            firstError ??= new(EveOrdinaryEffectFailure.State, stateDiagnostics[0].Code,
                $"instances[{stateDiagnostics[0].InstanceIndex}]/state");
        if (skillDiagnostics.Count != 0)
            firstError ??= new(EveOrdinaryEffectFailure.Skill, skillDiagnostics[0].Code,
                skillDiagnostics[0].Diagnostic.Path);
        if (installation is { Succeeded: false })
            firstError ??= new(EveOrdinaryEffectFailure.Installation, installation.Diagnostics[0].Code,
                $"instances[{installation.Diagnostics[0].Origin.InstanceIndex}]/installation");
        var dogma = data.TypeDogma.ToDictionary(d => d.Record.Id);
        var effects = data.Effects.ToDictionary(e => e.Record.Id);
        var states = instances.DeclaredStates.ToDictionary(s => s.InstanceId, StringComparer.Ordinal);
        for (var i = 0; i < instances.Instances.Count; i++)
        {
            var item = instances.Instances[i];
            if (item.TypeId == 0 || !dogma.TryGetValue(item.TypeId, out var typeDogma)) continue;
            states.TryGetValue(item.Id, out var declared);
            for (var j = 0; j < typeDogma.Effects.Count; j++)
            {
                var reference = typeDogma.Effects[j];
                var effect = effects[reference.EffectId];
                var classification = EveOrdinaryEffectDispatch.Classify(instances, data, item, reference,
                    effect, declared?.Active == true);
                EveOrdinaryEffectError? error = null;
                var state = classification.State;
                int? targets = null;
                if (classification.Code is { } code)
                    error = new(EveOrdinaryEffectFailure.Capability, code,
                        $"instances[{i}]/effects[{j}]", coverage.Count);
                else if (state == EveOrdinaryEffectState.AppliedStatic)
                {
                    var result = classification.Propulsion ?? classification.LocalSensorBoost
                        ?? classification.WarpStabilizer ?? classification.LocalRepair ?? classification.EnergySource
                        ?? classification.EwarSource ?? classification.EcmSource
                        ?? classification.RemoteSensorBoost ?? classification.DisruptionSource
                        ?? classification.RemoteRepair ?? classification.WarpDisruption ?? classification.ScannerSource
                        ?? classification.TargetingUtility ?? classification.MiningSource
                        ?? classification.ExplorationSource ?? classification.BurstJammer ?? classification.Nullifier
                        ?? classification.SmartbombSource ?? classification.RemoteTracking
                        ?? classification.PersonalMicroJump
                        ?? (classification.MissileDamageAttribute is { } attribute
                        ? new EveDeclarativeEffectResult(EveDeclarativeEffectPlan.ImperativeMissileSkill(
                            instances, data, item, effect, attribute), null, [])
                        : classification.MissileSpecialization
                        ? new EveDeclarativeEffectResult(EveDeclarativeEffectPlan.ImperativeMissileSpecialization(
                            instances, data, item, effect), null, [])
                        : classification.CloakingSkill
                        ? new EveDeclarativeEffectResult(EveDeclarativeEffectPlan.ImperativeCloakingSkill(
                            instances, data, item, effect), null, [])
                        : classification.CombatDroneSkill
                        ? new EveDeclarativeEffectResult(EveDeclarativeEffectPlan.ImperativeCombatDroneSkill(
                            instances, data, item, effect), null, [])
                        : EveDeclarativeEffectExpansion.Compile(instances, data, item.Id, reference.EffectId));
                    bindings.AddRange(result.SemanticBindings);
                    if (result.Expansion is { } expansion)
                    {
                        expansions.Add(expansion);
                        targets = expansion.Edges.Count;
                        if (targets == 0) state = EveOrdinaryEffectState.ResolvedNoTargets;
                    }
                    else
                    {
                        state = EveOrdinaryEffectState.Unsupported;
                        error = new(EveOrdinaryEffectFailure.Declaration, result.Error!.Code,
                            result.Error.Path, coverage.Count, result.Error);
                    }
                }
                firstError ??= error;
                coverage.Add(new(i, j, item.Id, item.TypeId, item.GroupId, item.CategoryId, reference.EffectId,
                    effect.Name, effect.CategoryId, reference.IsDefault, item.Online, item.Overheated, declared,
                    typeDogma.Record, effect.Record, state, targets, error));
            }
        }
        var resourceError = EveOnlineResourceEdges.Append(instances, data, expansions);
        firstError ??= resourceError;
        var pilotError = EvePilotMissileDamage.Append(instances, data, expansions);
        firstError ??= pilotError;
        // Retain ordered diagnostics from all effects, but never publish a partial executable plan.
        return new(firstError is null ? new(instances, expansions, coverage, bindings) : null,
            firstError, coverage, bindings, stateDiagnostics, installation, skillDiagnostics, hull);
    }
}
