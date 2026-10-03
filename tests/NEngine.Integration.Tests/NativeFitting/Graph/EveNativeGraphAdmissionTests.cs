using System.Collections;
using System.Text.Json.Nodes;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Graph;

public sealed class EveNativeGraphAdmissionTests
{
    [Theory]
    [InlineData("rifter-example-skills", false)]
    [InlineData("rifter-all-skills", false)]
    [InlineData("caracal-heavy-example-skills", true)]
    [InlineData("caracal-heavy-all-skills", true)]
    public void RealPlansUseIndependentFrozenSelectionAndOrderedNumericRoots(string name, bool missile)
    {
        var instanceFixture = new InstanceFixture();
        var request = JsonNode.Parse(instanceFixture.Request(name))!.AsObject();
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        EveNativeEffectSelection[] selections = missile
            ? [new("ship", 1024), new("ship", 5131)]
            : [new("module.gyro1", 89), new("module.gyro1", 92)];
        StaticAttributeQuery[] roots = missile
            ? [new("pilot", 192), new("charge.launcher1", 37), new("module.launcher1", 51)]
            : [new("pilot", 192), new("module.gun1", 51), new("module.gun1", 64)];
        foreach (var selected in new[] { Array.Empty<EveNativeEffectSelection>(), selections[..1], selections,
            selections.Reverse().ToArray() })
        {
            var query = NativeGraphFixture.Query(fixture, selected, roots);
            NativeGraphFixture.Compare(fixture, query);
            Assert.Same(fixture.Plan, query.InstancePlan);
            Assert.Equal(fixture.Plan.Binding, query.Binding);
            Assert.Equal(fixture.Plan.SubsetSha256, query.SubsetSha256);
            Assert.Equal(fixture.Plan.SourceManifestSha256, query.SourceManifestSha256);
            Assert.Equal(fixture.Plan.InputSha256, query.InputSha256);
            Assert.Equal(EveFitPendingStatus.Pending, query.InstancePlan.Effects);
            foreach (var expansion in query.Expansions)
            {
                var effect = fixture.Data.Effects.Single(e => e.Record.Id == expansion.EffectId);
                Assert.Same(effect.Record, expansion.EffectSource);
                Assert.Equal(query.InputSha256, expansion.InputSha256);
            }
            var reordered = NativeGraphFixture.Query(fixture, selected, roots.Reverse().ToArray());
            NativeGraphFixture.Compare(fixture, reordered);
            Assert.Equal(query.GraphSha256, reordered.GraphSha256);
            Assert.Equal(roots.Reverse(), reordered.Queries);
        }
        var forward = NativeGraphFixture.Query(fixture, selections, roots);
        var backward = NativeGraphFixture.Query(fixture, selections.Reverse().ToArray(), roots);
        Assert.NotEqual(forward.SelectionSha256, backward.SelectionSha256);
        Assert.NotEqual(forward.GraphSha256, backward.GraphSha256);
        // Frozen 1024 is a direct owner selector; these exact real declarations emit no mounted diagnostics.
        Assert.Empty(forward.SemanticBindings);
        Assert.Equal(forward.GraphSha256, NativeGraphFixture.Query(fixture, selections, roots).GraphSha256);
        var reorderedItems = request.DeepClone().AsObject();
        var items = reorderedItems["items"]!.AsArray();
        var reorderedNodes = items.Select(i => i!.DeepClone()).Reverse().ToArray();
        reorderedItems["items"] = new JsonArray(reorderedNodes);
        using var other = new EffectFixture(new StaticDataFixture(), reorderedItems);
        var otherQuery = NativeGraphFixture.Query(other, selections, roots);
        NativeGraphFixture.Compare(other, otherQuery);
        Assert.NotEqual(forward.InputSha256, otherQuery.InputSha256);
        Assert.NotEqual(forward.GraphSha256, otherQuery.GraphSha256);
    }

