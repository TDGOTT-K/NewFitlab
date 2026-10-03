using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace NEngine.Integration.Tests.Combat;

public sealed class CombatRecordTests
{
    private const string Fixture = "rifter-duel-close";

    [Theory]
    [InlineData("empty")]
    [InlineData("truncated")]
    [InlineData("boundary-time")]
    [InlineData("event-prefix")]
    [InlineData("ship-coverage")]
    [InlineData("module-coverage")]
    [InlineData("event-time")]
    public void Incomplete_captures_cannot_choose_their_own_acceptance_scope(string mutation)
    {
        var json = Original();
        var boundaries = json["boundaries"]!.AsArray();
        switch (mutation)
        {
            case "empty": json["boundaries"] = new JsonArray(); json["events"] = new JsonArray(); break;
            case "truncated":
                boundaries.RemoveAt(boundaries.Count - 1);
                var count = boundaries.Last()!["events"]!.GetValue<int>();
                var events = json["events"]!.AsArray();
                while (events.Count > count) events.RemoveAt(events.Count - 1);
                break;
            case "boundary-time": boundaries[1]!["timeUs"] = 0; break;
            case "event-prefix": boundaries[0]!["events"] = 0; break;
            case "ship-coverage": boundaries[0]!["ships"]!.AsArray().RemoveAt(0); break;
            case "module-coverage": boundaries[0]!["modules"]!.AsArray().RemoveAt(0); break;
            case "event-time": json["events"]![0]!["timeUs"] = -1; break;
            default: throw new ArgumentOutOfRangeException(nameof(mutation));
        }
        Assert.Throws<InvalidDataException>(() => CombatRecord.Parse(Fixture, json.ToJsonString()));
    }

    [Theory]
    [InlineData("missing-scalar")]
    [InlineData("missing-nullable")]
    [InlineData("unknown-field")]
    [InlineData("null-array")]
    public void Recorded_fields_cannot_be_defaulted_or_silently_ignored(string mutation)
    {
        var json = Original();
        switch (mutation)
        {
            case "missing-scalar": json["boundaries"]![0]!["ships"]![0]!.AsObject().Remove("shield"); break;
            case "missing-nullable": json["events"]![0]!.AsObject().Remove("cause"); break;
            case "unknown-field": json["extra"] = 1; break;
            case "null-array": json["boundaries"] = null; break;
            default: throw new ArgumentOutOfRangeException(nameof(mutation));
        }
        Assert.Throws<JsonException>(() => CombatRecord.Parse(Fixture, json.ToJsonString()));
    }

    [Fact]
    public void Misspelled_captured_mechanisms_are_not_reinterpreted_as_repairs()
    {
        var json = Original();
        json["input"]!["ships"]![0]!["modules"]![0]!["kind"] = "unknown";
        var record = CombatRecord.Parse(Fixture, json.ToJsonString());
        Assert.Throws<InvalidDataException>(() => record.Scenario());
    }

    private static JsonObject Original() => JsonNode.Parse(File.ReadAllText(Path.Combine(
        Boundary.BoundaryFiles.Root(), "tests", "fixtures", "combat", Fixture + ".combat.json")))!.AsObject();
}
