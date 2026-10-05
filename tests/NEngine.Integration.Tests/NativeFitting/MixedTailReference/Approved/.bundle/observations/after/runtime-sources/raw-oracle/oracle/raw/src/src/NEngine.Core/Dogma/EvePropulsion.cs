namespace NEngine.Core.Dogma;

/// <summary>Explicit adapters for SDE imperative propulsion effects 6730/6731.</summary>
public static class EvePropulsion
{
    public const string RuleVersion = "eve-static-propulsion-v1";
    public static DogmaFormula FactorFormula(string moduleId,string shipId) => Op("add", Constant(1), Op("divide",
        Op("multiply", Reference(moduleId,20), Reference(moduleId,567)),
        Op("multiply", Constant(100), Reference(shipId,4))));
    public static double SpeedMultiplier(double mass,double thrust,double speedBonusPercent)
        => DogmaFormulaMath.Evaluate(FactorFormula("module","ship"),(_,attribute)=>attribute switch{
            4=>mass,20=>speedBonusPercent,567=>thrust,_=>throw new EngineException("PROPULSION_FORMULA","Unknown formula input.")});
    public static IReadOnlyList<DogmaModifier> Compile(DogmaGraph graph, DogmaItem module, int effectId)
    {
        if (module.CategoryId != 7 || module.GroupId != 46 || effectId is not (6730 or 6731))
            throw new EngineException("EVE_PROPULSION_UNSUPPORTED", "Only conventional propulsion module effects are supported.");
        var ship = graph.Items.Single(i => i.Id == module.ShipId);
        Require(module, 20, 124, true); Require(module, 567, 125, true); Require(module, 796, 2, false);
        Require(ship, 4, 2, true); Require(ship, 37, 11, true);
        if (effectId == 6730) { Require(module, 554, 124, false); Require(ship, 552, 1, true); }
        var prefix = module.Id + "." + effectId;
        // This is a post-multiplication factor, with its own stacking family, not a flat velocity percent.
        var factor = FactorFormula(module.Id,ship.Id);
        var modifiers = new List<DogmaModifier> {
            new(prefix + ".mass", module.Id, 796, ship.Id, 4, 2, false, effectId),
            new(prefix + ".velocity", module.Id, 20, ship.Id, 37, 4, true, effectId, "post_multiply", factor)
        };
        if (effectId == 6730) modifiers.Add(new(prefix + ".signature", module.Id, 554, ship.Id, 552, 6, true, effectId));
        return modifiers;

        void Require(DogmaItem item, int attribute, int unit, bool positive)
        {
            if (!graph.Definitions.TryGetValue(attribute, out var definition) || definition.UnitId != unit
                || !item.Attributes.TryGetValue(attribute, out var value) || !double.IsFinite(value.Value)
                || (positive ? value.Value <= 0 : value.Value < 0))
                throw new EngineException("EVE_PROPULSION_ATTRIBUTE", $"Explicit valid {item.Id}/{attribute} with unit {unit} is required.");
        }
    }
    private static DogmaFormula Constant(double value) => new() { Operation = "constant", Constant = value };
    private static DogmaFormula Reference(string item, int attribute) => new() { Operation = "reference", ItemId = item, AttributeId = attribute, RequirePositive = true };
    private static DogmaFormula Op(string operation, DogmaFormula left, DogmaFormula right) => new() { Operation = operation, Arguments = [left, right] };
}
