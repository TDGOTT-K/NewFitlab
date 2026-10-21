using System.Text.Json;
using NEngine.Check;
using NEngine.Host;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CombatCaseTests
{
    private static string Root => Path.GetFullPath("../../../../..", AppContext.BaseDirectory);
    private static Comparer Judge => new(Shared.Data, CaseFiles.ReadTolerance(Root), []);

    [Fact]
    public void Wire_roundtrip_preserves_observations_and_rejects_unknown_fields()
    {
        var scenario = CombatCase.Read(Path.Combine(Root, "cases/combat/combat-exchange.json"));
        var json = JsonSerializer.Serialize(scenario, CombatCase.JsonOptions);
        var restored = JsonSerializer.Deserialize<CombatCase>(json, CombatCase.JsonOptions)!;
        Assert.Equal(CombatCaseRunner.Run(scenario), CombatCaseRunner.Run(restored));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CombatCase>(
            json.Insert(1, "\"futureMechanic\":true,"), CombatCase.JsonOptions));
    }

    [Fact]
    public void Every_combat_case_is_executed_and_grouped()
    {
        Assert.True(NEngine.Rules.Eve.Capabilities.CombatAvailable);
        var results = CombatCases.Run(Root, null, Judge).ToArray();
        Assert.Equal(81, results.Length);
        Assert.Equal(64, results.Select(c => c.Group).Distinct().Count());
        Assert.All(results, c => Assert.Equal("pass", c.Verdict));
        Assert.Equal(420 + 461 + 412 + 1623 + 30218,
            results.Where(c => !c.Group.StartsWith("C2", StringComparison.Ordinal)
            && !c.Group.StartsWith("C3", StringComparison.Ordinal)
            && !c.Group.StartsWith("C4", StringComparison.Ordinal)
            && !c.Group.StartsWith("C5", StringComparison.Ordinal)
            && !c.Group.StartsWith("C6", StringComparison.Ordinal)
            && !c.Group.StartsWith("C7", StringComparison.Ordinal)
            && !c.Group.StartsWith("C8", StringComparison.Ordinal)
            && !c.Group.StartsWith("C9", StringComparison.Ordinal)
            && !c.Group.StartsWith("navigation", StringComparison.Ordinal))
            .Sum(c => c.Outcome!.Agreement["legacy"].Total));
        Assert.Single(CombatCases.Run(Root, "combat-exchange", Judge));
    }

    [Fact]
    public void Stopping_cycles_changes_actual_results_and_cannot_pass()
    {
        var scenario = CombatCase.Read(Path.Combine(Root, "cases/combat/combat-exchange.json"));
        var ships = scenario.Input.Ships.Select(s => s with
        {
            Modules = s.Modules.Select(m => m with { Active = false }).ToArray(),
        }).ToArray();
        var stopped = scenario with { Input = scenario.Input with { Ships = ships } };
        var ours = CombatCaseRunner.Run(stopped);
        var outcome = Judge.JudgeStats(ours, [CaseFiles.ReadReference(Root, "legacy", scenario.Id)!]);
        Assert.NotEmpty(outcome.Mismatches);
        Assert.Equal(0, ours["12000000/events/Activated"]);
    }

    [Theory]
    [InlineData(false), InlineData(true)]
    public void Schema_twenty_one_does_not_admit_unbound_carrier_commands(bool unknownCarrier)
    {
        var carrier = CombatCase.Read(Path.Combine(Root, "cases/combat/combat-drone-carrier-deployed.json"));
        var scenario = unknownCarrier ? carrier with { Id = "combat-drone-carrier-unknown" }
            : CombatCase.Read(Path.Combine(Root, "cases/combat/combat-drone-orbit-bay.json"));
        scenario = scenario with { Input = scenario.Input with { Commands = carrier.Input.Commands } };
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, scenario.Id + ".json");
            File.WriteAllText(path, JsonSerializer.Serialize(scenario, CombatCase.JsonOptions));
            Assert.Throws<InvalidDataException>(() => CombatCase.Read(path));
        }
        finally { directory.Delete(true); }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Missing_declared_observation_and_missing_reference_observation_both_fail(double count)
    {
        const string key = "0/events/RepairApplied";
        var reference = new Reference("legacy", [], new() { [key] = count }, []);
        var ours = new Dictionary<string, double> { [key] = count };
        Assert.Empty(Judge.JudgeStats(ours, [reference]).Mismatches);
        Assert.Single(Judge.JudgeStats(new Dictionary<string, double>(), [reference]).Mismatches);
        Assert.Single(Judge.JudgeStats(ours,
            [reference with { Stats = [] }]).Mismatches);
    }

    [Fact]
    public void Schema_one_projects_only_declared_kinds_even_with_future_event_codes()
    {
        var kinds = CombatEventObservations.Kinds(1);
        Assert.Equal(new[] { "Activated", "ActivationFailed", "AmmunitionConsumed", "WeaponSampled",
            "TurretResolved", "ReloadStarted", "ReloadCompleted", "RepairScheduled", "RepairApplied",
            "RepairCancelled", "DamageRequested", "DamageAdjusted", "LayeredDamageResolved" }, kinds);
        var counts = new Dictionary<string, int> { [EveEvent.Activated.ToString()] = 2 };
        var before = new SortedDictionary<string, double>(StringComparer.Ordinal);
        var after = new SortedDictionary<string, double>(StringComparer.Ordinal);
        CombatEventObservations.Project(kinds, "0/", counts, before);
        counts[((EveEvent)int.MaxValue).ToString()] = 7;
        counts["FutureEvent"] = 9;
        CombatEventObservations.Project(kinds, "0/", counts, after);
        Assert.Equal(before, after);
        Assert.Equal(0, after["0/events/RepairApplied"]);
        var scenario = CombatCase.Read(Path.Combine(Root, "cases/combat/combat-exchange.json"));
        var output = CombatCaseRunner.Run(scenario);
        Assert.Equal(scenario.ObserveAtUs.Length * kinds.Count, output.Keys.Count(k => k.Contains("/events/")));
        Assert.All(after, p => Assert.Contains(p.Key, output.Keys));
        Assert.Throws<InvalidDataException>(() => CombatCaseRunner.Run(scenario with { SchemaVersion = 18 }));
    }

    [Fact]
    public void Scenario_cannot_be_changed_without_recapturing_provenance()
    {
        const string id = "combat-exchange";
        using var reference = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(Root, "cases/ref/legacy", id + ".json")));
        var file = Path.GetTempFileName();
        try
        {
            var scenario = CombatCase.Read(Path.Combine(Root, "cases/combat", id + ".json"));
            File.WriteAllText(file, JsonSerializer.Serialize(scenario with { Partition = 1 }, CombatCase.JsonOptions));
            Assert.Throws<InvalidDataException>(() => CombatProvenance.Validate(file, Root, id, reference.RootElement));
        }
        finally { File.Delete(file); }
    }

    [Theory]
    [InlineData("combat-turret-near", 0.99, 1, 3)]
    [InlineData("combat-turret-far", 0.2, 0.22, 2)]
    [InlineData("combat-turret-transversal", 0.58, 0.6, 2)]
    public void C2_captures_wrecking_quality_misses_and_all_defense_layers(
        string id, double minimumChance, double maximumChance, int hits)
    {
        var scenario = CombatCase.Read(Path.Combine(Root, "cases/combat", id + ".json"));
        var output = CombatCaseRunner.Run(scenario, Shared.Data);
        var reference = CaseFiles.ReadReference(Root, "legacy", id)!;
        Assert.Empty(Judge.JudgeStats(output, [reference]).Mismatches);
        Assert.Equal(3, output["0/events/TurretResolved"]);
        Assert.Equal(hits, output.Where(p => p.Key.EndsWith("/hit", StringComparison.Ordinal)).Sum(p => p.Value));
        Assert.Equal(1, output["0/shots/alpha/eft-4/1/wrecking"]);
        Assert.Equal(3, output["0/shots/alpha/eft-4/1/multiplier"]);
        Assert.InRange(output["0/shots/alpha/eft-6/1/multiplier"], 0.5, 1.5);
        Assert.InRange(output["0/shots/alpha/eft-4/1/chance"], minimumChance, maximumChance);
        Assert.Equal(0, output["0/ships/zeta/shield"]);
        Assert.Equal(0, output["0/ships/zeta/armor"]);
        Assert.InRange(output["0/ships/zeta/hull"], 1, scenario.Input.Ships[1].Hull.Hitpoints - 1);
        var changed = scenario with { Input = scenario.Input with { Seed = scenario.Input.Seed + 1 } };
        Assert.NotEmpty(Judge.JudgeStats(CombatCaseRunner.Run(changed, Shared.Data), [reference]).Mismatches);
        var ships = scenario.Input.Ships.Select(s => s with
        {
            Modules = s.Modules.Select(m => m with { Damage = m.Damage * 0.5 }).ToArray(),
        }).ToArray();
        changed = scenario with { Input = scenario.Input with { Ships = ships } };
        Assert.NotEmpty(Judge.JudgeStats(CombatCaseRunner.Run(changed, Shared.Data), [reference]).Mismatches);
    }

    [Theory]
    [InlineData("combat-turret-far")]
    [InlineData("combat-turret-transversal")]
    public void C2_rejects_changed_range_or_tracking_application(string id)
    {
        var scenario = CombatCase.Read(Path.Combine(Root, "cases/combat", id + ".json"));
        var ships = scenario.Input.Ships.Select(s => s with
        {
            Modules = s.Modules.Select(m => m with
            {
                Tracking = m.Tracking * 0.5, Falloff = m.Falloff * 0.5,
            }).ToArray(),
        }).ToArray();
        var changed = scenario with { Input = scenario.Input with { Ships = ships } };
        var outcome = Judge.JudgeStats(CombatCaseRunner.Run(changed, Shared.Data),
            [CaseFiles.ReadReference(Root, "legacy", id)!]);
        Assert.Contains(outcome.Mismatches, m => m.Detail.Contains("/chance", StringComparison.Ordinal));
    }
}
