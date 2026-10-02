using System.Text.Json;
using NEngine.Core;
using NEngine.Testing;

namespace NEngine.Integration.Tests.Boundary;

internal sealed class OracleBoundaryAdapter : IBoundaryAdapter
{
    private readonly Simulation simulation;
    private readonly List<SnapshotRow> observations = [];
    private readonly List<SnapshotRow> decisions = [];

    internal OracleBoundaryAdapter(BoundaryInput input)
    {
        var world = input.World.Deserialize<WorldState>(BoundaryFiles.Json)!;
        var controllers = new Dictionary<string, IController>(StringComparer.Ordinal);
        foreach (var pair in input.Controllers)
        {
            world.Memory.TryAdd(pair.Key, "{}");
            controllers.Add(pair.Key, new FixtureController(pair.Key, pair.Value, observations, decisions));
        }
        simulation = new(world, controllers);
    }

    internal Simulation Simulation => simulation;
    public BoundaryProjection AdvanceAndProject(long timeUs) => Advance(timeUs).Project();

    internal BoundarySnapshot Advance(long timeUs)
    {
        simulation.RunUntil(timeUs);
        var world = simulation.World;
        var collections = new Dictionary<string, List<SnapshotRow>>(StringComparer.Ordinal);
        foreach (var name in new[] { "ships", "abilities", "effects", "missiles", "bombs", "locks", "commands",
            "warpRequests", "spatialTrips", "repairs", "observations", "decisions", "events" })
            collections.Add(name, []);
        foreach (var ship in world.Ships)
        {
            var command = ship.CommandedVelocity ?? Vec3.Zero;
            collections["ships"].Add(Row(ship.Id, ("team", S(ship.Team)), ("hitpoints", N(ship.Hitpoints)),
                ("capacitor", N(ship.Capacitor)), ("maxSpeed", N(ship.Capabilities!.MaxSpeed)),
                ("destroyed", B(ship.Destroyed)), ("presence", S(ship.SpatialPresence)),
                ("positionX", N(ship.Position.X)), ("positionY", N(ship.Position.Y)), ("positionZ", N(ship.Position.Z)),
                ("velocityX", N(ship.Velocity.X)), ("velocityY", N(ship.Velocity.Y)), ("velocityZ", N(ship.Velocity.Z)),
                ("commandX", N(command.X)), ("commandY", N(command.Y)), ("commandZ", N(command.Z))));
            foreach (var ability in ship.Abilities)
            {
                var stats = ship.Capabilities.Abilities[ability.Id];
                collections["abilities"].Add(Row(ship.Id + "/" + ability.Id, ("ship", S(ship.Id)),
                    ("mechanism", S(ability.Mechanism)), ("target", S(ability.TargetId)), ("active", B(ability.Active)),
                    ("readyAtUs", I(ability.ReadyAtUs)), ("activations", I(ability.Activations)),
                    ("ammo", I(ability.Ammo)), ("cost", N(stats.CapacitorCost)), ("damage", N(stats.Damage)),
                    ("cycleUs", I(stats.CycleUs)), ("retryJson", S(BoundaryExactJson.Serialize(ability.Retry))),
                    ("retryPresent", B(ability.Retry is not null)),
                    ("reloadDueUs", I(ability.Reload.DueAtUs ?? 0)),
                    ("reloadPresent", B(ability.Reload.DueAtUs is not null)),
                    ("reloadReserved", I(ability.Reload.Reserved))));
            }
            foreach (var locked in ship.Locks)
                collections["locks"].Add(Row(ship.Id + "/" + locked.Key, ("ship", S(ship.Id)),
                    ("target", S(locked.Key)), ("readyAtUs", I(locked.Value)),
                    ("progress", N(ship.LockProgress.GetValueOrDefault(locked.Key))),
                    ("completed", B(ship.CompletedLocks.Contains(locked.Key)))));
        }
        foreach (var effect in world.Effects)
            collections["effects"].Add(Row(effect.Id, ("source", S(effect.SourceId)), ("ability", S(effect.AbilityId)),
                ("target", S(effect.TargetId)), ("rule", S(effect.RuleId)), ("channel", S(effect.Channel.ToString())),
                ("status", S(effect.Status)), ("percent", N(effect.Percent)), ("startedAtUs", I(effect.StartedAtUs)),
                ("expiresAtUs", I(effect.ExpiresAtUs)), ("ordinal", I(effect.ActivationOrdinal)),
                ("endReason", S(effect.EndReason)), ("endedAtUs", I(effect.EndedAtUs ?? 0)),
                ("endedPresent", B(effect.EndedAtUs is not null)),
                ("startSequence", I(effect.StartEventSequence ?? 0)),
                ("endSequence", I(effect.EndEventSequence ?? 0)), ("cause", S(effect.CauseId))));
        foreach (var missile in world.Missiles)
            collections["missiles"].Add(Row(missile.Id, ("source", S(missile.SourceId)),
                ("target", S(missile.TargetId)),
                ("status", S(missile.Status)), ("hitpoints", N(missile.Hitpoints)),
                ("readyToImpact", B(missile.ReadyToImpact)), ("expiresAtUs", I(missile.ExpiresAtUs)),
                ("damage", N(missile.Damage)), ("positionX", N(missile.Position.X)),
                ("positionY", N(missile.Position.Y)), ("positionZ", N(missile.Position.Z))));
        foreach (var bomb in world.Bombs)
            collections["bombs"].Add(Row(bomb.Id, ("source", S(bomb.SourceId)), ("status", S(bomb.Status)),
                ("hitpoints", N(bomb.Hitpoints)), ("detonateAtUs", I(bomb.DetonateAtUs)),
                ("endedAtUs", I(bomb.EndedAtUs ?? 0)), ("endedPresent", B(bomb.EndedAtUs is not null)),
                ("damage", N(bomb.Damage)), ("radius", N(bomb.Radius)), ("positionX", N(bomb.Position.X)),
                ("positionY", N(bomb.Position.Y)), ("positionZ", N(bomb.Position.Z))));
        foreach (var command in world.Commands)
            collections["commands"].Add(Row(command.Key, ("hash", S(command.Value))));
        foreach (var request in world.WarpRequests)
            collections["warpRequests"].Add(Row(request.Id, ("ship", S(request.ShipId)),
                ("status", S(request.Status)), ("reason", S(request.Reason)),
                ("endSequence", I(request.EndSequence ?? 0)),
                ("entryJson", S(BoundaryExactJson.Serialize(request.Entry))),
                ("paymentJson", S(BoundaryExactJson.Serialize(request.EntryPayment)))));
        foreach (var trip in world.SpatialTrips)
            collections["spatialTrips"].Add(Row(trip.Plan.Id, ("ship", S(trip.Plan.ShipId)),
                ("status", S(trip.Status)), ("json", S(BoundaryExactJson.Serialize(trip)))));
        foreach (var repair in world.Repairs)
            collections["repairs"].Add(Row(repair.Id, ("source", S(repair.SourceId)), ("target", S(repair.TargetId)),
                ("status", S(repair.Status)), ("dueAtUs", I(repair.DueAtUs))));
        collections["observations"].AddRange(observations);
        collections["decisions"].AddRange(decisions);
        foreach (var item in simulation.Events)
            collections["events"].Add(Row(item.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ("sequence", I(item.Sequence)), ("timeUs", I(item.TimeUs)), ("kind", S(item.Kind)),
                ("source", S(item.SourceId)), ("target", S(item.TargetId)), ("entity", S(item.EntityId)),
                ("amount", N(item.Amount ?? 0)), ("amountPresent", B(item.Amount is not null)),
                ("reason", S(item.Reason)), ("cause", S(item.CauseId)),
                ("payloadJson", S(BoundaryExactJson.Serialize(item)))));
        return new(world.TimeUs, Fields(("revision", I(world.Revision)), ("nextDecisionUs", I(world.NextDecisionUs)),
            ("eventSequence", I(world.EventSequence)), ("processedBoundaries", I(simulation.ProcessedBoundaries)),
            ("budgetExhausted", B(simulation.BudgetExhausted))), collections);
    }

