using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Check;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Space;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class RuntimeDroneTests
{
    private static string Root => ScenarioStdioClient.Root;
    private static CombatCase Case(string suffix) => CombatCase.Read(Path.Combine(Root,
<<<<<<< HEAD
        "cases/combat/combat-drone-" + (suffix.StartsWith("orbit-", StringComparison.Ordinal)
=======
        "cases/combat/combat-drone-" + (suffix.StartsWith("carrier-", StringComparison.Ordinal)
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
            ? suffix : "runtime-" + suffix) + ".json"));

    [Theory]
    [InlineData("orders", 1209), InlineData("rejections", 980), InlineData("count", 1578)]
    [InlineData("bandwidth", 1200), InlineData("target-loss", 636)]
<<<<<<< HEAD
    [InlineData("orbit-journey", 1074), InlineData("orbit-bay", 788)]
    [InlineData("orbit-replacement", 828), InlineData("orbit-owner-loss", 509)]
=======
    [InlineData("carrier-deployed", 796), InlineData("carrier-returning", 799), InlineData("carrier-acquiring", 559)]
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
    public void All_captured_observations_match_and_changed_orders_cannot_pass(string suffix, int count)
    {
        var c = Case(suffix);
        using var referenceJson = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,
            "cases/ref/legacy/" + c.Id + ".json")));
        CombatProvenance.Validate(Path.Combine(Root, "cases/combat/" + c.Id + ".json"), Root, c.Id,
            referenceJson.RootElement);
        var judge = new Comparer(Shared.Data, CaseFiles.ReadTolerance(Root), []);
        var reference = CaseFiles.ReadReference(Root, "legacy", c.Id)!;
        var actual = CombatCaseRunner.Run(c, Shared.Data);
        Assert.Equal(count, actual.Count);
        var mismatches = judge.JudgeStats(actual, [reference]).Mismatches;
        Assert.True(mismatches.Count == 0, string.Join(Environment.NewLine, mismatches.Select(m => m.Detail)));
        var orbit = c.Input.DroneCommands!.Any(command => command.Kind == "returnAndOrbit");
        var changed = c.Input.DroneCommands!.Select(command => command.Kind == "returnAndOrbit"
            ? command with { Kind = "returnToBay" } : !orbit && command.Kind == "launch"
                ? command with { Kind = "engage", Target = "zeta" } : command).ToArray();
        var output = CombatCaseRunner.Run(c with { Input = c.Input with { DroneCommands = changed } }, Shared.Data);
        Assert.NotEmpty(judge.JudgeStats(output, [reference]).Mismatches);
    }

    [Theory]
    [InlineData("orders", 0), InlineData("orders", 1000000), InlineData("orders", 12000000)]
    [InlineData("orders", 20000000), InlineData("orders", 30000000), InlineData("orders", 40000000)]
    [InlineData("orders", 42000000), InlineData("orders", 42500000)]
    [InlineData("orbit-journey", 13050000), InlineData("orbit-journey", 60000000)]
    [InlineData("orbit-journey", 100000000), InlineData("orbit-owner-loss", 23600000)]
    [InlineData("orbit-owner-loss", 23625000), InlineData("orbit-replacement", 8000000)]
    public void Runtime_identity_task_capacity_and_timers_restore_bitwise(string suffix, long checkpoint)
    {
        var c = Case(suffix);
        var end = Math.Max(60000000, c.ObserveAtUs[^1]);
        var session = CombatAdmission.Compile(c.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(checkpoint);
        var snapshot = sim.Capture();
        sim.AdvanceTo(end);
        var hash = sim.StateHash(); var events = sim.DrainEvents();
        sim.Restore(snapshot); sim.AdvanceTo(end);
        Assert.Equal(hash, sim.StateHash()); Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(session.Simulation);
        fork.Restore(snapshot); fork.AdvanceTo(end);
        Assert.Equal(hash, fork.StateHash());
    }

    [Fact]
    public void Unchanged_guidance_retains_the_captured_integration_anchor_between_samples()
    {
        var admitted = CombatAdmission.Compile(Case("orders").Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(admitted.Simulation);
        var api = sim.Api<DroneApi>(EveModules.Id(EveModule.Drones));
        var entity = admitted.Definition.Drone(0);
        sim.AdvanceTo(42100000);
        var anchor = api.Read(entity).Motion;
        Assert.Equal(42100000, anchor.TimeUs);
        sim.AdvanceTo(42500000);
        Assert.Equal(42500000, api.Read(entity).AnchorUs);
        Assert.Equal(anchor, api.Read(entity).Motion);
        sim.AdvanceTo(42600000);
        Assert.Equal(42600000, api.Read(entity).Motion.TimeUs);
    }

    [Fact]
    public void Offline_target_loss_stops_the_task_at_the_captured_damage_boundary()
    {
        var admitted = CombatAdmission.Compile(Case("target-loss").Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(admitted.Simulation);
        sim.AdvanceTo(3300000); // Frozen ShipDestroyed, NavigationEnded and zero-motion anchor share this boundary.
        var row = sim.Api<DroneApi>(EveModules.Id(EveModule.Drones)).Read(admitted.Definition.Drone(0));
        Assert.Equal(2, row.Task);
        Assert.Equal(-1, row.Target);
        Assert.Equal(Vec3.Zero, row.DesiredVelocity);
        Assert.Equal(7300000, row.ReadyAtUs);
        Assert.Contains(sim.DrainEvents(), e => e.TimeUs == 3300000 && e.Code == (int)EveEvent.ShipDestroyed);
    }

    [Fact]
    public void Rejected_retargets_retain_task_and_runtime_ticks_allocate_nothing()
    {
        var session = CombatAdmission.Compile(Case("rejections").Input.Scenario(Shared.Data)).Value!;
        new Simulation(session.Simulation).AdvanceTo(30000000);
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(0);
        using (var allocation = new AllocationMeasurement())
        {
            sim.AdvanceTo(11000000);
            Assert.Equal(0, allocation.AllocatedBytes);
        }
        var api = sim.Api<DroneApi>(EveModules.Id(EveModule.Drones));
        var row = api.Read(session.Definition.Drone(0));
        Assert.Equal("zeta", session.Definition.Ships[row.Target].Id);
        Assert.Equal(1, row.Task); Assert.Equal(DroneStatus.Deployed, row.Status);
        var reasons = sim.DrainEvents().Where(e => e.Code == (int)EveEvent.CommandRejected)
            .Select(e => (EveReason)e.Reason).ToArray();
        Assert.Equal(new[] { EveReason.DroneNotDeployed, EveReason.DroneAlreadyDeployed,
            EveReason.DroneOwnerLockRequired, EveReason.DroneTargetControlRange, EveReason.TargetUnavailable,
            EveReason.DroneOwnerLockRequired, EveReason.DroneTargetControlRange, EveReason.TargetUnavailable },
            reasons);
    }

    [Fact]
    public void Fractional_relaunch_invalidates_the_previous_guidance_clock()
    {
        // Scheduling regression, not an independently captured fractional-time trajectory.
        var input = Case("orders").Input.Scenario(Shared.Data) with { DroneCommands = [] };
        var admitted = CombatAdmission.Compile(input).Value!;
        var sim = new Simulation(admitted.Simulation);
        sim.AdvanceTo(0);
        var initialEvents = sim.Footprint().PendingEvents;
        var entity = admitted.Definition.Drone(0);
        var module = EveModules.Id(EveModule.Drones);
        EventSeed Seed(long time, DroneOrder order) => new(time, EvePhases.Id(EvePhase.OrdinaryActivation),
            time, module, (int)order, entity, -1, 0);
        var seeds = FutureInputAdmission.Compile(admitted.Simulation, 0,
            [Seed(1025000, DroneOrder.Launch), Seed(1075000, DroneOrder.ReturnToBay),
                Seed(1125000, DroneOrder.Launch)]).Value!;
        Assert.True(sim.Enqueue(seeds));
        sim.AdvanceTo(1175000);
        var api = sim.Api<DroneApi>(module);
        Assert.Equal(1125000, api.Read(entity).AnchorUs);
        Assert.Equal(3, api.Read(entity).MotionEpoch);
        sim.AdvanceTo(1200000);
        Assert.Equal(1200000, api.Read(entity).AnchorUs);
        Assert.Equal(DroneStatus.Deployed, api.Read(entity).Status);
        Assert.Equal(initialEvents + 1, sim.Footprint().PendingEvents);
        var snapshot = sim.Capture();
        sim.AdvanceTo(2000000);
        var hash = sim.StateHash();
        sim.Restore(snapshot); sim.AdvanceTo(2000000);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(initialEvents + 1, sim.Footprint().PendingEvents);
    }

    [Theory]
    [InlineData(DroneOrder.Engage), InlineData(DroneOrder.ReturnToBay)]
    public void Fractional_orders_sample_motion_before_changing_guidance(DroneOrder order)
    {
        var admitted = CombatAdmission.Compile(Case("orders").Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(admitted.Simulation);
        var entity = admitted.Definition.Drone(0);
        sim.AdvanceTo(8000000);
        var space = sim.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        var before = space.Read(entity);
        var seed = new EventSeed(8050000, EvePhases.Id(EvePhase.OrdinaryActivation), 999,
            EveModules.Id(EveModule.Drones), (int)order, entity, -1, 0);
        Assert.True(sim.Enqueue(FutureInputAdmission.Compile(admitted.Simulation, 8000000, [seed]).Value!));
        sim.AdvanceTo(8050000);
        Assert.NotEqual(before.Position, space.Read(entity).Position);
        var row = sim.Api<DroneApi>(EveModules.Id(EveModule.Drones)).Read(entity);
        Assert.Equal(8050000, row.AnchorUs);
        Assert.Equal(order == DroneOrder.Engage ? DroneStatus.Deployed : DroneStatus.Returning, row.Status);
        Assert.Contains(sim.DrainEvents(), e => e.TimeUs == 8050000
            && e.Code == (int)(order == DroneOrder.Engage ? EveEvent.CommandRejected : EveEvent.CommandAccepted));
    }

    [Theory]
    [InlineData("orders"), InlineData("rejections"), InlineData("count")]
    [InlineData("bandwidth"), InlineData("target-loss")]
    [InlineData("orbit-journey"), InlineData("orbit-bay"), InlineData("orbit-replacement")]
    [InlineData("orders", true), InlineData("rejections", true), InlineData("count", true)]
    [InlineData("bandwidth", true), InlineData("target-loss", true), InlineData("orbit-journey", true)]
    [InlineData("orbit-bay", true), InlineData("orbit-replacement", true)]
    public async Task Public_orders_match_captured_group_lifecycle_targets_resources_and_export(string suffix,
        bool scripted = false)
    {
        var c = Case(suffix);
        var input = PublicInput(c);
        var codes = suffix switch { "rejections" => new[] { -4, 0, 0, -102, -9, -7, 0, -102, -9, -7, 0, -4 },
            "count" or "bandwidth" => [0, -8, 0, 0, -8, 0], "target-loss" => [0, 0, -7, 0],
            "orbit-replacement" => [-4, 0, 0, 0, 0, -7, 0, 0, 0, -4],
            _ => new int[input.Commands!.Count] };
        var accepted = input.Commands!.Where((_, i) => codes[i] == 0)
            .Where(command => !(suffix == "rejections" && command.Tick == 3
                || suffix == "orbit-replacement" && command.Tick == 7))
            .Select(command => command with { Tick = command.Tick + 1,
                Command = command.Command with { TimeUs = null } }).ToArray();
        var session = CombatReplaySession.Open(Shared.Data, scripted ? ScriptInput(input) : input);
        var manual = scripted ? CombatReplaySession.Open(Shared.Data,
            ScriptInput(input with { Commands = [] }) with { Commands = accepted }) : null;
        try
        {
            var bucket = 0d; JsonNode memory = null!;
            for (var tick = 1; tick <= input.DurationSeconds; tick++)
            {
                var before = JsonNode.Parse(ReplayJson.Bytes(session.Observe("alpha")))!;
                var step = session.Step("tick-" + tick, session.Revision, budgetMs: 1);
                Assert.Single(step.Frames);
                if (!scripted) continue;
                Assert.Equal(ReplayJson.Hash(manual!.Step("t" + tick, manual.Revision).Frames),
                    ReplayJson.Hash(step.Frames));
                var record = JsonNode.Parse(ReplayJson.Bytes(step.Records.Single()))!["scripts"]![0]!;
                Assert.Null(record["fault"]); var used = record["cpuUsed"]!.GetValue<double>();
                Assert.InRange(used, 0, Math.Min(100, 20 + bucket));
                bucket = Math.Clamp(bucket + 20 - used, 0, 10000);
                Assert.Equal(bucket, record["bucket"]!.GetValue<double>());
                memory = JsonNode.Parse(JsonNode.Parse(ReplayJson.Bytes(session.Observe("alpha")))!
                    ["memory"]!.GetValue<string>())!;
                Assert.True(JsonNode.DeepEquals(before["observation"]!["ships"]!.AsArray()
                    .Single(s => (string?)s!["id"] == "alpha")!["droneGroups"], memory["last"]));
            }
            if (scripted)
            {
                Assert.Equal(codes, memory["codes"]!.AsArray().Select(n => n!.GetValue<int>()));
                Assert.Equal(accepted.Select(c => (c.Command, "script")), session.Frames(1, session.Tick).Records
                    .SelectMany(r => r!.Commands).Select(r => (r.Command, r.Source)));
            }
            var reference = CaseFiles.ReadReference(Root, "legacy", c.Id)!.Stats;
            foreach (var time in c.ObserveAtUs)
            {
                // Timed native commands appear in the ending frame; script intents use the next tick's
                // start +1us. Compare subsequent captured samples, not those pre-intent snapshots.
                if (scripted && c.Input.DroneCommands!.Any(command => command.TimeUs == time)) continue;
                var frame = session.Frames((int)(time / 1000000), (int)(time / 1000000)).Frames.Single();
                foreach (var group in c.Input.DroneGroups!)
                {
                    var observed = frame.Entities.Single(e => e.Id == group.Ship).DroneGroups!
                        .Single(g => g.Path == group.Path);
                    var path = time + "/groups/" + group.Ship + "/" + group.Path + "/";
                    foreach (var (status, native) in new[] { ("inBay", "in_bay"), ("deployed", "deployed"),
                        ("returning", "returning"), ("destroyed", "destroyed") })
                        Assert.Equal(reference[path + native], observed.Members.Count(m => m.Status == status));
                    foreach (var target in input.Ships)
                        Assert.Equal(reference[path + "target/" + target.Id],
                            observed.Members.Count(m => m.TargetId == target.Id));
                    var bay = time + "/ships/" + group.Ship + "/bay/";
                    var carrierGroups = frame.Entities.Single(e => e.Id == group.Ship).DroneGroups!;
                    Assert.Equal(reference[bay + "occupiedActive"], carrierGroups.Sum(g => g.OccupiedActive));
                    Assert.Equal(reference[bay + "occupiedBandwidth"], carrierGroups.Sum(g => g.OccupiedBandwidth));
                    if (!suffix.StartsWith("orbit-", StringComparison.Ordinal)) continue;
                    var stats = new Dictionary<string, double>();
                    for (var i = 0; i < observed.Members.Count; i++)
                    {
                        var member = observed.Members[i];
                        var pathMember = time + "/ships/" + group.Ship + ".drone." + group.Members[i] + "/drone/";
                        if (reference[pathMember + "returnAndOrbit"] == 1)
                            Assert.Equal("returnAndOrbit", observed.Order);
                        if (member.Status == "inBay") continue;
                        var entity = frame.Entities.Single(e => e.Id == member.Id);
                        for (var axis = 0; axis < 3; axis++)
                        {
                            stats[pathMember + "xyz"[axis]] = entity.Pos[axis];
                            stats[pathMember + "v" + "xyz"[axis]] = entity.Vel[axis];
                        }
                    }
                    var tolerance = CaseFiles.ReadTolerance(Root);
                    // Script motion is bitwise-tested against same-time public inputs above. The intentional
                    // +1us gate precludes native numerical trajectory parity; retain native motion directions.
                    if (!scripted) Assert.All(stats, s => Assert.True(tolerance.Close(s.Key, reference[s.Key], s.Value),
                        s.Key + ": " + s.Value + " != " + reference[s.Key]));
                    Assert.All(stats, s => Assert.Equal(Math.Sign(reference[s.Key]), Math.Sign(s.Value)));
                }
            }
            var initial = session.InitialFrame.Entities.Single(e => e.Id == "alpha").DroneGroups!;
            var final = session.Frames(session.Tick, session.Tick).Frames.Single()
                .Entities.Single(e => e.Id == "alpha");
            Assert.Equal(initial.SelectMany(g => g.Members).Select(m => m.Id),
                final.DroneGroups!.SelectMany(g => g.Members).Select(m => m.Id));
            if (suffix == "orders")
            {
                var spawned = session.Frames(1, session.Tick).Frames.SelectMany(f => f.Events)
                    .Where(e => e.Kind == "spawned").Select(e => ((EntityInfo)e.Details["entity"]!).Id).ToArray();
                Assert.Equal(4, spawned.Length); Assert.Equal(spawned.Take(2), spawned.Skip(2));
            }
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        }
        finally { await session.CloseAsync(); if (manual is not null) await manual.CloseAsync(); }
    }

    internal static ScenarioInput ScriptInput(ScenarioInput input)
    {
        var calls = input.Commands!.Select(c => $"if(Game.time==={c.Tick}){{"
            + $"const g=s.droneGroups['{c.Command.Module}'];Memory.codes.push("
            + ScenarioScriptTests.DroneCall(c.Command) + ");" + ScenarioScriptTests.DroneCall(c.Command) + ";}");
        return input with { Commands = null, Scripts = new Dictionary<string, IReadOnlyDictionary<string, string>>
            { ["alpha"] = new Dictionary<string, string> { ["main.js"] = "module.exports.loop=()=>{"
                + "const s=Game.ships.alpha;Memory.codes||=[];Memory.last=s?.droneGroups;"
                + string.Concat(calls) + "};" } } };
    }

    internal static ScenarioInput PublicInput(CombatCase c)
    {
        using var source = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,
            "tools/capture/combat/" + (c.CaptureFamily is null ? "drone_scenarios.json"
                : "drone_orbit_scenarios.json"))));
        var pilots = source.RootElement.EnumerateArray().Single(s => s.GetProperty("id").GetString() == c.Id)
            .GetProperty("pilots").EnumerateArray().ToDictionary(p => p.GetProperty("id").GetString()!);
        var ships = c.Input.Ships.Where(s => s.Drone is null).Select(s => new ScenarioShip(s.Id, s.Team, s.Id,
            CombatReplaySessionTests.Fit(pilots[s.Id].GetProperty("eft").GetString()!))).ToArray();
        var setup = string.Concat(c.Input.Ships.Where(s => s.Drone is null).Select(s =>
            $"setup.place('{s.Id}',[{s.Position.X},0,0],[0,0,0]);"
            + $"setup.setFractions('{s.Id}',{JsonSerializer.Serialize(ReplayCorpus.Fractions(s),
                NEngine.Host.Fitting.FitEvalContract.Json)});"
            + string.Concat(s.LockedTargets.Select(t => $"setup.lock('{s.Id}','{t}');"))));
        var commands = c.Input.DroneCommands!.Select(command => new ScenarioCommand((int)(command.TimeUs / 1000000),
            ships.Single(s => s.Id == command.Ship).Team, new(command.Ship, command.Kind switch
            {
                "launch" => "droneLaunch", "engage" => "droneEngage",
                "returnAndOrbit" => "droneReturnAndOrbit", _ => "droneReturnToBay",
            }, command.Group, command.Target, command.TimeUs))).ToArray();
        return new(c.Input.Seed, (int)(c.ObserveAtUs[^1] / 1000000),
            ships.Select(s => new ScenarioTeam(s.Team, s.Team, "#fff")).ToArray(), ships, commands, Setup: setup);
    }

    [Theory]
    [InlineData("recalled", true), InlineData("docked", true)]
    [InlineData("destroyed", false), InlineData("expired", false)]
    public async Task Replay_verifier_checks_drone_reappearance_before_output_comparison(string reason, bool allowed)
    {
        var input = PublicInput(Case("orders")) with { DurationSeconds = 1,
            Commands = [new(1, "alpha", new("alpha", "droneLaunch", "drone:0"))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            session.Step("launch", 0);
            using var file = new ReplayTestFile(); session.Export(file.Path);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
            var lines = file.Read();
            var events = lines[2]["frame"]!["events"]!.AsArray();
            var info = events.First(e => (string?)e!["kind"] == "spawned")!["entity"]!;
            var sequence = events.Last()!["seq"]!.GetValue<long>();
            events.Add(new JsonObject { ["seq"] = sequence + 1, ["timeUs"] = 1000000,
                ["kind"] = "despawned", ["entityId"] = info["id"]!.GetValue<string>(), ["reason"] = reason });
            events.Add(new JsonObject { ["seq"] = sequence + 2, ["timeUs"] = 1000000,
                ["kind"] = "spawned", ["entity"] = info.DeepClone() });
            file.Write(lines);
            // Permitted identity reuse passes structure, but these invented facts must still fail replay equality.
            var result = ReplayVerifier.Verify(Shared.Data, file.Path);
            Assert.False(result.Valid);
            Assert.Equal(allowed ? "REPLAY_MISMATCH" : "INVALID_REPLAY", result.Code);
            if (!allowed) Assert.Equal($"frame.events[{events.Count - 1}].entity.id", result.Path);
            events.RemoveAt(events.Count - 2); // No despawn: even an unchanged live drone cannot spawn twice.
            file.Write(lines);
            result = ReplayVerifier.Verify(Shared.Data, file.Path);
            Assert.Equal("INVALID_REPLAY", result.Code);
            Assert.Equal($"frame.events[{events.Count - 1}].entity.id", result.Path);
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Unprefixed_order_stays_unsupported_and_old_deactivate_recall_remains_available()
    {
        var input = PublicInput(Case("orders")) with { DurationSeconds = 4,
            Commands = [new(1, "alpha", new("alpha", "droneLaunch", "drone:0")),
                new(2, "alpha", new("alpha", "returnAndOrbit", "drone:0")),
                new(3, "alpha", new("alpha", "deactivate", "drone:0"))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        try
        {
            for (var tick = 1; tick <= 4; tick++) session.Step("tick" + tick, session.Revision);
            var events = session.Frames(1, 4).Frames.SelectMany(f => f.Events).ToArray();
            Assert.Contains(events, e => e.Kind == "commandRejected"
                && (string?)e.Details["reason"] == "UNSUPPORTED_MECHANISM");
            Assert.All(session.Frames(4, 4).Frames.Single().Entities.Single(e => e.Id == "alpha").DroneGroups!,
                g => Assert.Equal("inBay", g.Status));
        }
        finally { await session.CloseAsync(); }
    }
}
