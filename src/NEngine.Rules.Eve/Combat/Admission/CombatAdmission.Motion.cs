using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static CombatAdmissionError Motion(CombatMotionInput? input,
        IReadOnlyDictionary<CompiledFit, FitResult> results, out MotionDefinition? motion)
    {
        motion = null;
        if (input is null) return CombatAdmissionError.None;
        var fit = input.Fit;
        if (fit.Program is null) return CombatAdmissionError.UnsupportedMotion;
        var hull = -1;
        for (var i = 0; i < fit.Items.Count; i++)
            if (fit.Items[i].Kind == ItemKind.Hull) hull = i;
        if (!fit.Slots.TryGetValue(new(hull, 37), out var speed)
            || !fit.Slots.TryGetValue(new(hull, 70), out var inertia)
            || !fit.Slots.TryGetValue(new(hull, 4), out var mass))
            return CombatAdmissionError.UnsupportedMotion;
        var result = results[fit];
        for (var i = 0; i < result.Issues.Count; i++)
            if (result.Issues[i].Severity == IssueSeverity.Error) return CombatAdmissionError.UnsupportedMotion;
        var state = new AttributeState(fit.Program);
        if (state.FaultOf(speed) != AttributeFault.None || state.FaultOf(inertia) != AttributeFault.None
            || state.FaultOf(mass) != AttributeFault.None) return CombatAdmissionError.Value;
        if (!NonNegative(state.Get(speed)) || !Positive(state.Get(inertia)) || !Positive(state.Get(mass))
            || !Positive(state.Get(inertia) * state.Get(mass) / 1_000_000)
            || !Finite(input.Thrust) || input.Thrust.Length() > 1)
            return CombatAdmissionError.Value;
        motion = new(input.Thrust);
        return CombatAdmissionError.None;
    }
}
