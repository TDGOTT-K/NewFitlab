using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public enum EveOrdinaryStateDiagnosticKind
{
    ActiveNotApplicable, ActiveUnresolved, OverheatNotApplicable, DataMissing,
}

public enum EveOrdinaryStateReason
{
    NoDeclaredActivationEffect, AmbiguousDefaultEffect, ActivationEffectWithoutUniqueDefault,
    UninterpretedEffectCategory, NoDeclaredOverloadEffect, MissingTypeDogma,
}

// Module and its source records are the original admitted objects, not reconstructed snapshots.
public sealed record EveOrdinaryStateDiagnostic(
    EveOrdinaryStateDiagnosticKind Kind, EveOrdinaryStateReason Reason, string Code, string Message,
    string InstanceId, string? Details, EveFitInstance Module, EveFitDeclaredState DeclaredState,
    int ModuleIndex, int InstanceIndex, EveStaticRecord? DogmaSource)
{
    public EveStaticRecord? TypeSource => Module.TypeSource;
}

public static class EveOrdinaryStateValidation
{
    public static IReadOnlyList<EveOrdinaryStateDiagnostic> Validate(EveFitInstancePlan instances)
    {
        var data = instances.Data;
        var dogma = data.TypeDogma.ToDictionary(d => d.Record.Id);
        var effects = data.Effects.ToDictionary(e => e.Record.Id);
        var states = instances.DeclaredStates.ToDictionary(s => s.InstanceId, StringComparer.Ordinal);
        var diagnostics = new List<EveOrdinaryStateDiagnostic>();
        var moduleIndex = -1;
        for (var index = 0; index < instances.Instances.Count; index++)
        {
            var module = instances.Instances[index];
            if (module.CategoryId != 7) continue;
            moduleIndex++;
            var state = states[module.Id];
            if (!state.Active && !module.Overheated) continue;
            // Instance admission permits absent typeDogma; requested-state discovery does not.
            if (!dogma.TryGetValue(module.TypeId, out var metadata))
            {
                Add(EveOrdinaryStateDiagnosticKind.DataMissing, EveOrdinaryStateReason.MissingTypeDogma,
                    "SDE_RECORD_MISSING", $"typeDogma:{module.TypeId}");
                continue;
            }
            var defaults = 0;
            EveTypeEffect? singleDefault = null;
            var activation = false;
            var overload = false;
            var unknownCategory = false;
            foreach (var reference in metadata.Effects)
            {
                var category = effects[reference.EffectId].CategoryId;
                if (reference.IsDefault) { defaults++; singleDefault = reference; }
                if (reference.EffectId != 16 && category is 1 or 2) activation = true;
                if (category == 5) overload = true;
                if (category is not (0 or 1 or 2 or 4 or 5)) unknownCategory = true;
            }
            if (state.Active)
            {
                EveOrdinaryStateReason? reason;
                if (activation && defaults > 1) reason = EveOrdinaryStateReason.AmbiguousDefaultEffect;
                else if (defaults == 1 && singleDefault!.EffectId != 16
                    && effects[singleDefault.EffectId].CategoryId is 1 or 2) reason = null;
                else if (activation && EveOrdinaryJumpPortal.Reviewed(data, module).HasValue) reason = null;
                else if (activation) reason = EveOrdinaryStateReason.ActivationEffectWithoutUniqueDefault;
                else if (unknownCategory) reason = EveOrdinaryStateReason.UninterpretedEffectCategory;
                else reason = EveOrdinaryStateReason.NoDeclaredActivationEffect;
                if (reason == EveOrdinaryStateReason.NoDeclaredActivationEffect)
                    Add(EveOrdinaryStateDiagnosticKind.ActiveNotApplicable, reason.Value,
                        "MODULE_ACTIVE_NOT_APPLICABLE",
                        "Requested Active on a module with no declared activation effect.");
                else if (reason.HasValue)
                    Add(EveOrdinaryStateDiagnosticKind.ActiveUnresolved, reason.Value,
                        "MODULE_ACTIVE_STATE_UNRESOLVED",
                        "Requested Active has ambiguous or unresolved activation metadata.");
            }
            if (module.Overheated && !overload)
                Add(EveOrdinaryStateDiagnosticKind.OverheatNotApplicable,
                    EveOrdinaryStateReason.NoDeclaredOverloadEffect, "MODULE_OVERHEAT_NOT_APPLICABLE",
                    "Requested Overheated on a module with no declared overload effect.");

            void Add(EveOrdinaryStateDiagnosticKind kind, EveOrdinaryStateReason reason, string code, string message)
                => diagnostics.Add(new(kind, reason, code, message, module.Id["module.".Length..], null,
                    module, state, moduleIndex, index, metadata?.Record));
        }
        return diagnostics.AsReadOnly();
    }
}