    [Fact]
    public void SelectionAndQueryOwnershipAndIndependentIdentityArePreserved()
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        var selections = new[] { new EveNativeEffectSelection("module.gun2", 9000) };
        var roots = new[] { new StaticAttributeQuery("ship", 37) };
        var query = NativeGraphFixture.Query(fixture, selections, roots);
        var hash = query.GraphSha256;
        selections[0] = new("bad", 1); roots[0] = new("bad", 1);
        Assert.Equal("module.gun2", query.Selections[0].SourceId);
        Assert.Equal("ship", query.Queries[0].ItemId);
        Assert.Equal(hash, query.GraphSha256);
        Assert.True(((IList)query.Selections).IsReadOnly); Assert.True(((IList)query.Queries).IsReadOnly);
        Assert.True(((IList)query.Expansions).IsReadOnly);
        Assert.Empty(typeof(AdmittedEveNativeQuery).GetConstructors());
        Assert.DoesNotContain(typeof(AdmittedEveNativeQuery).GetMethods(), m => m.Name == "CreateState");
        var independentData = fixture.Files.Admit();
        Assert.NotSame(fixture.Data, independentData);
        var independent = EveNativeGraphAdmission.Compile(fixture.Plan, independentData,
            query.Selections, query.Queries);
        Assert.True(independent.Succeeded); Assert.Equal(hash, independent.Query!.GraphSha256);
        NativeGraphFixture.Compare(fixture, query);
        var value = Assert.Single(query.Evaluate().Results);
        Assert.True(((IList)value.Modifiers).IsReadOnly);
        var source = Assert.Single(value.Modifiers);
        Assert.Equal(0, source.SelectionIndex); Assert.Equal(query.Selections[0], source.Selection);
        Assert.Same(query.Expansions[0].EffectSource, source.EffectSource);
        Assert.Same(query.Expansions[0].Edges[0], source.Edge);
        Assert.Same(fixture.Plan.Instances.Single(i => i.Id == "ship"), value.Item);
        Assert.Same(fixture.Plan.Definitions.Single(d => d.Record.Id == 37), value.Definition);
        Assert.Equal("typeDogma:10:37", value.Origin);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SignedZeroValuesRemainDistinctFromAbsentValuesAndBindGraphIdentity(bool negative)
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.SetAttributes(files, 30, (281, negative ? -0.0 : 0.0));
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var query = NativeGraphFixture.Query(fixture, roots: [new("charge.gun2", 281), new("ship", 547)]);
        NativeGraphFixture.Compare(fixture, query);
        var values = query.Evaluate().Results;
        Assert.Equal(negative ? long.MinValue : 0L, values[0].ValueBits);
        Assert.Equal(StaticQueryStatus.Success, values[0].Status);
        Assert.Null(values[1].ValueBits); Assert.Equal(StaticQueryStatus.MissingValue, values[1].Status);
        var otherFiles = NativeGraphFixture.Files();
        NativeGraphFixture.SetAttributes(otherFiles, 30, (281, negative ? 0.0 : -0.0));
        using var other = new EffectFixture(otherFiles, EffectFixture.Request());
        var otherQuery = NativeGraphFixture.Query(other, roots: query.Queries.ToArray());
        Assert.NotEqual(query.GraphSha256, otherQuery.GraphSha256);
        Assert.Equal(query.InputSha256, otherQuery.InputSha256);
        Assert.NotEqual(query.SubsetSha256, otherQuery.SubsetSha256);
    }

    [Fact]
    public void EmptyResolvedSelectionHasNoEdgesButRetainsExpansionAndIdentity()
    {
        var files = NativeGraphFixture.Files(modifiers: [EffectFixture.Modifier("structureID")]);
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var empty = NativeGraphFixture.Query(fixture);
        var selected = NativeGraphFixture.Query(fixture, [new("ship", 9000)]);
        Assert.Equal(EveDeclarativeEffectState.ResolvedNoTargets, Assert.Single(selected.Expansions).State);
        Assert.Empty(selected.Expansions[0].Edges);
        Assert.NotEqual(empty.GraphSha256, selected.GraphSha256);
        NativeGraphFixture.Compare(fixture, selected);
    }
}
