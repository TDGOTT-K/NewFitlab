using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveImperativeMissileSpecializations
{
    // Called only in the ordinary dispatch's post-state-gate empty-declaration branch.
    internal static bool Supports(EveFitInstance source, EveEffectMetadata effect)
        => source.CategoryId == 16
            && source.TypeId is 20209 or 20210 or 20211 or 20212 or 20213 or 25718
            && effect.Record.Id == 1851 && effect.CategoryId == 0 && effect.Name == "selfRof";

    internal static List<EveDeclarativeEdge> Edges(EveFitInstancePlan plan, EveFitInstance source,
        EveEffectMetadata effect)
        => plan.Instances.Where(target => target.CategoryId == 7
                && EveDeclarativeSelector.OwnerRequiresSkill(target, source.OwnerId, source.TypeId))
            .OrderBy(target => target.Id, StringComparer.Ordinal)
            .Select(target => new EveDeclarativeEdge($"{source.Id}.{effect.Record.Id}.{target.Id}",
                source.Id, 293, target.Id, 51, 6, false, effect.Record.Id, "default")).ToList();
}
