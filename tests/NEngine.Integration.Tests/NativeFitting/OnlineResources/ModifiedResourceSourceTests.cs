using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.OnlineResources;

public sealed class ModifiedResourceSourceTests
{
    [Fact]
    public void ResourceSourceUsesOrdinaryModificationAndMatchesEntirePublicFrozenGraph()
    {
        var files = new StaticDataFixture();
        var input = new InstanceFixture();
        var bytes = input.Request("rifter-example-skills");
        var request = JsonNode.Parse(bytes)!.AsObject();
        var type = request["items"]![0]!["typeId"]!.GetValue<int>();
        // Change all copies of the same record; seal and re-admit instead of mutating admitted objects.
        foreach (var path in files.Content.Keys.Where(p => p.EndsWith("/typeDogma.jsonl",
            StringComparison.Ordinal)).ToArray())
        {
            var rows = StaticDataFixture.Lines(files.Content[path]).Select(l => JsonNode.Parse(l)!).ToArray();
            foreach (var row in rows.Where(r => r["_key"]!.GetValue<int>() == type))
                row["dogmaEffects"]!.AsArray().Add(new JsonObject
                    { ["effectID"] = 999999, ["isDefault"] = false });
            files.Content[path] = Encoding.UTF8.GetBytes(string.Join("\n", rows.Select(r => r.ToJsonString())) + "\n");
        }
        var effectsPath = StaticDataFixture.MainPath("dogmaEffects");
        var effect = EffectFixture.Effect(999999,
            [EffectFixture.Modifier("itemID", "ItemModifier", 2, 30, 50)]);
        files.Content[effectsPath] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(files.Content[effectsPath])
            + effect.ToJsonString() + "\n");
        using var fixture = new EffectFixture(files, request);
        var frozen = new EveFitting(fixture.Store, useAnalysisCache: false);
        var parsed = Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(bytes));
        var analysis = frozen.Analyze(parsed);
        Assert.Empty(analysis.Errors); Assert.True(analysis.StaticCoverageComplete);
        var compiled = frozen.Compile(parsed);
        var snapshot = compiled.ExportGraph();
        var expected = new FrozenQualification(analysis, snapshot, compiled.EvaluateBase(), null);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error);
        var plan = result.Plan!;
        Assert.Contains(plan.Expansions, e => e.SourceId == "module.gun1" && e.EffectId == 999999);
        Assert.Contains(snapshot.Graph.Modifiers, e => e.SourceId == "module.gun1" && e.EffectId == 999999);
        var roots = snapshot.EvaluationKeys;
        var compared = new List<string>();
        foreach (var batch in roots.Chunk(256))
        {
            var query = OnlineResourceEdgeTests.Query(plan, batch.Select(FrozenFitReference.Root).ToArray());
            ReferenceProjection.Edges(snapshot, query);
            ReferenceProjection.Roots(expected, query);
            OnlineResourceEdgeTests.Explain(query);
            compared.AddRange(batch);
        }
        Assert.Equal(roots, compared);
        var load = OnlineResourceEdgeTests.Query(plan, [new("module.gun1", 50), new("ship", 49)]);
        var values = load.Evaluate();
        var original = input.Plan(bytes);
        var baseline = EveOrdinaryEffectApplication.Compile(original, original.Data).Plan!;
        var before = OnlineResourceEdgeTests.Query(baseline, [new("module.gun1", 50)]).Evaluate();
        // The existing skill discount applies after addition: the modified value happens to equal raw SDE CPU.
        Assert.NotEqual(before.Results[0].ValueBits, values.Results[0].ValueBits);
        var explanation = load.ExplainInitialEvaluation();
        var read = Assert.Single(explanation.Events, e => e.Modifier?.Edge.Id == "module.gun1.cpu-load"
            && e.ReplayEvent.Kind == NEngine.Kernel.Attributes.AttributeReplayKind.Source);
        StaticDataFixture.Bits(values.Results[0].Value, read.ReplayEvent.Result);
    }
}
