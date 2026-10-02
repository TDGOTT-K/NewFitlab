using System.Text.Json;
using NEngine.Core;
using NEngine.Core.Dogma;

namespace NEngine.Integration.Tests.Boundary;

internal static class WarpFixtureInput
{
    public static void Create(string root)
    {
        var graph = new DogmaGraph();
        var shipItem = new DogmaItem { Id = "ship", OwnerId = "owner", ShipId = "ship" };
        foreach (var pair in new[] { (4, 100_000_000.0), (70, 1.0), (37, 100.0), (552, 100.0), (76, 100_000.0),
            (2116, 1.0), (2045, 1.0), (104, 0.0), (153, 0.000001), (600, 3.0), (1281, 1.0), (1538, 0.0),
            (854, 0.0), (1985, 0.0), (2112, 0.0), (2113, 0.0), (6186, 1.0), (2189, 1.0) })
        {
            graph.Definitions.Add(pair.Item1, pair.Item1 switch
            {
                104 => new(pair.Item1, "warpScrambleStatus", null, 0, true),
                4 => new(pair.Item1, "fixture-4", 2, 0, true),
                153 => new(pair.Item1, "warpCapacitorNeed", null, 0, true),
                37 => new(pair.Item1, "fixture-37", 11, 0, true),
                600 => new(pair.Item1, "fixture-600", 104, 0, true),
                1281 => new(pair.Item1, "fixture-1281", 144, 0, true),
                1538 => new(pair.Item1, "warpBubbleImmune", null, 0, true),
                6186 => new(pair.Item1, "chainLightningDamageResistance", 108, 0, true),
                2189 => new(pair.Item1, "fighterAbilityAntiFighterMissileResistance", 108, 0, true),
                _ => new(pair.Item1, "fixture-" + pair.Item1, null, 0, true)
            });
            shipItem.Attributes.Add(pair.Item1, new(pair.Item2, "controlled-fixture"));
        }
        graph.Items.Add(shipItem);
        var hash = Wire.Hash(graph);
        var binding = new NativeMotionBinding(new EveFittingGraphSnapshot
        {
            // This is a controlled constant graph, not a claim that an SDE fitting was compiled.
            Source = new(0, hash, hash, "controlled-fixture-no-SDE"),
            FitHash = hash, GraphHash = hash, BaseTracesHash = Wire.Hash(Array.Empty<DogmaTrace>()),
            EvaluationKeys = [], Graph = graph
        }, []);
        var world = new WorldState
        {
            Seed = 102,
            WarpEntry = new(0.75, 5, [new("away", new(1, 0, 0), 200_000, new(200_000, 0, 0))]),
            FittingGraphs = new() { ["warper"] = binding },
            Ships = [new()
            {
                Id = "warper", Team = "red", Position = Vec3.Zero, Velocity = new(80, 0, 0),
                Hitpoints = 1000, Capacitor = 15, MaxSpeed = 100, InertiaSeconds = 100,
                PhysicalMotion = new(100_000_000, 1),
                Abilities = [new()
                {
                    Id = "speed", Mechanism = "selfEffect", CycleUs = 1_000_000, CapacitorCost = 10,
                    Ammo = 2, Active = true,
                    Effects = [new("speed", EffectChannel.MaxSpeed, 1_000_000, 1, 100, null, false, "paid_cycle")]
                }]
            }]
        };
        var schedule = JsonSerializer.SerializeToElement(new
        {
            timeUs = 0,
            intents = new[] { new Intent
            {
                Kind = "RequestWarp", EntityId = "warper", CommandId = "warp", DestinationId = "away"
            } }
        }, BoundaryFiles.Json);
        var input = new BoundaryInput("renewal-warp-entry", [0, 1_000_000],
            JsonSerializer.SerializeToElement(world, BoundaryFiles.Json), new() { ["red"] = [schedule] });
        var path = Path.Combine(root, "tests", "fixtures", "boundary", input.Id + ".input.json");
        File.WriteAllText(path, JsonSerializer.Serialize(input, BoundaryFiles.Json) + "\n");
    }
}
