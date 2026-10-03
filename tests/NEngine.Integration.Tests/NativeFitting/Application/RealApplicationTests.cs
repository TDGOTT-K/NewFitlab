using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Application;

public sealed class RealApplicationTests
{
    [Fact]
    public void RifterKeepsAllCoverageSourcesAndReusesTheSameExpansionsInGraph()
    {
        var request = JsonNode.Parse(File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
            "tests/NEngine.Integration.Tests/Dogma/Fixtures/rifter-example-skills.request.json")))!.AsObject();
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error); Assert.True(result.Succeeded);
        var plan = result.Plan!;
        Assert.Same(fixture.Plan, plan.InstancePlan);
        Assert.Equal(68, result.Coverage.Count);
        var ordinal = 0;
        for (var i = 0; i < fixture.Plan.Instances.Count; i++)
        {
            var item = fixture.Plan.Instances[i];
            if (item.TypeId == 0) continue;
            var dogma = fixture.Data.TypeDogma.Single(d => d.Record.Id == item.TypeId);
            for (var j = 0; j < dogma.Effects.Count; j++)
            {
                var row = result.Coverage[ordinal++];
                var reference = dogma.Effects[j];
                Assert.Equal(i, row.InstanceOrdinal); Assert.Equal(j, row.EffectOrdinal);
                Assert.Equal(item.Id, row.SourceId); Assert.Equal(item.TypeId, row.TypeId);
                Assert.Equal(item.GroupId, row.GroupId); Assert.Equal(item.CategoryId, row.CategoryId);
                Assert.Same(dogma.Record, row.TypeDogmaSource);
                Assert.Same(fixture.Data.Effects.Single(e => e.Record.Id == reference.EffectId).Record,
                    row.EffectSource);
                Assert.Same(fixture.Plan.DeclaredStates.Single(s => s.InstanceId == item.Id), row.DeclaredState);
                Assert.Equal(reference.IsDefault, row.IsDefault); Assert.Equal(reference.EffectId, row.EffectId);
            }
        }
        Assert.Null(fixture.Plan.DeclaredStates.SingleOrDefault(s => s.InstanceId == "pilot"));
        Assert.DoesNotContain(result.Coverage, c => c.SourceId == "pilot");
        Assert.NotEmpty(plan.Expansions);
        foreach (var expansion in ApplicationFixture.Declarations(plan))
            MechanismApplicationTests.Compare(fixture, expansion);
        var graph = EveNativeGraphAdmission.CompileExpanded(fixture.Plan, fixture.Data, plan.Expansions,
            [new StaticAttributeQuery("ship", 37)]);
        Assert.Null(graph.Error); Assert.NotNull(graph.Query);
        for (var i = 0; i < plan.Expansions.Count; i++)
            Assert.Same(plan.Expansions[i], graph.Query.Expansions[i]);
        Assert.Equal(plan.Expansions.SelectMany(e => e.Edges), graph.Query.Expansions.SelectMany(e => e.Edges));
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.ActivationApplicability);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.Resources);
        Assert.Throws<NotSupportedException>(() => ((IList<EveDeclarativeEffectPlan>)plan.Expansions).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveOrdinaryEffectCoverage>)plan.Coverage).Clear());
    }

    [Fact]
    public void CaracalAppliesReviewedSkillAdaptersWithOriginalCoverageSources()
    {
        var request = JsonNode.Parse(File.ReadAllBytes(Path.Combine(StaticDataFixture.Root,
            "tests/NEngine.Integration.Tests/Dogma/Fixtures/caracal-heavy-example-skills.request.json")))!.AsObject();
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.NotNull(result.Plan); Assert.True(result.Succeeded); Assert.Null(result.Error);
        Assert.Same(fixture.Plan, result.Plan.InstancePlan);
        Assert.Equal(64, result.Coverage.Count);
        Assert.DoesNotContain(result.Coverage, c => c.State == EveOrdinaryEffectState.Unsupported);
        var skills = result.Coverage.Where(c => c.EffectId is 660 or 661 or 662 or 668).ToArray();
        Assert.Equal(8, skills.Length);
        Assert.Equal(new[] { 660, 661, 662, 668, 660, 661, 662, 668 }, skills.Select(c => c.EffectId));
        Assert.Equal(new[] { "skill.3321", "skill.3324" }, skills.Select(c => c.SourceId).Distinct());
        foreach (var row in skills)
        {
            Assert.Equal(EveOrdinaryEffectState.AppliedStatic, row.State); Assert.Null(row.Error);
            var expansion = result.Plan.Expansions.Single(e =>
                e.SourceId == row.SourceId && e.EffectId == row.EffectId);
            Assert.Same(row.EffectSource, expansion.EffectSource); Assert.Equal(row.TargetCount, expansion.Edges.Count);
        }
    }

    [Fact]
    public void EquivalentDataIdentityAcceptedButExpansionsBelongToExactInstancePlan()
    {
        using var fixture = new EffectFixture(ApplicationFixture.Files(), ApplicationFixture.Request());
        var equivalent = fixture.Files.Admit();
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, equivalent);
        Assert.True(result.Succeeded); Assert.Equal(fixture.Plan.InputSha256, result.Plan!.InputSha256);
        var other = EveFitInstanceAdmission.Compile(
            InstanceFixture.Bytes(ApplicationFixture.Request()), equivalent).Plan!;
        var graph = EveNativeGraphAdmission.CompileExpanded(other, equivalent, result.Plan.Expansions,
            [new StaticAttributeQuery("ship", 37)]);
        Assert.Null(graph.Query); Assert.Equal(EveNativeGraphFailure.DataBinding, graph.Error!.Category);
    }
}
