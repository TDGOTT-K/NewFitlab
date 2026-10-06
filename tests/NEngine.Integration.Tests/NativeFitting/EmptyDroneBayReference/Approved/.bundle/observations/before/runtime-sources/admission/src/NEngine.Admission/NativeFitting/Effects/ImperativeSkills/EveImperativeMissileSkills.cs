namespace NEngine.Admission.NativeFitting;

internal static class EveImperativeMissileSkills
{
    // Frozen EveFitting dispatch: these type conditions are part of the rule, not sample eligibility.
    internal static int? DamageAttribute(EveFitInstance source, int effect)
        => source.CategoryId == 16 && source.TypeId is 3320 or 3321 or 3322 or 3324 or 3325 or 3326 or 25719
            ? effect switch { 660 => 114, 661 => 116, 662 => 118, 668 => 117, _ => (int?)null }
            : null;

    internal static List<EveDeclarativeEdge> Edges(EveFitInstancePlan plan, EveFitInstance source,
        int effect, int targetAttribute)
        => plan.Instances.Where(target => EveDeclarativeSelector.OwnerRequiresSkill(target,
                source.OwnerId, source.TypeId)).OrderBy(target => target.Id, StringComparer.Ordinal)
            .Select(target => new EveDeclarativeEdge($"{source.Id}.{effect}.{target.Id}", source.Id, 292,
                target.Id, targetAttribute, 6, false, effect, "default")).ToList();
}
