using System.Text.Json;
using NEngine.Check;
using NEngine.Host;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Missiles;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MotionAllocationCollection>]
public sealed class SourceThermalTests
{
    private static string Root => ScenarioStdioClient.Root;
    public static TheoryData<string> Controls => new(Directory.GetFiles(Path.Combine(Root,
        "cases/combat/commands"), "combat-heat-*.json").Where(IsSourceControl));

    private static bool IsSourceControl(string file)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(file));
        return document.RootElement.GetProperty("schemaVersion").GetInt32() == 21;
    }

    [Fact]
    public void Injector_burnout_rejects_postburn_activation_and_both_overload_intents_without_reference_credit()
    {
        var control = HeatCombatCase.Read(Path.Combine(Root, "tests/fixtures/injector-heat-lifecycle.json"));
        var actual = control.Run(Shared.Data);
        Assert.Equal(actual, control.Run(Shared.Data, restore: true));
        Assert.Equal(0, actual["11600000/members/owner/gun1/hitpoints"]);
        Assert.Equal(11600000, actual["11600000/members/owner/gun1/burnedAtUs"]);
        Assert.Equal(1, actual["64000000/modules/owner/gun1/activations"]);
        foreach (var (time, action) in new[] { (60000000, "activate"), (61000000, "overload"), (62000000, "overload") })
            Assert.Equal(-104, actual[$"64000000/commands/heat/owner/gun1/{time}/{action}/code"]);
    }

    [Theory, MemberData(nameof(Controls))]
    public void Source_consumers_match_applicable_unchanged_native_observations_and_restore(string file)
        => CompareSourceControl(file, Root);

    [Fact]
    public void Historical_no_stop_control_matches_full_native_source_and_snapshot_replay()
    {
        // Retain the original negative bytes in place; this is not another counted/public replay fixture.
        var history = Path.Combine(Root, "cases/diagnostics/719/no-stop");
        CompareSourceControl(Path.Combine(history,
            "cases/combat/commands/combat-heat-source-local-shield.json"), history);
    }

    private static void CompareSourceControl(string file, string evidenceRoot)
    {
        var control = HeatCombatCase.Read(file);
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(evidenceRoot,
            "cases/ref/legacy/" + control.Id + ".json")));
        CombatProvenance.Validate(file, Root, control.Id, document.RootElement, Path.Combine(evidenceRoot,
            "cases/ref/legacy/combat-raw/" + control.Id + ".json"));
        var expected = CaseFiles.ReadReference(evidenceRoot, "legacy", control.Id)!;
        var actual = control.Run(Shared.Data);
        Assert.Equal(actual, control.Run(Shared.Data, restore: true));
        var failures = new Comparer(Shared.Data, CaseFiles.ReadTolerance(Root), [])
            .JudgeStats(actual, [expected]).Mismatches;
        Assert.True(failures.Count == 0, control.Id + "\n" + string.Join("\n", failures.Select(f => f.Detail)));
    }

    [Theory]
    [InlineData("local-shield"), InlineData("remote-armor"), InlineData("remote-shield")]
    public void Paid_source_activation_times_match_native_control(string family)
    {
        var file = Path.Combine(Root, "cases/combat/commands/combat-heat-source-" + family + ".json");
        var control = HeatCombatCase.Read(file);
        var session = control.Compile(Shared.Data);
        var sim = new Simulation(session.Simulation);
        Assert.True(sim.Enqueue(FutureInputAdmission.Compile(session.Simulation, 0,
            control.Commands(session.Definition)).Value!));
        sim.AdvanceTo(control.ObserveAtUs[^1]);
        var actual = sim.DrainEvents().Where(e => e.Code == (int)EveEvent.Activated)
            .Select(e => e.TimeUs).ToArray();
        using var native = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,
            "cases/ref/legacy/combat-raw/combat-heat-source-" + family + ".json")));
        var expected = native.RootElement.GetProperty("capture").GetProperty("events").EnumerateArray()
            .Where(e => e.GetProperty("kind").GetString() == "Activated")
            .Select(e => e.GetProperty("timeUs").GetInt64()).ToArray();
        Assert.Equal(expected, actual);
    }

    [Theory, MemberData(nameof(Controls))]
    public void Actual_burnouts_cancel_sources_and_replay_all_events_without_tick_allocation(string file)
    {
        if (!file.Contains("burnout", StringComparison.Ordinal)
            && !file.Contains("passive", StringComparison.Ordinal)) return;
        var control = HeatCombatCase.Read(file);
        using var native = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,
            "cases/ref/legacy/combat-raw/" + control.Id + ".json")));
        var burns = native.RootElement.GetProperty("capture").GetProperty("burnouts").EnumerateArray().ToArray();
        Assert.NotEmpty(burns);
        var admitted = control.Compile(Shared.Data);
        Simulation Start()
        {
            var sim = new Simulation(admitted.Simulation);
            Assert.True(sim.Enqueue(FutureInputAdmission.Compile(admitted.Simulation, 0,
                control.Commands(admitted.Definition)).Value!));
            return sim;
        }
        var end = control.ObserveAtUs[^1];
        var warm = Start(); warm.AdvanceTo(end);
        foreach (var checkpoint in new[] { burns[0].GetProperty("timeUs").GetInt64() - 1,
            burns[^1].GetProperty("timeUs").GetInt64() })
        {
            var sim = Start(); sim.AdvanceTo(checkpoint);
            var snapshot = sim.Capture();
            using (var allocation = new AllocationMeasurement())
            {
                sim.AdvanceTo(end);
                Assert.Equal(0, allocation.AllocatedBytes);
            }
            var hash = sim.StateHash(); var events = sim.DrainEvents();
            foreach (var restored in new[] { sim, Start() })
            {
                restored.Restore(snapshot); restored.AdvanceTo(end);
                Assert.Equal(hash, restored.StateHash()); Assert.Equal(events, restored.DrainEvents());
            }
            var heat = sim.Api<ThermalApi>(EveModules.Id(EveModule.Fitted));
            for (var s = 0; s < admitted.Definition.Ships.Length; s++)
            {
                var ship = admitted.Definition.Ship(s);
                if (admitted.Definition.Ships[s].Fitted?.Thermal is not { } thermal) continue;
                var rows = Enumerable.Range(0, thermal.Members.Length).Select(m => heat.Read(ship, m))
                    .Where(r => r.BurnedAtUs >= 0).ToArray();
                Assert.Equal(burns.Where(b => b.GetProperty("shipId").GetString()
                    == admitted.Definition.Ships[s].Id).Select(b => b.GetProperty("timeUs").GetInt64()).Order(),
                    rows.Select(r => r.BurnedAtUs).Order());
                Assert.All(rows, r => Assert.Equal(0, r.Hitpoints));
            }
        }
    }

    [Fact]
    public void Paid_missile_packet_survives_source_burnout_and_reads_live_receiver_signature()
    {
        var control = HeatCombatCase.Read(Path.Combine(Root,
            "cases/combat/commands/combat-heat-source-missile-burnout.json"));
        var admitted = control.Compile(Shared.Data);
        var sim = new Simulation(admitted.Simulation);
        Assert.True(sim.Enqueue(FutureInputAdmission.Compile(admitted.Simulation, 0,
            control.Commands(admitted.Definition)).Value!));
        var weapon = admitted.Definition.Module(0);
        sim.AdvanceTo(2000000);
        var fitted = sim.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        var packet = fitted.Missile(weapon);
        Assert.Equal(admitted.Definition.Modules[0].Damage, packet.Damage, 10);
        Assert.Equal(1, sim.Api<MissileApi>(EveModules.Id(EveModule.Missiles)).Read(weapon).Flying);
        sim.AdvanceTo(8000000);
        var events = sim.DrainEvents();
        var burn = Assert.Single(events, e => e.Code == (int)EveEvent.ModuleBurnedOut);
        var impact = Assert.Single(events, e => e.Code == (int)EveEvent.MissileImpacted);
        Assert.True(impact.TimeUs > burn.TimeUs);
        var signature = fitted.Signature(admitted.Definition.Ship(1));
        var row = sim.Api<MissileApi>(EveModules.Id(EveModule.Missiles)).Read(weapon);
        Assert.Equal(signature, row.Signature);
        Assert.Equal(packet.Damage * MissileMath.Application(packet, signature, 0), row.Damage);
        Assert.True(sim.Api<ThermalApi>(EveModules.Id(EveModule.Fitted)).Burned(weapon));
    }
}
