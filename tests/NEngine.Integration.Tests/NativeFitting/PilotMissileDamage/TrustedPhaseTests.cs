using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.OnlineResources;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.PilotMissileDamage;

public sealed class TrustedPhaseTests
{
    [Fact]
    public void SameSource763CanHaveOneOrdinaryAndOneFixedPilotStageButNoDuplicateWithinStage()
    {
        var files = PilotDamageFixture.Files(upgrades: true);
        ApplicationFixture.SetEffects(files, 20, (101, true), (763, false));
        var dogma = ApplicationFixture.Rows(files, "typeDogma");
        dogma.Single(r => r["_key"]!.GetValue<int>() == 20)["dogmaAttributes"]!.AsArray()
            .Add(new JsonObject { ["attributeID"] = 547, ["value"] = 2 });
        InstanceFixture.Rows(files, "typeDogma", dogma.ToArray());
        using var fixture = new EffectFixture(files, PilotDamageFixture.Request());
        var application = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(application.Error);
        var plan = application.Plan!;
        var stages = plan.Expansions.Where(e => e.SourceId == "module.gun2" && e.EffectId == 763).ToArray();
        Assert.Equal(2, stages.Length);
        Assert.All(stages[0].Edges, e => Assert.Null(e.Formula));
        Assert.All(stages[1].Edges, e => Assert.NotNull(e.Formula));
        Assert.Equal(763, stages[0].EffectSource.Id); Assert.Equal(101, stages[1].EffectSource.Id);
        var query = OnlineResourceEdgeTests.Query(plan, [new("charge.gun2", 114)]);
        StaticDataFixture.Bits(50, query.Evaluate().Results[0].Value);
        Assert.Equal(2, query.Selections.Count(s => s.SourceId == "module.gun2" && s.EffectId == 763));
        foreach (var expansion in stages)
        {
            var duplicate = EveNativeGraphAdmission.CompileExpanded(fixture.Plan, fixture.Data,
                [expansion, expansion], [new("charge.gun2", 114)]);
            Assert.Null(duplicate.Query); Assert.Equal(EveNativeGraphFailure.Selections, duplicate.Error!.Category);
            Assert.Equal("selections[1]", duplicate.Error.Path); Assert.Equal(1, duplicate.Error.SelectionIndex);
        }
        var explicitDuplicate = EveNativeGraphAdmission.Compile(fixture.Plan, fixture.Data,
            [new("module.gun2", 763), new("module.gun2", 763)], [new("charge.gun2", 114)]);
        Assert.Null(explicitDuplicate.Query);
        Assert.Equal(EveNativeGraphFailure.Selections, explicitDuplicate.Error!.Category);
        Assert.Equal("selections[1]", explicitDuplicate.Error.Path);
    }
}
