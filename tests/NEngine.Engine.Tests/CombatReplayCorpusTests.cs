using System.Text.Json;
using NEngine.Check;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CombatReplayCorpusTests
{
    private static string Root => ScenarioStdioClient.Root;

    [Fact]
    public async Task Corpus_export_rejects_stale_replays_without_removing_them()
    {
        var directory = Directory.CreateTempSubdirectory("replay-corpus-");
        try
        {
            var stale = Path.Combine(directory.FullName, "combat-missile-light-expiry.nfreplay.jsonl.gz");
            File.WriteAllText(stale, "previous artifact");
            await Assert.ThrowsAsync<InvalidDataException>(() => ReplayCorpus.Run(Shared.Data, Root,
                directory.FullName));
            Assert.Equal("previous artifact", File.ReadAllText(stale));
            Assert.Single(directory.GetFiles());
        }
        finally { directory.Delete(true); }
    }

    [Fact]
    public async Task Every_original_case_is_faithful_or_individually_excluded()
    {
        using var sources = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,
            "tools/capture/combat/scenarios.json")));
        var sourceById = sources.RootElement.EnumerateArray().ToDictionary(s => s.GetProperty("id").GetString()!);
        ReplayCorpus.ValidateAccounting(Root);
        var covered = new HashSet<string>();
        var excluded = new HashSet<string>();
        var accounting = File.ReadAllText(Path.Combine(Root, "docs/ARCHITECTURE.md"));
        foreach (var fixture in Directory.GetFiles(Path.Combine(Root, "cases/combat"), "*.json")
            .Where(p => !p.EndsWith("combat-station-resupply.json", StringComparison.Ordinal))
            .Where(p => !ReplayCorpus.SeparateCases.ContainsKey(Path.GetFileNameWithoutExtension(p)))
            .Select(CombatCase.Read))
        {
            if (ReplayCorpus.Exclusions.TryGetValue(fixture.Id, out var reason))
            {
                Assert.Contains("| `" + fixture.Id + "` | 排除：", accounting);
                Assert.NotEmpty(reason);
                if (fixture.SchemaVersion == 3)
                {
                    Assert.All(fixture.Input.Ships, s => Assert.Equal(0, s.CapacitorCapacity));
                    Assert.All(fixture.Input.Ships, s => Assert.Equal(0, s.Shield.Capacity));
                    Assert.All(fixture.Input.Ships, s => Assert.Equal(0, s.Armor.Capacity));
                }
                else
                {
                    Assert.Contains(fixture.Input.Ships, s => s.Modules.Any(m => m.Active
                        && m.Target is not null && !s.LockedTargets.Contains(m.Target)));
                    using var evidence = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,
                        "cases/ref/legacy/combat-raw/" + fixture.Id + ".json")));
                    var exact = ReplayCorpus.Convert(Shared.Data, fixture, sourceById[fixture.Id],
                        evidence.RootElement);
                    var fault = Assert.Throws<ScenarioFault>(() => CombatReplaySession.Open(Shared.Data, exact));
                    Assert.Equal("INVALID_INPUT", fault.Code);
                    Assert.EndsWith("/target", fault.Path);
                }
                Assert.True(excluded.Add(fixture.Id));
                continue;
            }
            Assert.Contains("| `" + fixture.Id + "` | 公开：", accounting);
            using var raw = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,
                "cases/ref/legacy/combat-raw/" + fixture.Id + ".json")));
            var input = ReplayCorpus.Convert(Shared.Data, fixture, sourceById[fixture.Id], raw.RootElement);
            foreach (var ship in input.Ships)
            {
                var captured = raw.RootElement.GetProperty("request").GetProperty("participants").EnumerateArray()
                    .Single(p => p.GetProperty("id").GetString() == ship.Id).GetProperty("fit");
                Assert.Equal(captured.GetProperty("shipTypeId").GetInt32(), ship.Fit.HullTypeId);
                Assert.Equal(captured.GetProperty("items").EnumerateArray()
                    .Select(m => m.GetProperty("typeId").GetInt32()), ship.Fit.Modules.Select(m => m.TypeId));
                Assert.Equal(captured.GetProperty("items").EnumerateArray().Select(m =>
                    m.GetProperty("chargeTypeId").ValueKind == JsonValueKind.Null ? (int?)null
                        : m.GetProperty("chargeTypeId").GetInt32()), ship.Fit.Modules.Select(m => m.ChargeTypeId));
            }
            var session = CombatReplaySession.Open(Shared.Data, input);
            AssertOpening(fixture, session);
            while (session.Tick < input.DurationSeconds)
                session.Step("step" + session.Tick, session.Revision, input.DurationSeconds, 30000);
            Assert.Equal(input.DurationSeconds + 1, session.Frames(0, session.Tick).Frames.Count);
            Assert.All(session.Frames(0, session.Tick).Frames, f => Assert.Equal(f.Tick * 1_000_000L, f.TimeUs));
            Assert.Equal(input.Commands!.Count, session.Frames(1, session.Tick).Records.Sum(r => r!.Commands.Count));
            foreach (var command in input.Commands)
                Assert.Contains(session.Frames(command.Tick, command.Tick).Records.Single()!.Commands,
                    c => c.Command == command.Command && c.Owner == command.Owner);
            if (fixture.Id == "combat-drone-lifecycle")
            {
                Assert.Equal(20, Assert.Single(input.Commands).Tick);
                Assert.Contains(session.InitialFrame.Events, e => e.Kind == "spawned");
                Assert.Contains(session.Frames(0, session.Tick).Frames.SelectMany(f => f.Events),
                    e => e.Kind == "despawned" && Equals(e.Details["reason"], "recalled"));
            }
            foreach (var original in fixture.Input.Commands ?? [])
                Assert.Contains(input.Commands, c => c.Tick == original.TimeUs / 1_000_000
                    && c.Command.TimeUs == original.TimeUs
                    && c.Command.Ship == original.Ship && c.Command.Target == original.Target);
            foreach (var original in fixture.Input.Ships.SelectMany(s => s.Modules
                .Where(m => m.StopAtUs is not null).Select(m => (s, m))))
            {
                Assert.Contains(input.Commands, c => c.Tick == original.m.StopAtUs / 1_000_000
                    && c.Command.TimeUs == original.m.StopAtUs
                    && c.Command.Ship == original.s.Id && c.Command.Action == "deactivate");
                var initialModule = session.InitialFrame.Entities.Single(e => e.Id == original.s.Id).Modules
                    .Single(m => m.TargetId is not null);
                var cycle = initialModule.CycleUs!.Value;
                var stop = original.m.StopAtUs!.Value;
                var paidEnd = stop % cycle == 0 ? stop : (stop / cycle + 1) * cycle;
                var tick = (int)((paidEnd + 999999) / 1_000_000);
                var frame = session.Frames(tick, tick).Frames.Single();
                Assert.DoesNotContain(frame.ActiveEffects, e => e.SourceId == original.s.Id);
            }
            using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
            await session.CloseAsync();
            Assert.True(covered.Add(fixture.Id));
        }
        Assert.Empty(covered.Intersect(excluded));
        Assert.Equal(ReplayCorpus.Exclusions.Keys.Order(), excluded.Order());
        Assert.Equal(17, covered.Count); Assert.Equal(13, excluded.Count);
        Assert.Equal(ReplayCorpus.Faithful.Order(), covered.Order());
        foreach (var (id, reason) in ReplayCorpus.SeparateCases)
        {
            Assert.NotEmpty(reason);
            Assert.Contains("| `" + id + "` | 独立：", accounting);
        }
        foreach (var (id, reason) in ReplayCorpus.SupportingAudits)
        {
            Assert.NotEmpty(reason);
            Assert.Contains("| `" + id + "` | 辅助：", accounting);
        }
        foreach (var (id, reason) in ReplayCorpus.UnsupportedSources)
        {
            Assert.NotEmpty(reason);
            Assert.Contains("| `" + id + "` | 未支持：", accounting);
        }
    }

    public static TheoryData<string> GeneratedBurnouts => new(ReplayCorpus.GeneratedSourceCases.Keys);

    [Theory, MemberData(nameof(GeneratedBurnouts))]
    public void Each_generated_burnout_requires_its_own_unique_fixture_and_authored_source(string id)
    {
        var sources = ReplayCorpus.SourceIds(Root);
        var fixtures = ReplayCorpus.FixtureIds(Root);
        var authored = ReplayCorpus.GeneratedSourceCases[id];
        ReplayCorpus.ValidateAccounting(sources, fixtures);
        Assert.DoesNotContain(id, sources); Assert.Contains(authored, sources); Assert.Contains(id, fixtures);
        Assert.Throws<InvalidDataException>(() => ReplayCorpus.ValidateAccounting(sources,
            fixtures.Where(f => f != id)));
        Assert.Throws<InvalidDataException>(() => ReplayCorpus.ValidateAccounting(sources, fixtures.Append(id)));
        Assert.Throws<InvalidDataException>(() => ReplayCorpus.ValidateAccounting(
            sources.Where(s => s != authored), fixtures));
        Assert.Throws<InvalidDataException>(() => ReplayCorpus.ValidateAccounting(sources.Append(id), fixtures));
    }

    [Fact]
    public void Thermal_authored_generated_and_unsupported_inputs_are_accounted_without_public_credit()
    {
        using var authored = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,
            "tools/capture/combat/source_heat_scenarios.json")));
        var sources = ReplayCorpus.SourceIds(Root); var fixtures = ReplayCorpus.FixtureIds(Root);
        const string injector = "combat-heat-source-injector";
        var passive = new[] { "combat-heat-passive-absolute", "combat-heat-passive-clamp" };
        var generated = ReplayCorpus.GeneratedSourceCases;
        Assert.Equal(14, generated.Count);
        Assert.Equal(generated.Values.Concat(passive).Append(injector).Order(),
            authored.RootElement.EnumerateArray().Select(s => s.GetProperty("id").GetString()).Order());
        var controls = generated.Keys.Concat(generated.Values).Concat(passive).ToArray();
        Assert.Equal(30, controls.Length);
        Assert.All(controls, id => Assert.Contains("Offline", ReplayCorpus.SeparateCases[id]));
        Assert.DoesNotContain(injector, fixtures); Assert.DoesNotContain(injector, ReplayCorpus.Faithful);
        Assert.DoesNotContain(injector, ReplayCorpus.SeparateCases.Keys);
        Assert.Throws<InvalidDataException>(() => ReplayCorpus.ValidateAccounting(sources, fixtures.Append(injector)));
        Assert.Throws<InvalidDataException>(() => ReplayCorpus.ValidateAccounting(
            sources.Where(s => s != injector), fixtures));
    }

    [Theory]
    [InlineData("source"), InlineData("fixture"), InlineData("both")]
    [InlineData("duplicate-source"), InlineData("duplicate-fixture")]
    [InlineData("missing-source"), InlineData("missing-fixture")]
    [InlineData("fixture-identity"), InlineData("source-identity")]
    public void Discovery_rejects_unclassified_nested_commands_sources_and_nonunique_or_missing_ids(string change)
    {
        var temp = Directory.CreateTempSubdirectory("combat-discovery-").FullName;
        try
        {
            foreach (var directory in new[] { "cases/combat", "tools/capture/combat" })
                foreach (var path in Directory.GetFiles(Path.Combine(Root, directory), "*.json",
                    SearchOption.AllDirectories))
                {
                    var target = Path.Combine(temp, Path.GetRelativePath(Root, path));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(path, target);
                }
            ReplayCorpus.ValidateAccounting(temp);
            var source = Path.Combine(temp, "tools/capture/combat/heat_scenarios.json");
            var fixture = Path.Combine(temp, "cases/combat/commands/combat-heat-runtime-toggle.json");
            var newSources = Path.Combine(temp, "tools/capture/combat/future/deep");
            var newFixtures = Path.Combine(temp, "cases/combat/commands/future/deep");
            Directory.CreateDirectory(newSources); Directory.CreateDirectory(newFixtures);
            const string future = """{"id":"unknown-command","schemaVersion":999,"group":"future"}""";
            if (change is "source" or "both")
                File.WriteAllText(Path.Combine(newSources, "unrelated.json"), "[" + future + "]");
            if (change is "fixture" or "both")
                File.WriteAllText(Path.Combine(newFixtures, "unknown-command.json"), future);
            if (change == "duplicate-source") File.Copy(source, Path.Combine(newSources, "copy.json"));
            if (change == "duplicate-fixture")
                File.Copy(fixture, Path.Combine(newFixtures, Path.GetFileName(fixture)));
            if (change == "missing-source") File.Delete(source);
            if (change == "missing-fixture") File.Delete(fixture);
            if (change == "source-identity") File.WriteAllText(source, "[{\"schemaVersion\":999}]");
            if (change == "fixture-identity") File.WriteAllText(fixture, "{\"schemaVersion\":999}");
            Assert.Throws<InvalidDataException>(() => ReplayCorpus.ValidateAccounting(temp));
        }
        finally { Directory.Delete(temp, true); }
    }

    private static void AssertOpening(CombatCase fixture, CombatReplaySession session)
    {
        Assert.Equal(fixture.Input.Seed, session.Manifest.Seed);
        foreach (var ship in fixture.Input.Ships.Where(s => s.Drone is null))
        {
            var initial = session.InitialState.Ships.Single(s => s.Id == ship.Id);
            Assert.Equal(ship.Position, initial.Position); Assert.Equal(ship.Velocity, initial.Velocity);
            Assert.Equal(ReplayCorpus.Fractions(ship), initial.Fractions);
            Assert.Equal(ship.LockedTargets.Order(), initial.Locks.Order());
            var request = session.OriginalInput.Deserialize<ScenarioInput>(NEngine.Host.Fitting.FitEvalContract.Json)!
                .Ships.Single(s => s.Id == ship.Id).Fit;
            var fitted = new NEngine.Host.Fitting.FitEvaluator(new(Shared.Data)).Evaluate(request).Items;
            Close(ship.Shield.Capacity, fitted["ship"][263]);
            Close(ship.Armor.Capacity, fitted["ship"][265]);
            Close(ship.Hull.Capacity, fitted["ship"][9]);
            Close(ship.CapacitorCapacity, fitted["ship"][482]);
            Close(ship.LockRange, fitted["ship"][76]);
            Close(ship.SignatureRadius, fitted["ship"][552]);
            foreach (var module in ship.Modules)
            {
                var path = module.FitPath ?? ReplayCorpus.ModulePath(Shared.Data, Root, fixture.Id, ship.Id, module.Id);
                var state = initial.Modules.Single(m => m.Path == path);
                Assert.Equal(module.Active, state.State >= NEngine.Dogma.Fit.ModuleState.Active);
                Assert.Equal(module.Target, state.TargetId);
                var attributes = fitted[path];
                if (module.Kind == NEngine.Rules.Eve.Combat.ModuleKind.Turret)
                {
                    Close(module.CycleUs, attributes[51] * 1000);
                    Close(module.Range, attributes[54]); Close(module.Tracking, attributes[160]);
                    Close(module.Falloff, attributes[158]);
                    Close(module.Damage, attributes[64] * fitted[path + "/charge"]
                        .Where(a => a.Key is 114 or 116 or 117 or 118).Sum(a => a.Value));
                }
                if (module.AmmoPerActivation > 0)
                    Assert.Equal(new ScenarioSupply(module.Ammo, module.ReloadReserve), initial.Supplies[path]);
            }
            foreach (var drone in initial.Drones)
            {
                var originals = fixture.Input.Ships.Where(s => s.Drone?.Owner == ship.Id
                    && s.Drone.FitPath == drone.Path).ToArray();
                Assert.Equal(originals.Length, drone.State);
                Assert.Equal(originals.FirstOrDefault()?.Drone?.Target, drone.TargetId);
            }
        }
        static void Close(double original, double actual)
            => Assert.InRange(Math.Abs(actual - original), 0, Math.Max(1, Math.Abs(original)) * 1e-9);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1000000, true)]
    [InlineData(1000001, false)]
    public async Task Explicit_command_time_is_bounded_to_its_recorded_tick(long time, bool accepted)
    {
        var input = CombatReplaySessionTests.Webs() with
        { Commands = [new(1, "red", new("a", "deactivate", "med:0", TimeUs: time))] };
        var session = CombatReplaySession.Open(Shared.Data, input);
        var frame = session.Step("timed", 0).Frames.Single();
        Assert.Equal(accepted, frame.Events.Any(e => e.Kind == "commandApplied" && e.SourceId == "a"));
        if (accepted)
        {
            Assert.True(frame.Entities.Single(e => e.Id == "a").Modules[0].Deactivating);
            session.Step("complete-cycle", 1, 4);
            Assert.Contains(session.Frames(5, 5).Frames.Single().Events,
                e => e.Kind == "deactivated" && e.TimeUs == 5000000);
        }
        else Assert.Contains(frame.Events, e => e.Kind == "commandRejected"
            && Equals(e.Details["reason"], "INVALID_TIME"));
        using var file = new ReplayTestFile(); session.Export(file.Path); file.Verify();
        await session.CloseAsync();
    }

    [Theory]
    [InlineData("[Kestrel, real light smoke]\n\n\nLight Missile Launcher I, Scourge Light Missile\n")]
    [InlineData("[Raven, real torpedo smoke]\n\n\nTorpedo Launcher I, Scourge Torpedo\n")]
    public async Task Real_fit_missile_smoke_is_independent_of_original_corpus_ids(string eft)
    {
        var input = new ScenarioInput(17, 15, [new("a", "a", "#fff"), new("z", "z", "#fff")],
            [new("a", "a", "a", CombatReplaySessionTests.Fit(eft)),
                new("z", "z", "z", CombatReplaySessionTests.Fit("[Rifter, smoke target]\n"))],
            Setup: "setup.place('z',[500,0,0],[0,0,0]);setup.lock('a','z');"
                + "setup.setModuleState('a','high:0','active');setup.setModuleTarget('a','high:0','z');");
        var session = CombatReplaySession.Open(Shared.Data, input);
        Assert.Contains(session.InitialFrame.Events, e => e.Kind == "missileLaunched");
        session.Step("all", 0, 15, 30000);
        using var replay = new ReplayTestFile(); session.Export(replay.Path); replay.Verify();
        await session.CloseAsync();
    }
}
