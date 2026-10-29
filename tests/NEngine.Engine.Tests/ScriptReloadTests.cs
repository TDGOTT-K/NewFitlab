using System.Text.Json.Nodes; using NEngine.Host.CombatReplay; using NEngine.Scripting; using Xunit;
namespace NEngine.Engine.Tests;
public sealed partial class ScenarioScriptTests {
    [Fact] public void Reload_ammunition_slot_deduplicates_without_replacing_success_or_other_slots() {
        var data=JsonNode.Parse(File.ReadAllText(Path.Combine(ScenarioStdioClient.Root,
            "tests/fixtures/script-reload-arbitration.json")))!;
        foreach(var row in data["samples"]!.AsArray()) {
            var snapshot=data["snapshot"]!.DeepClone(); var ship=snapshot["ships"]![0]!;
            if(row!["state"] is not null) ship["state"]=row["state"]!.DeepClone();
            if(row["reloading"] is not null) ship["modules"]!["H1"]!["reload"]=new JsonObject { ["chargeTypeId"]=185 };
            using var script=new ScenarioScript(Node(Bundle("module.exports.loop=()=>{const s=Game.ships.A;"
                +row["source"]!.GetValue<string>()+"};")).ToJsonString(),17,0.01);
            var output=JsonNode.Parse(script.Tick(snapshot.ToJsonString()).Serialized!)!;
            Assert.Null(output["fault"]); Same(row["commands"],output["commands"]);
            Same(row["returns"],JsonNode.Parse(output["memory"]!.GetValue<string>())!["r"]);
        } }
    [Fact] public async Task Script_reload_matches_public_commands_preserves_timer_and_verifies_retained_export() {
        const string source="module.exports.loop=()=>{const s=Game.ships.Alpha;"
            +"if(Game.time<=10){s.reload('H1',185);s.reload('H1',185);Memory.r=s.reload('H1',186);}"
            +"if(Game.time===11)s.activate('H1','b');};";
        var input=Input(source,18) with { Setup=Input().Setup+"setup.lock('a','b');"
            +"setup.setSupplies('a',{'high:0':{loaded:3,reserve:7}});" };
        var script=CombatReplaySession.Open(Shared.Data,input);
        var manual=CombatReplaySession.Open(Shared.Data,input with {
            Scripts=new Dictionary<string,IReadOnlyDictionary<string,string>> {
                ["red"]=Bundle("module.exports.loop=()=>{};") },
            Commands=[
            new(1,"red",new("a","reload","high:0",ChargeTypeId:185)),
            new(12,"red",new("a","activate","high:0","b"))] });
        try {
            var actual=script.Step("script",0,18,30000); var expected=manual.Step("public",0,18,30000);
            Assert.Equal(expected.Frames.Select(f=>f.Hash),actual.Frames.Select(f=>f.Hash));
            Assert.Equal(expected.Records.SelectMany(r=>r.Commands).Select(c=>c.Command),
                actual.Records.SelectMany(r=>r.Commands).Select(c=>c.Command));
            var events=actual.Frames.SelectMany(f=>f.Events).ToArray();
            Assert.Equal(1,Assert.Single(events,e=>e.Kind=="reloadStarted").TimeUs);
            Assert.Equal(10000001,Assert.Single(events,e=>e.Kind=="reloadCompleted").TimeUs);
            Assert.All(actual.Frames.Take(10),f=>Assert.Equal(10000001,f.Entities[0].Modules[0].Reload!.EndUs));
            Assert.Equal(10,actual.Frames[10].Entities[0].Modules[0].Charges);
            Assert.Contains(events,e=>e.Kind=="turretShot" && e.TimeUs>=11000001);
            var observed=Node(script.Observe("red")); Assert.Equal(-100,
                JsonNode.Parse(observed["memory"]!.GetValue<string>())!["r"]!.GetValue<int>());
            Assert.True(observed["observation"]!["ships"]![0]!["modules"]!["H1"]!["canReload"]!.GetValue<bool>());
            var path=Path.Combine(Path.GetTempPath(),"newfitlab-940-"+Guid.NewGuid()+".nfreplay.jsonl.gz");
            script.Export(path); Assert.True(ReplayVerifier.Verify(Shared.Data,path).Valid);
            TestContext.Current.TestOutputHelper!.WriteLine("Retained replay: "+path);
        } finally { await script.CloseAsync(); await manual.CloseAsync(); } }
    [Fact] public async Task Public_reload_keeps_rules_rejections_and_active_firing_resumption() {
        var input=Input(duration:30) with { Scripts=null,Setup=Input().Setup+"setup.lock('a','b');"
            +"setup.setSupplies('a',{'high:0':{loaded:3,reserve:7}});"
            +"setup.setModuleState('a','high:0','active');setup.setModuleTarget('a','high:0','b');" };
        var probe=CombatReplaySession.Open(Shared.Data,input);
        var cycle=probe.InitialFrame.Entities[0].Modules[0].CycleUs!.Value; await probe.CloseAsync();
        ScenarioCommand Reload(long at,int? charge=185) => new((int)((at-1)/1000000+1),"red",
            new("a","reload","high:0",TimeUs:at,ChargeTypeId:charge));
        var session=CombatReplaySession.Open(Shared.Data,input with { Commands=[Reload(1),Reload(2,null),
            Reload(3,186),Reload(cycle),Reload(cycle+1),Reload(2*cycle+10000000)] });
        try {
            var events=session.Step("active",0,30,30000).Frames.SelectMany(f=>f.Events).ToArray();
            Assert.Equal(cycle,Assert.Single(events,e=>e.Kind=="reloadStarted").TimeUs);
            Assert.Equal(cycle+10000000,Assert.Single(events,e=>e.Kind=="reloadCompleted").TimeUs);
            foreach(var reason in new[]{"CYCLE_IN_PROGRESS","INVALID_ARGS","UNSUPPORTED_MECHANISM",
                "RELOAD_IN_PROGRESS","NO_RESERVE_AMMO"}) Assert.Contains(events,e=>e.Kind=="commandRejected"
                    && Equals(reason,e.Details["reason"]));
            Assert.Contains(events,e=>e.Kind=="turretShot" && e.TimeUs==cycle+10000000);
        } finally { await session.CloseAsync(); }
        var full=CombatReplaySession.Open(Shared.Data,Input(duration:1) with { Scripts=null,
            Commands=[new(1,"red",new("a","reload","high:0",ChargeTypeId:185))] });
        try { Assert.Contains(full.Step("full",0).Frames[0].Events,e=>e.Kind=="commandRejected"
            && Equals("MAGAZINE_FULL",e.Details["reason"])); } finally { await full.CloseAsync(); } }
    [Fact] public void Reload_schema_and_legacy_payload_keep_their_additive_contract() {
        var schema=NEngine.Mcp.McpToolCatalog.List().Single(t=>t!["name"]!.GetValue<string>()=="scenario.apply")!
            ["inputSchema"]!["properties"]!["commands"]!["items"]!["properties"]!["chargeTypeId"]!;
        Assert.Contains("CURRENT admitted charge",schema["description"]!.GetValue<string>());
        Assert.Null(Node(new ReplayCommand("a","deactivate","high:0"))["chargeTypeId"]);
    }
}
