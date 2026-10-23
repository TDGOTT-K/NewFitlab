using NEngine.Core;
using NEngine.Core.Dogma;

// Isolated #726 diagnostic only. Ask the unchanged evaluator for missing capacity traces;
// this does not bind them to a consumer, reconcile HP, or alter the reference world.
internal static class LowCapacityObservations
{
    internal static IReadOnlyDictionary<string, DogmaTrace> Read(WorldState world, ShipState ship)
    {
        if (world.Effects.Count != 0)
            throw new InvalidDataException("Capacity boundary audit requires no external effects.");
        var native = NativeMotionGraph.Query(world, ship, Array.Empty<EffectState>(),
            new Dictionary<string, RangedEffectApplication?>(), new[] { 265, 9 })!;
        return new Dictionary<string, DogmaTrace>
        {
            ["ship/265"] = native["ship/265"],
            ["ship/9"] = native["ship/9"],
        };
    }
}
