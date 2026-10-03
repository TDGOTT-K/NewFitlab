using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public static class EveOrdinaryEffectApplication
{
    public static EveOrdinaryEffectApplicationResult Compile(EveFitInstancePlan instances,
        AdmittedEveStaticData data)
    {
        var instanceCoverage = new List<EveOrdinaryInstanceCoverage>();
        var coverage = new List<EveOrdinaryEffectCoverage>();
        var selections = new List<EveOrdinaryEffectSelection>();
        var bindings = new List<EveDeclarativeSemanticBinding>();
        if (instances.Binding != data.Binding || instances.SubsetSha256 != data.SubsetSha256
            || instances.SourceManifestSha256 != data.SourceManifestSha256)
            return new(null, new(EveOrdinaryEffectFailure.DataBinding, "DATA_BINDING", "data", null, null),
                instanceCoverage, coverage, bindings);
        var dogmas = data.TypeDogma.ToDictionary(d => d.Record.Id);
        var effects = data.Effects.ToDictionary(e => e.Record.Id);
        var states = instances.DeclaredStates.ToDictionary(s => s.InstanceId, StringComparer.Ordinal);
        for (var ordinal = 0; ordinal < instances.Instances.Count; ordinal++)
        {
            var item = instances.Instances[ordinal];
            states.TryGetValue(item.Id, out var state);
            dogmas.TryGetValue(item.TypeId, out var dogma);
            if (item.TypeId == 0)
            {
                instanceCoverage.Add(new(ordinal, item, state, EveOrdinaryInstanceState.PilotSkipped,
                    dogma?.Record, null, null));
                continue;
            }
            data.TryGetRecord(EveStaticTable.Groups, item.GroupId, out var group);
            data.TryGetRecord(EveStaticTable.Categories, item.CategoryId, out var category);
            var kind = dogma is null ? EveOrdinaryInstanceState.TypeDogmaMissing
                : dogma.Effects.Count == 0 ? EveOrdinaryInstanceState.EmptyEffects
                : EveOrdinaryInstanceState.HasEffects;
            instanceCoverage.Add(new(ordinal, item, state, kind, dogma?.Record, group, category));
            if (dogma is null) continue;
            for (var effectOrdinal = 0; effectOrdinal < dogma.Effects.Count; effectOrdinal++)
            {
                var reference = dogma.Effects[effectOrdinal];
                var effect = effects[reference.EffectId];
                void Covered(EveOrdinaryEffectState status, string? reason = null, int? targets = null)
                    => coverage.Add(new(ordinal, effectOrdinal, item, state, reference, dogma.Record,
                        group!, category!, effect, status, reason, targets));
                EveOrdinaryEffectApplicationResult Reject(string code,
                    EveDeclarativeEffectError? declaration = null)
                {
                    var path = declaration?.Path
                        ?? $"{dogma.Record.Sources[0].File.Path}:{dogma.Record.Sources[0].Line}"
                            + $"/dogmaEffects/{effectOrdinal}";
                    return new(null, new(declaration is null ? EveOrdinaryEffectFailure.Capability
                        : EveOrdinaryEffectFailure.Declaration, code, path, ordinal, effectOrdinal, item,
                        state, reference, dogma.Record, group, category, effect, declaration),
                        instanceCoverage, coverage, bindings);
                }
                if (reference.EffectId == 132 && item.CategoryId == 16)
                {
                    Covered(EveOrdinaryEffectState.ExternalSkillState,
                        "Trained level is an explicit pilot input; training progression is outside this projection.");
                    continue;
                }
                if (EveOrdinaryDispatch.Marker(reference.EffectId))
                { Covered(EveOrdinaryEffectState.InstallationMarker); continue; }
                if (EveOrdinaryDispatch.UnreviewedSpecial(item, reference.EffectId))
                    return Reject("ORDINARY_SPECIAL_UNSUPPORTED");
                if (!EveOrdinarySignatures.Matches(item, effect))
                    return Reject("ORDINARY_SIGNATURE_UNSUPPORTED");
                var effectCategory = effect.CategoryId;
                if (effectCategory == 4 && !item.Online || effectCategory == 5 && !item.Overheated
                    || effectCategory is 1 or 2 && (!(state?.Active ?? false) || !reference.IsDefault))
                { Covered(EveOrdinaryEffectState.InactiveState); continue; }
                if (reference.EffectId is 9 or 34 or 101 && effectCategory is 1 or 2)
                {
                    Covered(EveOrdinaryEffectState.OutsideStaticProjection,
                        "Weapon activation lifecycle is not simulated by this query.");
                    continue;
                }
                if (effectCategory is not (0 or 1 or 2 or 4 or 5)) return Reject("EFFECT_CATEGORY");
                if (effect.Modifiers.Count == 0) return Reject("IMPERATIVE_EFFECT_ADAPTER_MISSING");
                var expanded = EveDeclarativeEffectExpansion.Compile(instances, data, item.Id, reference.EffectId);
                bindings.AddRange(expanded.SemanticBindings);
                if (expanded.Error is { } error) return Reject(error.Code, error);
                var expansion = expanded.Expansion!;
                selections.Add(new(item.Id, reference.EffectId, ordinal, effectOrdinal, expansion));
                Covered(expansion.Edges.Count == 0 ? EveOrdinaryEffectState.ResolvedNoTargets
                    : EveOrdinaryEffectState.AppliedStatic, targets: expansion.Edges.Count);
            }
        }
        var plan = new EveOrdinaryEffectApplicationPlan(instances, data, instanceCoverage, coverage,
            selections, bindings);
        return new(plan, null, instanceCoverage, coverage, bindings);
    }
}
