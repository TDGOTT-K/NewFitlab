using System.Text.Json;
using NEngine.Check;
using NEngine.Host;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Missiles;
using Xunit;

namespace NEngine.Engine.Tests;

[Collection<MissileAllocationCollection>]
public sealed class MissileCombatTests
{
    private static string Root => Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
    private static CombatCase Case(string name) =>
        CombatCase.Read(Path.Combine(Root, "cases/combat/combat-missile-" + name + ".json"));

    [Theory]
    [InlineData("small-slow", "AF3941F033FA8DE175152EF55579B7C5D57BCE2D139269BCF1B4BD1C185B615A")]
    [InlineData("small-fast", "80DABB7558E3D7BD18FC712BDA5BA9D0BEB7E7D8484203E23EB58E1D50E351CB")]
    [InlineData("large-slow", "61860AB6517F5F481706D20B543A024C1D666DAC2FE56B1810FB8B27CC45D453")]
    [InlineData("large-fast", "829E5CF1060CEAFEB05B7F473CBD575DE008A356FCD950030E3F68E84A0088B1")]
    [InlineData("light-expiry", "25D09DD687EAAABFC3884A6AB3294BC5B5EB8EEC41688E53E656FA29AD0EC45A")]
    [InlineData("contact-at-expiry", "8B2C9A9FF09189B018620429DF45B68C39AE256B16428EF76C16E608315B0727")]
    [InlineData("expiry-before-contact", "3EB3B3D3933852D3791359D2A5F9322CB53E61B9E3C6FDCB6F3E419E6921B452")]
    [InlineData("acceleration", "D91125F9D76A383A5C7B6EC59E969DBDED16C2CF7DFF0FA9F9E596314F4F3D4D")]
    [InlineData("quantized-down", "A6BAF790C304A30CFF360FAB1B67A60E6246687D57A2C2B6FA07AFE96117413B")]
    [InlineData("quantized-up", "F6F17C0D8DED2CF147ABAB91C33CFA7F7F8E9664CD7B71A7BC0CE3E105B28EB8")]
    public void Scenario_hashes_replay_from_live_flight_snapshots(string name, string hash)
    {
        var scenario = Case(name);
        var session = CombatAdmission.Compile(scenario.Input.Scenario(Shared.Data)).Value!;
        var sim = new Simulation(session.Simulation);
        sim.AdvanceTo(1000000);
        var snapshot = sim.Capture();
        var initial = sim.StateHash();
        var finish = scenario.ObserveAtUs[^1];
        sim.AdvanceTo(finish);
        Assert.True(hash == sim.StateHash(), name + ": " + sim.StateHash());
        var events = sim.DrainEvents();
        sim.Restore(snapshot);
        Assert.Equal(initial, sim.StateHash());
        sim.AdvanceTo(finish);
        Assert.Equal(hash, sim.StateHash());
        Assert.Equal(events, sim.DrainEvents());
        var fork = new Simulation(session.Simulation);
        fork.Restore(snapshot);
        fork.AdvanceTo(finish);
        Assert.Equal(hash, fork.StateHash());
    }

    [Fact]
    public void Final_interval_contacts_before_expiry_and_one_meter_farther_expires_without_damage()
    {
        var hit = CombatCaseRunner.Run(Case("contact-at-expiry"));
        var expired = CombatCaseRunner.Run(Case("expiry-before-contact"));
        Assert.Equal(900, hit["2000000/ships/zeta/hull"]);
        Assert.Equal(1000, expired["2000000/ships/zeta/hull"]);
        Assert.Equal(1, hit["2000000/events/MissileImpacted"]);
        Assert.Equal(0, hit["2000000/events/MissileExpired"]);
        Assert.Equal(0, expired["2000000/events/MissileImpacted"]);
        Assert.Equal(1, expired["2000000/events/MissileExpired"]);
        var inside = Case("contact-at-expiry");
        var ships = inside.Input.Ships.Select(s => s.Id == "zeta" ? s with
            { Position = new(50, 0, 0) } : s).ToArray();
        var immediate = CombatCaseRunner.Run(inside with { Input = inside.Input with { Ships = ships } });
        Assert.Equal(900, immediate["0/ships/zeta/hull"]);
        ships = ships.Select(s => s.Id == "zeta" ? s with { Position = Vec3.Zero } : s).ToArray();
        var coincident = CombatCaseRunner.Run(inside with { Input = inside.Input with { Ships = ships } });
        Assert.Equal(900, coincident["0/ships/zeta/hull"]);
        Assert.Equal(1, coincident["0/events/MissileImpacted"]);
        Assert.Equal(0, coincident["0/events/ActivationFailed"]);
    }

