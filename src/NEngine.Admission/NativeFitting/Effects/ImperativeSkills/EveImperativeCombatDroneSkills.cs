using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveImperativeCombatDroneSkills
{
    // The frozen combat-drone skill family shares one rule on currently admitted empty-drone input.
    internal static bool Supports(EveFitInstance source, EveEffectMetadata effect)
        => source.CategoryId == 16 && effect.Record.Id == 1730
            && source.TypeId is 24241 or 33699 or 3441 or 23594 or 12484 or 12485 or 12486 or 12487 or 60515;
}
