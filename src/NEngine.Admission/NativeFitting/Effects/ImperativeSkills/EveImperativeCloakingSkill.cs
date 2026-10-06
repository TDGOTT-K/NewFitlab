using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveImperativeCloakingSkill
{
    // Recognition is separate from metadata so a known branch cannot fall through as an unknown adapter.
    internal static bool Recognizes(EveFitInstance source, EveEffectMetadata effect)
        => source.CategoryId == 16 && source.TypeId == 11579 && effect.Record.Id == 848;

    internal static bool ValidMetadata(EveEffectMetadata effect)
        => effect.CategoryId == 0 && effect.Name ==
            "cloakingTargetingDelayBonusPostPercentCloakingTargetingDelayBonusForShipModulesRequiringCloaking";

    internal static List<EveDeclarativeEdge> Edges(EveFitInstancePlan plan, EveFitInstance source,
        EveEffectMetadata effect)
        => plan.Instances.Where(target => target.LocationId == source.ShipId
                && target.RequiredSkills.ContainsKey(11579))
            .OrderBy(target => target.Id, StringComparer.Ordinal)
            .Select(target => new EveDeclarativeEdge($"{source.Id}.{effect.Record.Id}.{target.Id}",
                source.Id, 619, target.Id, 560, 6, false, effect.Record.Id, "default")).ToList();
}
