using System.Text.Json;
using NEngine.Check;
using NEngine.Host;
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
    public void Event_statistics_are_limited_to_the_schema_v1_event_set()
    {
        var scenario = CombatCase.Read(Path.Combine(Root, "cases/combat/combat-exchange.json"));
        var stats = CombatCaseRunner.Run(scenario);
        var eventNames = new[]
        {
            "Activated", "ActivationFailed", "AmmunitionConsumed", "WeaponSampled", "TurretResolved",
            "ReloadStarted", "ReloadCompleted", "RepairScheduled", "RepairApplied", "RepairCancelled",
            "DamageRequested", "DamageAdjusted", "LayeredDamageResolved",
        };
        foreach (var time in scenario.ObserveAtUs)
        {
            var prefix = time.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/events/";
            Assert.Equal(eventNames.Order(StringComparer.Ordinal), stats.Keys
                .Where(key => key.StartsWith(prefix, StringComparison.Ordinal)).Select(key => key[prefix.Length..])
                .Order(StringComparer.Ordinal));
        }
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

    [Fact]
    public void Missing_zero_observation_and_missing_reference_observation_both_fail()
    {
        const string key = "0/events/RepairApplied";
        var reference = new Reference("legacy", [], new() { [key] = 0 }, []);
        Assert.Single(Judge.JudgeStats(new Dictionary<string, double>(), [reference]).Mismatches);
        Assert.Single(Judge.JudgeStats(new Dictionary<string, double> { [key] = 0 },
            [reference with { Stats = [] }]).Mismatches);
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
