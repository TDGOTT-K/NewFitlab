using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Host.CombatReplay;

internal static class ScenarioSupplies
{
    internal static IReadOnlyDictionary<string, ScenarioSupply> Normalize(InitialShipState state, CompiledFit fit)
    {
        var supplies = new Dictionary<string, ScenarioSupply>(StringComparer.Ordinal);
        var values = fit.Evaluate().Items;
        foreach (var item in fit.Items)
        {
            if (item.Kind != ItemKind.Module || item.Other < 0) continue;
            var path = item.Path!;
            var charge = fit.Items[item.Other];
            double Attribute(FitItem source, int attr) => values[source.Path!].GetValueOrDefault(attr,
                fit.Data.TryGetTypeAttribute(fit.Data.Type(source.TypeId), attr, out var value)
                    ? value : fit.Data.Attribute(attr).DefaultValue);
            var capacity = MagazineCapacity.FromVolumes(Attribute(item, 38), Attribute(charge, 161));
            var supply = state.Supplies.GetValueOrDefault(path) ?? new(capacity, 0);
            if (supply.Loaded > capacity)
                throw new ScenarioFault("INVALID_INPUT", state.Id + "/supplies/" + path, "Capacity exceeded");
            supplies.Add(path, supply);
        }
        return supplies;
    }
}
