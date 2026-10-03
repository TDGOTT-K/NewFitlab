using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Application;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.OnlineResources;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.PilotMissileDamage;

public sealed class PilotDamageTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void FinalPilotScalarIsBoundOncePerMountedChargeAfterAllResourceEdges(bool upgrades)
    {
        using var fixture = new EffectFixture(PilotDamageFixture.Files(upgrades: upgrades),
            PilotDamageFixture.Request(upgrades));
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error); var plan = result.Plan!;
        Assert.Same(fixture.Plan, plan.InstancePlan);
        var bindings = plan.Expansions.Where(e => e.Edges.Any(edge => edge.Formula is not null)).ToArray();
        Assert.Equal(new[] { "module.gun2", "module.gun10" }, bindings.Select(e => e.SourceId));
        Assert.Equal(bindings, plan.Expansions.TakeLast(2));
        Assert.Equal(16, plan.Expansions[^3].EffectId);
        foreach (var binding in bindings)
        {
            Assert.Equal(763, binding.EffectId); Assert.Empty(binding.SemanticBindings);
            Assert.Same(fixture.Data.Effects.Single(e => e.Record.Id == 101).Record, binding.EffectSource);
            Assert.Equal(new[] { 114, 116, 117, 118 }, binding.Edges.Select(e => e.TargetAttribute));
            foreach (var edge in binding.Edges)
            {
                var charge = fixture.Plan.Instances.Single(i => i.Id == binding.SourceId).OtherId;
                Assert.Equal($"{binding.SourceId}.pilot-missile-damage.{edge.TargetAttribute}", edge.Id);
                Assert.Equal(charge, edge.SourceId); Assert.Equal(charge, edge.TargetId);
                Assert.Equal(212, edge.SourceAttribute); Assert.Equal(4, edge.Operation);
                Assert.False(edge.PenaltyEligible); Assert.Equal("default", edge.PenaltyGroup);
                var formula = Assert.IsType<AttributeFormula>(edge.Formula);
                Assert.Equal(FormulaOp.Slot, formula.Operation); Assert.Null(formula.Constant);
                Assert.Equal(new AttributeKey("pilot", 212), formula.Reference);
                Assert.True(formula.RequirePositive); Assert.Null(formula.Arguments);
            }
        }
        var query = OnlineResourceEdgeTests.Query(plan, [new("pilot", 212, true), new("charge.gun2", 114)]);
        // Explanation itself performs the first evaluation, including the actual formula dependency.
        var explained = query.ExplainInitialEvaluation();
        var scalar = upgrades ? 5 : 1;
        StaticDataFixture.Bits(scalar, explained.Evaluation.Results[0].Value);
        StaticDataFixture.Bits(10 * scalar, explained.Evaluation.Results[1].Value);
        Assert.Contains(explained.Slots, s => s.Key == new AttributeKey("pilot", 212));
        var actions = explained.Events.Where(e => e.Modifier?.Edge.Formula is not null).ToArray();
        Assert.NotEmpty(actions);
        Assert.All(actions, a => Assert.Same(bindings.SelectMany(e => e.Edges)
            .Single(e => e.Id == a.Modifier!.Edge.Id), a.Modifier!.Edge));
        Assert.Contains(actions, a => a.RelatedKey == new AttributeKey("pilot", 212));
        Assert.All(plan.Expansions.Where(e => !bindings.Contains(e)),
            e => Assert.All(e.Edges, edge => Assert.Null(edge.Formula)));
    }

    [Theory]
    [InlineData("offline")] [InlineData("unloaded")] [InlineData("no101")]
    [InlineData("481")] [InlineData("589")] [InlineData("4807")]
    public void FrozenModuleConditionsExcludeOnlyUnmatchedModules(string condition)
    {
        var files = PilotDamageFixture.Files(); var request = PilotDamageFixture.Request();
        if (condition == "offline") request["items"]![0]!["online"] = false;
        else if (condition == "unloaded") request["items"]![0]!.AsObject().Remove("chargeTypeId");
        else if (condition == "no101") ApplicationFixture.SetEffects(files, 20, (12, false));
        else ApplicationFixture.Group(files, 20, int.Parse(condition), 7);
        using var fixture = new EffectFixture(files, request);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error);
        var bindings = result.Plan!.Expansions.Where(e => e.Edges.Any(edge => edge.Formula is not null)).ToArray();
        Assert.Equal(condition is "offline" or "unloaded" ? new[] { "module.gun10" } : [],
            bindings.Select(e => e.SourceId));
    }

    [Fact]
    public void Nondefault101StillBindsAndOfflineUpgradeOnlyRemovesItsOwnContribution()
    {
        var files = PilotDamageFixture.Files(upgrades: true);
        ApplicationFixture.SetEffects(files, 20, (101, false));
        var request = PilotDamageFixture.Request(upgrades: true);
        request["items"]![2]!["online"] = false;
        using var fixture = new EffectFixture(files, request);
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error);
        Assert.Equal(8, result.Plan!.Expansions.SelectMany(e => e.Edges).Count(e => e.Formula is not null));
        var query = OnlineResourceEdgeTests.Query(result.Plan, [new("charge.gun2", 114)]);
        StaticDataFixture.Bits(30, query.Evaluate().Results[0].Value);
    }

    [Theory]
    [InlineData(0)] [InlineData(-1)]
    public void NonpositivePilotFormulaUsesExistingArithmeticFault(double scalar)
    {
        using var fixture = new EffectFixture(PilotDamageFixture.Files(scalar), PilotDamageFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error);
        var query = OnlineResourceEdgeTests.Query(result.Plan!, [new("charge.gun2", 114)]);
        var resultValue = query.ExplainInitialEvaluation().Evaluation.Results[0];
        Assert.Equal(StaticQueryStatus.ArithmeticFault, resultValue.Status);
        Assert.Equal(AttributeFault.FormulaDomain, resultValue.Fault);
    }

    [Theory]
    [InlineData("definition", "PILOT_MISSILE_ATTRIBUTE_MISSING")]
    [InlineData("value", "PILOT_MISSILE_VALUE_MISSING")]
    public void MissingBindingDataRejectsApplicationWithoutPartialPlan(string missing, string code)
    {
        var files = PilotDamageFixture.Files(missing == "value" ? null : 1);
        if (missing != "value")
        {
            var table = "dogmaAttributes";
            var id = 212;
            var rows = ApplicationFixture.Rows(files, table);
            rows.RemoveAll(r => r["_key"]!.GetValue<int>() == id);
            InstanceFixture.Rows(files, table, rows.ToArray());
        }
        using var fixture = new EffectFixture(files, PilotDamageFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Plan); Assert.Equal(code, result.Error!.Code);
        Assert.Equal(EveOrdinaryEffectFailure.Capability, result.Error.Category);
        Assert.NotEmpty(result.Coverage); Assert.All(result.Coverage, c => Assert.Null(c.Error));
    }

    [Fact]
    public void Literal763EdgesUseReal101TriggerWithoutRequiring763Metadata()
    {
        var files = PilotDamageFixture.Files();
        var effects = ApplicationFixture.Rows(files, "dogmaEffects");
        effects.RemoveAll(e => e["_key"]!.GetValue<int>() == 763);
        InstanceFixture.Rows(files, "dogmaEffects", effects.ToArray());
        using var fixture = new EffectFixture(files, PilotDamageFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Error);
        var bindings = result.Plan!.Expansions.Where(e => e.EffectId == 763).ToArray();
        Assert.Equal(2, bindings.Length);
        Assert.All(bindings, b => Assert.Equal(101, b.EffectSource.Id));
    }
}
