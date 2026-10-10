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

[Collection<MotionAllocationCollection>]
public sealed class MissileCombatTests
{
    private static string Root => Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
    private static CombatCase Case(string name) =>
        CombatCase.Read(Path.Combine(Root, "cases/combat/combat-missile-" + name + ".json"));

    [Theory]
    [InlineData("small-slow", "1C4B0B0A7098656FC4D36992C636EE45AC05B1214146C74A040445E9B2AFCF49")]
    [InlineData("small-fast", "B0A6EF4B9A524CF05E2BDD5F79B6D4313E9917340F183F463BF7DBD7E232FDE7")]
    [InlineData("large-slow", "EC38072B2C7F8025681DA9F7D7217F86BA3B6E0CA101F62B2F493453974AA2D9")]
    [InlineData("large-fast", "C95B30DDF2409D628CE21E7A77F35165AA8AB4D63B1E4460CDF3F9C702EBEC62")]
    [InlineData("light-expiry", "6E6831DAA179DF4829205566620E5200A00D977DE85B2E37B4EED29FE3851440")]
    [InlineData("contact-at-expiry", "BEC6E055FDA9C84AFD16950036CBEEB8357F96D57BED53DC208045C46E72A360")]
    [InlineData("expiry-before-contact", "94CA8DA9B8AFDFAE5ABF3A362B6726CB31A009C2AFE3807C857AFFAD226FC2C0")]
    [InlineData("acceleration", "ECEC38B5D67120E130666906C16A3A4B824A73AE5C0DB7EBEBB40E57A066E759")]
    [InlineData("quantized-down", "759A986C37A3BA240B3A0FBAB9BA27961FDB9665A120A61EADF97B9B08638642")]
    [InlineData("quantized-up", "267C0334A2A379551BEEED20C5049424A3531CE42F9E0A4237F61898DED5319B")]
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
        long allocated;
        using (var allocation = new AllocationMeasurement())
        {
            sim.AdvanceTo(100000000);
            allocated = allocation.AllocatedBytes;
        }
        Assert.Equal(0, allocated);
        Assert.Equal(197, api.Read(weapon).Expiries);
        Assert.Equal(0, api.Read(weapon).Impacts);
        var hash = sim.StateHash();
        sim.Restore(snapshot);
        sim.AdvanceTo(100000000);
        Assert.Equal(hash, sim.StateHash());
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
