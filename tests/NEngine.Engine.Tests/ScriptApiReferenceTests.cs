using System.Text.Json.Nodes;
using NEngine.Host.CombatReplay;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed partial class ScenarioScriptTests
{
    private static string Reference(string name) => File.ReadAllText(Path.Combine(
        Path.GetFullPath("../../../../..", AppContext.BaseDirectory), "docs", "script-api", name));

    [Fact]
    public async Task Declarations_match_live_owner_globals_properties_and_observation_shapes()
    {
        var contract = new ScriptApiContract(Reference("nengine.d.ts"));
        var input = Input(Reference("main.js"));
        var session = CombatReplaySession.Open(Shared.Data, input with
            { Ships = input.Ships.Select(s => s with { Fit = input.Ships[0].Fit }).ToArray(),
                Stations = [new("jita", 5_000_000, 185)] });
        try
        {
            for (var tick = 0; tick < 3; tick++)
            {
                foreach (var owner in new[] { "red", "blue" })
                {
                    var snapshot = Node(session.Observe(owner))["observation"]!;
                    var observed = ScriptApiProbe.Capture(snapshot.ToJsonString());
                    Assert.Equal(2, observed["structures"]!.AsArray().Count);
                    Assert.Contains(observed["visible"]!.AsArray(),
                        ship => ship!["members"]!["my"]!["value"]!.GetValue<bool>());
                    Assert.Contains(observed["visible"]!.AsArray(),
                        ship => !ship!["members"]!["my"]!["value"]!.GetValue<bool>());
                    Assert.Empty(contract.Compare(observed));
                }
                session.Step("tick-" + tick, session.Revision, ticks: 5);
            }
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData("readonly events: readonly ScriptEvent[];", "", "events")]
    [InlineData("readonly hp: readonly number[] | null;", "readonly hp: string;", "hp")]
    [InlineData("readonly damaged: number | null;", "readonly damaged: boolean;", "modules")]
    [InlineData("const ERR_BUSY: -4;", "const ERR_BUSY: -99;", "ERR_BUSY")]
    [InlineData("readonly x: number;", "readonly x: string;", "x")]
    [InlineData("readonly owner: string;", "readonly owner: number;", "owner")]
    [InlineData("deactivate(address:", "missingMethod(address:", "deactivate")]
    [InlineData("const FIND_STRUCTURES: 4;", "", "FIND_STRUCTURES")]
    [InlineData("resupply(quantity:", "missingMethod(quantity:", "resupply")]
    [InlineData("readonly reload: Reload | null;", "readonly reload: number;", "modules")]
    [InlineData("find(type?: ShipFindType): Ship[];", "find(a: number, b: number): Ship[];", "system")]
    public async Task Drift_gate_rejects_missing_members_wrong_types_methods_and_constant_values(
        string before, string after, string field)
    {
        var declarations = Reference("nengine.d.ts");
        Assert.Contains(before, declarations);
        var session = CombatReplaySession.Open(Shared.Data, Input() with { Scripts = null });
        try
        {
            var snapshot = Snapshot(session).ToJsonString();
            var observed = ScriptApiProbe.Capture(snapshot);
            Assert.Empty(new ScriptApiContract(declarations).Compare(observed));
            var changed = new ScriptApiContract(declarations.Replace(before, after, StringComparison.Ordinal));
            Assert.Contains(changed.Compare(observed), error => error.Contains(field, StringComparison.Ordinal));
            var addedGlobal = ScriptApiProbe.Capture(snapshot, "globalThis.newApi=()=>{};");
            Assert.Contains(new ScriptApiContract(declarations).Compare(addedGlobal),
                error => error.Contains("newApi", StringComparison.Ordinal));
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public void Declaration_reader_still_rejects_duplicate_non_methods()
    {
        var declarations = Reference("nengine.d.ts").Replace("readonly id: string;",
            "readonly id: string;\n    readonly id: string;", StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => new ScriptApiContract(declarations));
    }

    [Fact]
    public async Task Published_main_js_locks_approaches_fires_persists_and_replays()
    {
        var source = Reference("main.js");
        Assert.Contains(source.Trim(), Reference("README.md"));
        var session = CombatReplaySession.Open(Shared.Data, Input(source));
        try
        {
            var result = session.Step("example", 0, 30, 30000);
            var actions = result.Records.SelectMany(r => r.Commands).Select(c => c.Command.Action).ToArray();
            Assert.Contains("lock", actions); Assert.Contains("approach", actions);
            Assert.Contains("activate", actions);
            Assert.Contains(result.Frames.SelectMany(f => f.Events), e => e.Kind == "turretShot");
            var memory = JsonNode.Parse(Node(session.Observe("red"))["memory"]!.GetValue<string>())!;
            Assert.Equal(30, memory["ticks"]!.GetValue<int>());
            Assert.Equal("b", memory["ships"]!["Alpha"]!["target"]!.GetValue<string>());
            using var file = new ReplayTestFile(); session.Export(file.Path);
            Assert.True(ReplayVerifier.Verify(Shared.Data, file.Path).Valid);
        }
        finally { await session.CloseAsync(); }
    }
}