    private static SnapshotCell S(string? value) => SnapshotCell.String(value);
    private static SnapshotCell I(long value) => SnapshotCell.Integer(value);
    private static SnapshotCell N(double value) => SnapshotCell.Number(value);
    private static SnapshotCell B(bool value) => SnapshotCell.Boolean(value);
    private static Dictionary<string, SnapshotCell> Fields(params (string Name, SnapshotCell Value)[] fields) =>
        fields.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
    private static SnapshotRow Row(string id, params (string Name, SnapshotCell Value)[] fields) =>
        new(id, Fields(fields));

    private sealed class FixtureController(string team, JsonElement[] schedule, List<SnapshotRow> observations,
        List<SnapshotRow> decisions) : IController
    {
        public Decision Decide(Observation observation, string memory)
        {
            observations.Add(Row(team + "/" + observation.TimeUs, ("team", S(team)),
                ("timeUs", I(observation.TimeUs)), ("revision", I(observation.Revision)),
                ("json", S(BoundaryExactJson.Serialize(observation)))));
            var intents = schedule.Where(b => b.GetProperty("timeUs").GetInt64() == observation.TimeUs)
                .SelectMany(b => b.GetProperty("intents").EnumerateArray())
                .Select(i => i.Deserialize<Intent>(BoundaryFiles.Json)! with
                    { ObservedRevision = observation.Revision })
                .ToArray();
            var decision = new Decision(memory, intents);
            decisions.Add(Row(team + "/" + observation.TimeUs, ("team", S(team)),
                ("timeUs", I(observation.TimeUs)), ("json", S(BoundaryExactJson.Serialize(decision)))));
            return decision;
        }
    }
}
