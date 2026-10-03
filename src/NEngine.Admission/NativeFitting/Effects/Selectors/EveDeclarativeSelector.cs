using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveDeclarativeSelector
{
    private const string RuleVersion = "semantic-mounted-missile-targets-v1";

    internal static IReadOnlyList<EveFitInstance> Resolve(EveFitInstancePlan plan, AdmittedEveStaticData data,
        EveFitInstance source, int effect, int ordinal, EveModifierMetadata m, int from, int target, int operation,
        EveDeclarativeDeclaration declaration, List<EveDeclarativeSemanticBinding> bindings)
    {
        var direct = Direct(plan.Instances, source, m, declaration);
        var signature = (effect, from, target, m.SkillTypeId ?? -1, operation);
        var location = m.Domain == "shipID" && m.Function == "LocationRequiredSkillModifier"
            && EveMissileSignatures.Location(signature);
        var owner = m.Domain == "charID" && m.Function == "OwnerRequiredSkillModifier" && m.GroupId is null
            && EveMissileSignatures.Owner(signature);
        if (!location && !owner)
        {
            if (m.Domain == "shipID" && m.Function == "LocationRequiredSkillModifier"
                && m.SkillTypeId is 3319 or 3320 or 3321 or 3324 or 3325 or 3326 or 25719 or 21668 or 32435
                && target is 37 or 281 or 653 or 654 or 114 or 116 or 117 or 118)
            {
                bindings.Add(Binding(source, effect, ordinal, target, EveSemanticBindingState.UnverifiedSignature,
                    [], EveSemanticConsumerState.Unknown, EveSemanticExecutionState.NotEvaluated));
                declaration.Fail(EveDeclarativeFailure.Payload, "DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED", "selector",
                    "Missile payload selector requires reviewed effect signature: " + effect);
            }
            return direct;
        }
        var payloads = MountedMissiles(plan.Instances, source.ShipId, m.SkillTypeId!.Value);
        if (owner) payloads = payloads.Where(p => direct.Any(d => d.Id == p.Id)).ToList();
        var ids = payloads.Select(p => p.Id).ToList().AsReadOnly();
        foreach (var payload in payloads)
        {
            var launcher = plan.Instances.Single(i => i.Id == payload.LocationId);
            var defaults = data.TypeDogma.FirstOrDefault(d => d.Record.Id == launcher.TypeId)?.Effects
                .Where(e => e.IsDefault).ToList() ?? [];
            if (defaults.Count != 1 || defaults[0].EffectId != 101)
            {
                bindings.Add(Binding(source, effect, ordinal, target, EveSemanticBindingState.BoundPayload, ids,
                    EveSemanticConsumerState.UnsupportedLauncherConsumer, EveSemanticExecutionState.NotEvaluated));
                declaration.Fail(EveDeclarativeFailure.Payload, "DOGMA_PAYLOAD_CONSUMER_UNSUPPORTED", "selector",
                    "Matched payload is not an admitted conventional missile launcher: " + launcher.Id);
            }
        }
        bindings.Add(Binding(source, effect, ordinal, target, payloads.Count == 0
                ? EveSemanticBindingState.ResolvedNoMountedPayload : EveSemanticBindingState.BoundPayload, ids,
            EveSemanticConsumerState.ConventionalMissileAttributeConsumer,
            EveSemanticExecutionState.RequiresRuntimeAdmissionAndActionValidation));
        return payloads;
    }

    private static EveDeclarativeSemanticBinding Binding(EveFitInstance source, int effect, int ordinal,
        int target, EveSemanticBindingState state, IReadOnlyList<string> ids,
        EveSemanticConsumerState consumer, EveSemanticExecutionState execution)
        => new(source.Id, effect, ordinal, target, state, ids, consumer, execution, RuleVersion);

    private static List<EveFitInstance> MountedMissiles(IReadOnlyList<EveFitInstance> items, string ship, int skill)
        => items.Where(c => c.CategoryId == 8 && c.ShipId == ship
            && items.Any(h => h.Id == ship && h.OwnerId == c.OwnerId)
            && c.RequiredSkills.ContainsKey(3319) && c.RequiredSkills.ContainsKey(skill)
            && c.Attributes.ContainsKey(281) && c.Attributes.ContainsKey(37)
            && items.Any(m => m.CategoryId == 7 && m.ShipId == ship && m.OwnerId == c.OwnerId
                && m.LocationId == ship && m.Id == c.LocationId && m.OtherId == c.Id && c.OtherId == m.Id))
            .OrderBy(c => c.Id, StringComparer.Ordinal).ToList();

    private static IReadOnlyList<EveFitInstance> Direct(IReadOnlyList<EveFitInstance> items, EveFitInstance source,
        EveModifierMetadata m, EveDeclarativeDeclaration declaration)
    {
        string? context;
        switch (m.Domain)
        {
            case "itemID": context = source.Id; break;
            case "shipID": context = source.ShipId; break;
            case "charID": context = source.OwnerId; break;
            case "otherID": context = source.OtherId; break;
            case "structureID":
                if (items.SingleOrDefault(i => i.Id == source.ShipId)?.CategoryId != 6)
                    declaration.Fail(EveDeclarativeFailure.Selector, "DOGMA_STRUCTURE_CONTEXT", "domain",
                        "Structure scope is not bound to an admitted ship-only context.");
                context = null; break;
            default:
                declaration.Fail(EveDeclarativeFailure.Selector, "DOGMA_DOMAIN", "domain", m.Domain);
                context = null; break;
        }
        if (m.Function is not ("ItemModifier" or "LocationModifier" or "LocationGroupModifier"
            or "LocationRequiredSkillModifier" or "OwnerRequiredSkillModifier"))
            declaration.Fail(EveDeclarativeFailure.Selector, "DOGMA_FUNCTION", "func", m.Function);
        if (m.Function == "LocationGroupModifier" && m.GroupId is null
            || m.Function is "LocationRequiredSkillModifier" or "OwnerRequiredSkillModifier" && m.SkillTypeId is null)
            declaration.Fail(EveDeclarativeFailure.Selector, "DOGMA_SELECTOR", "selector",
                "Missing group or skill filter.");
        if (context is null) return Array.Empty<EveFitInstance>();
        if (!items.Any(i => i.Id == context))
            declaration.Fail(EveDeclarativeFailure.Selector, "DOGMA_CONTEXT", "domain", context);
        return items.Where(i => m.Function switch
        {
            "ItemModifier" => i.Id == context,
            "LocationModifier" => i.LocationId == context,
            "LocationGroupModifier" => i.LocationId == context && i.GroupId == m.GroupId,
            "LocationRequiredSkillModifier" => i.LocationId == context
                && i.RequiredSkills.ContainsKey(m.SkillTypeId!.Value),
            "OwnerRequiredSkillModifier" => OwnerRequiresSkill(i, context, m.SkillTypeId!.Value),
            _ => false,
        }).OrderBy(i => i.Id, StringComparer.Ordinal).ToList();
    }

    internal static bool OwnerRequiresSkill(EveFitInstance target, string owner, int skill)
        => target.OwnerId == owner && target.RequiredSkills.ContainsKey(skill);
}