    [Fact]
    public void Fitted_small_large_fast_slow_cases_exercise_both_explosion_limits_and_direct_exponent()
    {
        double Factor(string name) => CombatCaseRunner.Run(Case(name), Shared.Data)
            .Last(p => p.Key.EndsWith("/missile/factor", StringComparison.Ordinal)).Value;
        var smallSlow = Factor("small-slow");
        var smallFast = Factor("small-fast");
        Assert.InRange(smallSlow, 0.01, 0.1);
        Assert.InRange(smallFast, 0.001, smallSlow - 0.001);
        Assert.Equal(1, Factor("large-slow"));
        Assert.InRange(Factor("large-fast"), smallSlow, 0.99);
        var p = Case("small-fast").Input.Ships[0].Modules[0].Missile!;
        Assert.NotEqual(smallFast, MissileMath.Application(p with { ReductionFactor = 0.5 }, 25, 456.25));
    }

    [Theory]
    [InlineData("small-slow")]
    [InlineData("light-expiry")]
    public void Genuine_Pyfa_range_capture_uses_same_final_Dogma_charge_and_ship_parameters(string name)
    {
        var scenario = Case(name);
        using var raw = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root,
            "cases/ref/formula/missile-raw", scenario.Id + ".json")));
        var capture = raw.RootElement.GetProperty("rangeCapture");
        var parsed = Eft.Parse(Shared.Data, capture.GetProperty("eft").GetString()!, SkillProfile.AllFive);
        var fit = FitCompiler.Compile(Shared.Data, parsed.Fit!);
        var values = fit.Evaluate().Items;
        var charge = values["high:0/charge"];
        var p = scenario.Input.Ships[0].Modules[0].Missile!;
        Assert.Equal(charge[37], p.MaxVelocity, 9); Assert.Equal(charge[281] / 1000, p.FlightSeconds, 9);
        Assert.Equal(charge[4], p.Mass, 9); Assert.Equal(charge[70], p.Agility, 9);
        Assert.Equal(charge[654], p.ExplosionRadius, 9); Assert.Equal(charge[653], p.ExplosionVelocity, 9);
        Assert.Equal(charge[1353], p.ReductionFactor, 9); Assert.Equal(values["ship"][162], p.LaunchRadius, 9);
        var expected = capture.GetProperty("tuple");
        var range = MissileMath.MaxRange(p);
        Assert.Equal(expected[0].GetDouble(), range.Lower, 8);
        Assert.Equal(expected[1].GetDouble(), range.Higher, 8);
        Assert.Equal(expected[2].GetDouble(), range.HigherChance, 12);
    }

    [Fact]
    public void Explosion_damage_passes_through_existing_resistance_and_defense_layer_settlement()
    {
        var scenario = Case("contact-at-expiry");
        var ships = scenario.Input.Ships.Select(s => s.Id == "zeta" ? s with
        {
            Shield = new(20, 20, new(0.5, 0.5, 0.5, 0.5)),
            Armor = new(20, 20, new(0.5, 0.5, 0.5, 0.5)),
            Hull = new(1000, 1000, new(0.5, 0.5, 0.5, 0.5)),
        } : s).ToArray();
        var output = CombatCaseRunner.Run(scenario with { Input = scenario.Input with { Ships = ships } });
        Assert.Equal(0, output["2000000/ships/zeta/shield"]);
        Assert.Equal(0, output["2000000/ships/zeta/armor"]);
        Assert.Equal(990, output["2000000/ships/zeta/hull"]);
    }

    [Fact]
    public void Independent_case_references_fail_when_flight_application_or_seed_changes()
    {
        var scenario = Case("small-fast");
        var judge = new Comparer(Shared.Data, CaseFiles.ReadTolerance(Root), []);
        var reference = CaseFiles.ReadReference(Root, "formula", scenario.Id)!;
        var p = scenario.Input.Ships[0].Modules[0].Missile!;
        foreach (var changed in new[] { p with { MaxVelocity = p.MaxVelocity * 0.5 },
            p with { ExplosionRadius = p.ExplosionRadius * 2 }, p with { ReductionFactor = 0.5 },
            p with { ExplosionVelocity = p.ExplosionVelocity * 0.5 } })
        {
            var ships = scenario.Input.Ships.Select(s => s with
            { Modules = s.Modules.Select(m => m with { Missile = changed }).ToArray() }).ToArray();
            var output = CombatCaseRunner.Run(scenario with { Input = scenario.Input with { Ships = ships } },
                Shared.Data);
            Assert.NotEmpty(judge.JudgeStats(output, [reference]).Mismatches);
        }
        var reseeded = scenario with { Input = scenario.Input with { Seed = scenario.Input.Seed + 1 } };
        Assert.NotEmpty(judge.JudgeStats(CombatCaseRunner.Run(reseeded, Shared.Data), [reference]).Mismatches);
    }

    [Fact]
    public void Multiple_in_flight_entities_recycle_and_replay_with_zero_steady_state_allocations()
    {
        var scenario = Case("expiry-before-contact");
        var ships = scenario.Input.Ships.Select(s => s with
        {
            Modules = s.Modules.Select(m => m with { CycleUs = 500000, Ammo = 2000, ReloadCapacity = 2000 }).ToArray(),
        }).ToArray();
        var session = CombatAdmission.Compile((scenario with { Input = scenario.Input with { Ships = ships } })
            .Input.Scenario()).Value!;
        var sim = new Simulation(session.Simulation);
        var api = sim.Api<MissileApi>(EveModules.Id(EveModule.Missiles));
        var weapon = session.Definition.Module(0);
        sim.AdvanceTo(1000000);
        Assert.Equal(3, api.Read(weapon).Flying);
        var snapshot = sim.Capture();
        sim.AdvanceTo(20000000); // warm tables, queue, command buffers and all event branches
        // Background GC can report positive deltas even for an empty interval (dotnet/runtime #134724).
        // Isolate this process-wide region; failure to enter/retain it is a test failure, never a skipped sample.
        Assert.True(GC.TryStartNoGCRegion(16 * 1024 * 1024));
        long allocated, after;
        try
        {
            allocated = GC.GetAllocatedBytesForCurrentThread();
            sim.AdvanceTo(100000000);
            after = GC.GetAllocatedBytesForCurrentThread();
        }
        finally { GC.EndNoGCRegion(); }
        Assert.Equal(allocated, after);
        Assert.Equal(197, api.Read(weapon).Expiries);
        Assert.Equal(0, api.Read(weapon).Impacts);
        var hash = sim.StateHash();
        sim.Restore(snapshot);
        sim.AdvanceTo(100000000);
        Assert.Equal(hash, sim.StateHash());
    }

    [Fact]
    public void No_gc_region_keeps_real_allocations_visible()
    {
        Assert.True(GC.TryStartNoGCRegion(16 * 1024 * 1024));
        long delta;
        try
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var value = new byte[37];
            delta = GC.GetAllocatedBytesForCurrentThread() - before;
            GC.KeepAlive(value);
        }
        finally { GC.EndNoGCRegion(); }
        Assert.Equal(64, delta);
    }

    [Fact]
    public void Admission_and_wire_reject_invalid_missile_parameters_and_older_schema_launches()
    {
        var scenario = Case("contact-at-expiry");
        foreach (var p in new MissileParameters?[] { null,
            new(1000, 2, 1000000, 0, 100, 100, 1), new(1000, 2, 1000000, 1, 0, 100, 1),
            new(1000, double.NaN, 1000000, 1, 100, 100, 1), new(1000, 2, 1000000, 1, 100, 100, 0) })
        {
            var ships = scenario.Input.Scenario().Ships.Select(s => s with
            { Modules = s.Modules.Select(m => m with { Missile = p }).ToArray() }).ToArray();
            Assert.Equal(CombatAdmissionError.Value, CombatAdmission.Compile(new(17, ships)).Error);
        }
        var json = JsonSerializer.Serialize(scenario with { SchemaVersion = 1 }, CombatCase.JsonOptions);
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, scenario.Id + ".json");
        try
        {
            File.WriteAllText(file, json);
            Assert.Throws<InvalidDataException>(() => CombatCase.Read(file));
        }
        finally { File.Delete(file); Directory.Delete(directory); }
    }
}

[CollectionDefinition(DisableParallelization = true)]
public sealed class MissileAllocationCollection;
