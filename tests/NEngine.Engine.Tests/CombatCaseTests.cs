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
        var results = CombatCases.Run(Root, null, Judge).ToArray();
        Assert.Equal(3, results.Length);
        Assert.Equal(3, results.Select(c => c.Group).Distinct().Count());
        Assert.All(results, c => Assert.Equal("pass", c.Verdict));
        Assert.Equal(420, results.Sum(c => c.Outcome!.Agreement["legacy"].Total));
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
        Assert.Throws<InvalidDataException>(() => CombatCaseRunner.Run(scenario with { SchemaVersion = 2 }));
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
}
