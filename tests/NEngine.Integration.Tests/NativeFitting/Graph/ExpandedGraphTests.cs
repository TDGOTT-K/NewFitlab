using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Graph;

public sealed class ExpandedGraphTests
{
    [Theory]
    [InlineData("rifter-example-skills", false)]
    [InlineData("caracal-heavy-example-skills", true)]
    public void Existing_expansions_are_consumed_by_identity_and_match_frozen_graph(string name, bool missile)
    {
        var original = new InstanceFixture();
        using var fixture = new EffectFixture(new StaticDataFixture(),
            JsonNode.Parse(original.Request(name))!.AsObject());
        EveNativeEffectSelection[] selections = missile ? [new("ship", 1024), new("ship", 5131)]
            : [new("module.gyro1", 89), new("module.gyro1", 92)];
        StaticAttributeQuery[] roots = missile ? [new("charge.launcher1", 37), new("module.launcher1", 51)]
            : [new("module.gun1", 51), new("module.gun1", 64)];
        var expanded = selections.Select(s =>
            EveDeclarativeEffectExpansion.Compile(fixture.Plan, fixture.Data, s.SourceId, s.EffectId).Expansion!)
            .ToArray();
        var result = EveNativeGraphAdmission.CompileExpanded(fixture.Plan, fixture.Data, expanded, roots);
        Assert.True(result.Succeeded);
        var query = result.Query!;
        for (var i = 0; i < expanded.Length; i++) Assert.Same(expanded[i], query.Expansions[i]);
        NativeGraphFixture.Compare(fixture, query);
        var explicitQuery = NativeGraphFixture.Query(fixture, selections, roots);
        Assert.Equal(explicitQuery.GraphSha256, query.GraphSha256);
        Assert.Equal(explicitQuery.SelectionSha256, query.SelectionSha256);
        Assert.Equal(explicitQuery.Evaluate().Results.Select(v => v.ValueBits),
            query.Evaluate().Results.Select(v => v.ValueBits));
        var retained = query.Expansions[0];
        expanded[0] = expanded[1];
        Assert.Same(retained, query.Expansions[0]);
    }

    [Fact]
    public void Expansions_from_another_plan_cannot_be_relabelled_as_current()
    {
        var fixture = new InstanceFixture();
        var first = fixture.Plan(fixture.Request("rifter-example-skills"));
        var second = fixture.Plan(fixture.Request("rifter-example-skills"));
        var expansion = EveDeclarativeEffectExpansion.Compile(first, fixture.Data, "module.gyro1", 89).Expansion!;
        var result = EveNativeGraphAdmission.CompileExpanded(second, fixture.Data, [expansion], [new("ship", 37)]);
        Assert.False(result.Succeeded);
        Assert.Equal(EveNativeGraphFailure.DataBinding, result.Error!.Category);
        Assert.Equal("expansions[0]", result.Error.Path);
    }

    [Fact]
    public void Reuse_does_not_deduplicate_or_bypass_selection_errors()
    {
        var fixture = new InstanceFixture();
        var plan = fixture.Plan(fixture.Request("rifter-example-skills"));
        var expansion = EveDeclarativeEffectExpansion.Compile(plan, fixture.Data, "module.gyro1", 89).Expansion!;
        var result = EveNativeGraphAdmission.CompileExpanded(plan, fixture.Data, [expansion, expansion],
            [new("ship", 37)]);
        Assert.False(result.Succeeded);
        Assert.Equal(EveNativeGraphFailure.Selections, result.Error!.Category);
        Assert.Equal("selections[1]", result.Error.Path);
    }
}
