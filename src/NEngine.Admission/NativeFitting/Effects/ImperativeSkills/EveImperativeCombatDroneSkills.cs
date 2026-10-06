using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveImperativeCombatDroneSkills
{
    // Only this natural skill profile is qualified on the currently admitted empty-drone input.
    internal static bool Supports(EveFitInstance source, EveEffectMetadata effect)
        => source.CategoryId == 16 && source.TypeId == 24241 && effect.Record.Id == 1730;
}
