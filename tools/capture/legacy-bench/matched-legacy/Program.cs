using System.Diagnostics;
using System.Text.Json;
using NEngine.Core;

// External adapter links the unmodified frozen assembly. Only admitted initial world state is seeded.
var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
var load = Stopwatch.StartNew();
var scenario = Wire.Read<Scenario>(args.Single());
load.Stop();
Run(scenario); // Discard identical session to warm engine and observation JIT, not its state.
Console.WriteLine(JsonSerializer.Serialize(new { result = Run(scenario),
    scenarioLoadMs = load.Elapsed.TotalMilliseconds,
    runtime = Environment.Version.ToString() }, options));

static MatchedResult Run(Scenario scenario)
{
    var setup = Stopwatch.StartNew();
    var world = WorldFactory.Create(scenario);
    var ships = world.Ships.OrderBy(s => int.Parse(s.Id.AsSpan(4), System.Globalization.CultureInfo.InvariantCulture))
        .ToArray();
    var targets = new string[ships.Length];
    for (var i = 0; i < ships.Length; i++)
    {
        var ship = ships[i];
        var target = ships[i ^ 1].Id;
        targets[i] = target;
        ship.Locks[target] = 0;
        ship.LockProgress[target] = 1;
        ship.CompletedLocks.Add(target);
        ResourceSystem.SetCapacitor(ship, ship.CapacitorRecharge!.Capacity / 2, 0);
        foreach (var a in ship.Abilities)
        {
            a.Active = true;
            a.TargetId = target;
            a.ReadyAtUs = 1_000_000;
        }
    }
    var simulation = new Simulation(world, new Dictionary<string, IController>());
    var metrics = new MatchedMetrics(ships.Length);
    setup.Stop();
    metrics.Measure(simulation.RunUntil, (time, offset) =>
    {
        for (var i = 0; i < ships.Length; i++)
        {
            var ship = ships[i];
            long activations = 0;
            var ammo = 0;
            foreach (var a in ship.Abilities) { activations += a.Activations; ammo += a.Ammo; }
            metrics.Observations[offset + i] = new(time, ship.Id, ship.ShieldRecharge!.At(time),
                ship.Defense!.Layers[1].Hitpoints, ship.Defense.Layers[2].Hitpoints,
                ship.CapacitorRecharge!.At(time), ship.CompletedLocks.Contains(targets[i]), activations, ammo);
        }
    });
    var shots = simulation.Events.Where(e => e.Kind == "TurretResolved")
        .Select(e => new BenchShot(e.TimeUs, e.SourceId!, e.EntityId!, e.Amount ?? 0)).ToArray();
    var batches = simulation.Events.Where(e => e.Kind == "LayeredDamageResolved").ToArray();
    return metrics.Finish(setup.Elapsed.TotalMilliseconds, shots, batches.Length, batches.Sum(e => e.Amount ?? 0),
        simulation.Events.Count(e => e.Kind == "LockCompleted"));
}
