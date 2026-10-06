using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryPropulsion
{
    // Ordinary dispatch invokes this once, only after its state/category and empty-declaration gates.
    internal static EveDeclarativeEffectResult Bind(EveFitInstancePlan plan, AdmittedEveStaticData data,
        EveFitInstance module, EveEffectMetadata effect)
    {
        if (module.CategoryId != 7 || module.GroupId != 46 || effect.Record.Id is not (6730 or 6731))
            return new(null, new(EveDeclarativeFailure.Source, "EVE_PROPULSION_UNSUPPORTED", module.Id,
                null, "Only conventional propulsion module effects are supported.", module.TypeSource), []);

        var ship = plan.Instances.Single(item => item.Id == module.ShipId);
        var error = Require(plan, module, 20, 124, true)
            ?? Require(plan, module, 567, 125, true)
            ?? Require(plan, module, 796, 2, false)
            ?? Require(plan, ship, 4, 2, true)
            ?? Require(plan, ship, 37, 11, true);
        if (error is null && effect.Record.Id == 6730)
            error = Require(plan, module, 554, 124, false) ?? Require(plan, ship, 552, 1, true);
        return error is not null ? new(null, error, [])
            : new(EveDeclarativeEffectPlan.Propulsion(plan, data, module, ship, effect), null, []);
    }

    private static EveDeclarativeEffectError? Require(EveFitInstancePlan plan, EveFitInstance item,
        int attribute, int unit, bool positive)
    {
        var definition = plan.Definitions.FirstOrDefault(d => d.Record.Id == attribute);
        item.Attributes.TryGetValue(attribute, out var value);
        if (definition?.UnitId == unit && value is not null && double.IsFinite(value.Value)
            && (positive ? value.Value > 0 : value.Value >= 0)) return null;
        var source = definition?.UnitId != unit ? definition?.Record ?? item.TypeSource
            : value?.Source ?? item.TypeSource;
        return new(EveDeclarativeFailure.Source, "EVE_PROPULSION_ATTRIBUTE", $"{item.Id}/{attribute}", null,
            $"Explicit valid {item.Id}/{attribute} with unit {unit} is required.", source);
    }
}
