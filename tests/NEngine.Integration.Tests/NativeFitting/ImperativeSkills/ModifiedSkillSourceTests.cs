using System.Text;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.OnlineResources;
using NEngine.Integration.Tests.NativeFitting.Reference;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.ImperativeSkills;

public sealed class ModifiedSkillSourceTests
{
    [Theory]
    [InlineData(1)] [InlineData(3)] [InlineData(5)]
    public void SkillDamageReadsModified292AndMatchesWholeFrozenGraphWithoutRescaling(int level)
    {
        var input = new InstanceFixture();
        var files = new StaticDataFixture();
        var request = JsonNode.Parse(input.Request("caracal-heavy-example-skills"))!.AsObject();
        request["skills"]!["3324"] = level;
        foreach (var path in files.Content.Keys.Where(p => p.EndsWith("/typeDogma.jsonl",
            StringComparison.Ordinal)).ToArray())
        {
            var rows = StaticDataFixture.Lines(files.Content[path]).Select(l => JsonNode.Parse(l)!).ToArray();
            foreach (var row in rows.Where(r => r["_key"]!.GetValue<int>() == 3324))
                row["dogmaEffects"]!.AsArray().Add(new JsonObject
                    { ["effectID"] = 999999, ["isDefault"] = false });
            files.Content[path] = Encoding.UTF8.GetBytes(string.Join("\n", rows.Select(r => r.ToJsonString())) + "\n");
        }
        var pathEffects = StaticDataFixture.MainPath("dogmaEffects");
        var effect = EffectFixture.Effect(999999,
            [EffectFixture.Modifier("itemID", "ItemModifier", 2, 280, 292)]);
        files.Content[pathEffects] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(files.Content[pathEffects])
            + effect.ToJsonString() + "\n");
        using var fixture = new EffectFixture(files, request);
        var frozen = new EveFitting(fixture.Store, useAnalysisCache: false);
        var parsed = Wire.Parse<EveFitRequest>(request.ToJsonString());
        var analysis = frozen.Analyze(parsed);
        Assert.Empty(analysis.Errors); Assert.True(analysis.StaticCoverageComplete);
        var compiled = frozen.Compile(parsed);
        var snapshot = compiled.ExportGraph();
        var expected = new FrozenQualification(analysis, snapshot, compiled.EvaluateBase(), null);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error);
        var plan = result.Plan!;
        Assert.Contains(plan.Expansions, e => e.SourceId == "skill.3324" && e.EffectId == 999999);
        var compared = new List<string>();
        foreach (var batch in snapshot.EvaluationKeys.Chunk(256))
        {
            var query = OnlineResourceEdgeTests.Query(plan, batch.Select(FrozenFitReference.Root).ToArray());
            ReferenceProjection.Edges(snapshot, query); ReferenceProjection.Roots(expected, query);
            OnlineResourceEdgeTests.Explain(query); compared.AddRange(batch);
        }
        Assert.Equal(snapshot.EvaluationKeys, compared);
        var damage = OnlineResourceEdgeTests.Query(plan,
            [new("skill.3324", 292), new("charge.launcher1", 117)]);
        var actual = damage.Evaluate();
        ReferenceProjection.Roots(expected, damage);
        var original = input.Plan(InstanceFixture.Bytes(request));
        var baseline = EveOrdinaryEffectApplication.Compile(original, original.Data).Plan!;
        var before = OnlineResourceEdgeTests.Query(baseline, damage.Queries.ToArray()).Evaluate();
        Assert.NotEqual(before.Results[0].ValueBits, actual.Results[0].ValueBits);
        var explanation = damage.ExplainInitialEvaluation();
        var sourceReads = explanation.Events.Where(e => e.Modifier?.Edge.SourceId == "skill.3324"
            && e.Modifier.Edge.EffectId is 660 or 661 or 662 or 668
            && e.ReplayEvent.Kind == AttributeReplayKind.Source).ToArray();
        Assert.NotEmpty(sourceReads);
        Assert.All(sourceReads, e => StaticDataFixture.Bits(actual.Results[0].Value, e.ReplayEvent.Result));
    }
}
