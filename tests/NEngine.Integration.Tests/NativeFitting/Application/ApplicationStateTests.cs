using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.StateValidation;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Application;

public sealed class ApplicationStateTests
{
    [Theory]
    [InlineData(0, false, false, false, false, true)]
    [InlineData(4, false, false, false, true, false)]
    [InlineData(4, true, false, false, false, true)]
    [InlineData(5, true, true, false, true, false)]
    [InlineData(5, true, false, true, false, true)]
    [InlineData(1, true, false, false, true, false)]
    [InlineData(1, true, true, false, false, false)]
    [InlineData(1, true, true, false, true, true)]
    [InlineData(2, true, true, false, true, true)]
    [InlineData(2, true, true, false, false, false)]
    public void OrdinaryStateGateMatchesFrozenOrder(int category, bool online, bool active, bool hot,
        bool isDefault, bool applied)
    {
        using var fixture = new EffectFixture(ApplicationFixture.Files(category: category, isDefault: isDefault),
            ApplicationFixture.Request(online, active, hot));
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        var expected = NEngine.Core.Data.EveModuleConfigurations.Describe(fixture.Store, 20, 20);
        StateAssertions.Discovery(expected, active, hot, result.StateDiagnostics);
        StateAssertions.Origins(fixture.Plan, result.StateDiagnostics);
        Assert.Equal(result.StateDiagnostics.Count == 0, result.Succeeded);
        if (!result.Succeeded)
        {
            Assert.Null(result.Plan); Assert.Equal(EveOrdinaryEffectFailure.State, result.Error!.Category);
            Assert.Equal(result.StateDiagnostics[0].Code, result.Error.Code); Assert.Null(result.Error.CoverageIndex);
        }
        var row = Assert.Single(ApplicationFixture.OrdinaryCoverage(result));
        Assert.Equal(applied ? EveOrdinaryEffectState.AppliedStatic : EveOrdinaryEffectState.InactiveState, row.State);
        Assert.Equal(online, row.Online); Assert.Equal(hot, row.Overheated);
        Assert.Equal(active, row.DeclaredState!.Active); Assert.Equal(isDefault, row.IsDefault);
        if (applied)
        {
            var expansion = result.Plan is { } plan ? Assert.Single(ApplicationFixture.Declarations(plan))
                : EveDeclarativeEffectExpansion.Compile(fixture.Plan, fixture.Data, row.SourceId, row.EffectId)
                    .Expansion!;
            Assert.All(expansion.Edges, e => Assert.Equal(category != 5, e.PenaltyEligible));
            MechanismApplicationTests.Compare(fixture, expansion);
        }
        else if (result.Plan is { } plan) Assert.Empty(ApplicationFixture.Declarations(plan));
    }

    [Theory]
    [InlineData(12)] [InlineData(13)] [InlineData(11)] [InlineData(2663)]
    [InlineData(16)] [InlineData(40)] [InlineData(42)]
    public void MarkersPrecedeUnknownCategoryAndMalformedDeclarations(int effect)
    {
        using var fixture = new EffectFixture(ApplicationFixture.Files(effect, 999,
            [EffectFixture.Modifier(operation: 257)]), ApplicationFixture.Request(false));
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.True(result.Succeeded); Assert.Empty(ApplicationFixture.Declarations(result.Plan!));
        Assert.Equal(EveOrdinaryEffectState.InstallationMarker,
            Assert.Single(result.Coverage, c => c.EffectId == effect).State);
    }

    [Fact]
    public void SkillStatePrecedesGateButSameEffectOnModuleDoesNot()
    {
        var files = ApplicationFixture.Files(132, 999, [EffectFixture.Modifier(operation: 257)]);
        ApplicationFixture.SetEffects(files, 3319, (132, false));
        using var fixture = new EffectFixture(files, ApplicationFixture.Request());
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.Null(result.Plan); Assert.Equal("EFFECT_CATEGORY", result.Error!.Code);
        Assert.Equal(new[] { EveOrdinaryEffectState.Unsupported, EveOrdinaryEffectState.ExternalSkillState },
            ApplicationFixture.OrdinaryCoverage(result).Select(c => c.State));
        Assert.Equal("skill.3319", ApplicationFixture.OrdinaryCoverage(result).ElementAt(1).SourceId);
        Assert.False(ApplicationFixture.OrdinaryCoverage(result).ElementAt(1).DeclaredState!.Active);
    }

    [Theory]
    [InlineData(2670, 20)] [InlineData(38, 20)] [InlineData(8037, 20)] [InlineData(6995, 20)]
    [InlineData(10, 53)] [InlineData(101, 862)] [InlineData(48, 76)]
    [InlineData(6732, 1770)] [InlineData(6184, 20)] [InlineData(6425, 20)]
    [InlineData(3380, 20)] [InlineData(8117, 20)] [InlineData(8121, 20)]
    [InlineData(39, 20)] [InlineData(6422, 20)] [InlineData(6427, 20)]
    [InlineData(6470, 20)] [InlineData(4936, 20)]
    public void PreGateValidationCannotHideBehindInactive(int effect, int group)
    {
        var files = ApplicationFixture.Files(effect, 1);
        ApplicationFixture.Group(files, 20, group, 7);
        using var fixture = new EffectFixture(files, ApplicationFixture.Request(false));
        var result = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.False(result.Succeeded); Assert.Null(result.Plan);
        var row = Assert.Single(ApplicationFixture.OrdinaryCoverage(result));
        Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Same(result.Error, row.Error);
        if (effect == 2670)
        {
            // This deliberately malformed group20 control now reaches the supported sensor validator.
            Assert.Equal("EVE_LOCAL_SENSOR_METADATA", result.Error!.Code);
            Assert.Equal(EveOrdinaryEffectFailure.Declaration, result.Error.Category);
            var detail = Assert.IsType<EveDeclarativeEffectError>(result.Error.Declaration);
            Assert.Equal("Local sensor activation metadata differs from admitted rules.", detail.Detail);
            Assert.Same(row.EffectSource, detail.Source); Assert.Null(row.TargetCount);
        }
        else if (effect == 8121)
        {
            // This malformed group20 control reaches the supported stabilizer's exact metadata rejection.
            Assert.Equal("EVE_STABILIZER_METADATA", result.Error!.Code);
            Assert.Equal(EveOrdinaryEffectFailure.Declaration, result.Error.Category);
            var detail = Assert.IsType<EveDeclarativeEffectError>(result.Error.Declaration);
            Assert.Equal("Exact conventional self stabilizer metadata required.", detail.Detail);
            Assert.Same(row.EffectSource, detail.Source); Assert.Null(row.TargetCount);
        }
        else if (effect == 6184)
        {
            // The original malformed group20 control now reaches precise energy source validation.
            Assert.Equal("EVE_ENERGY_METADATA", result.Error!.Code);
            Assert.Equal(EveOrdinaryEffectFailure.Declaration, result.Error.Category);
            var detail = Assert.IsType<EveDeclarativeEffectError>(result.Error.Declaration);
            Assert.Equal("Energy effect differs from the admitted source binding.", detail.Detail);
            Assert.Same(row.EffectSource, detail.Source); Assert.Null(row.TargetCount);
        }
        else if (effect == 6422)
        {
            Assert.Equal("EVE_DISRUPTION_METADATA", result.Error!.Code);
            Assert.Equal(EveOrdinaryEffectFailure.Declaration, result.Error.Category);
            var detail = Assert.IsType<EveDeclarativeEffectError>(result.Error.Declaration);
            Assert.Equal("Disruption metadata differs from admitted source rules.", detail.Detail);
            Assert.Equal("EVE_DISRUPTION_METADATA", detail.Code); Assert.Equal("effects[6422]", detail.Path);
            Assert.Same(row.EffectSource, detail.Source); Assert.Null(row.TargetCount);
        }
        else if (effect == 6470)
        {
            Assert.Equal("EVE_ECM_METADATA", result.Error!.Code);
            Assert.Equal(EveOrdinaryEffectFailure.Declaration, result.Error.Category);
            var detail = Assert.IsType<EveDeclarativeEffectError>(result.Error.Declaration);
            Assert.Equal("ECM source metadata differs from admitted rules.", detail.Detail);
            Assert.Equal("EVE_ECM_METADATA", detail.Code); Assert.Equal("effects[6470]", detail.Path);
            Assert.Same(row.EffectSource, detail.Source); Assert.Null(row.TargetCount);
        }
        else if (effect is 6425 or 6427)
        {
            // The same malformed group20 controls now reach their precise source metadata refusals.
            var expected = effect == 6425 ? "EVE_EWAR_METADATA" : "EVE_SENSOR_BOOST_METADATA";
            Assert.Equal(expected, result.Error!.Code);
            Assert.Equal(EveOrdinaryEffectFailure.Declaration, result.Error.Category);
            var detail = Assert.IsType<EveDeclarativeEffectError>(result.Error.Declaration);
            Assert.Equal(effect == 6425
                ? "Targeted effect metadata differs from the current verified source binding."
                : "Remote sensor source metadata differs from admitted rules.", detail.Detail);
            Assert.Equal(expected, detail.Code); Assert.Equal($"effects[{effect}]", detail.Path);
            Assert.Same(row.EffectSource, detail.Source); Assert.Null(row.TargetCount);
        }
        else Assert.Equal("ORDINARY_SPECIAL_CAPABILITY_UNSUPPORTED", result.Error!.Code);
    }

    [Theory]
    [InlineData(4921)] [InlineData(6063)] [InlineData(4928)] [InlineData(6484)]
    [InlineData(12916)] [InlineData(67)]
    public void PostGateSpecialsPreserveInactiveAndExactActiveRefusal(int effect)
    {
        var files = ApplicationFixture.Files(effect, 1);
        using var inactive = new EffectFixture(files, ApplicationFixture.Request());
        var off = EveOrdinaryEffectApplication.Compile(inactive.Plan, inactive.Data);
        Assert.True(off.Succeeded);
        Assert.Equal(EveOrdinaryEffectState.InactiveState,
            Assert.Single(ApplicationFixture.OrdinaryCoverage(off)).State);
        using var active = new EffectFixture(ApplicationFixture.Files(effect, 1),
            ApplicationFixture.Request(active: true));
        var on = EveOrdinaryEffectApplication.Compile(active.Plan, active.Data);
        Assert.Null(on.Plan);
        if (effect == 67)
        {
            Assert.Equal("STATIC_UTILITY_EFFECT", on.Error!.Code);
            var row = Assert.Single(ApplicationFixture.OrdinaryCoverage(on));
            Assert.Equal(EveOrdinaryEffectState.Unsupported, row.State); Assert.Null(row.TargetCount);
            Assert.Equal("STATIC_UTILITY_EFFECT", row.Error!.Code);
            var detail = Assert.IsType<EveDeclarativeEffectError>(row.Error.Declaration);
            Assert.Equal("effects[67]", detail.Path);
            Assert.Equal("A default module operation without static modifier metadata is required.", detail.Detail);
            Assert.Same(row.EffectSource, detail.Source);
            Assert.Same(active.Data.Effects.Single(e => e.Record.Id == 67).Record, row.EffectSource);
        }
        else Assert.Equal("ORDINARY_SPECIAL_CAPABILITY_UNSUPPORTED", on.Error!.Code);
    }

    [Fact]
    public void UpstreamStateAndDuplicateReferenceRejectionsRemainUpstream()
    {
        var files = ApplicationFixture.Files(); files.Seal();
        var data = files.Admit();
        var state = EveFitInstanceAdmission.Compile(
            InstanceFixture.Bytes(ApplicationFixture.Request(false, true)), data);
        Assert.Null(state.Plan); Assert.Equal(EveFitInstanceFailure.State, state.Error!.Category);
        ApplicationFixture.SetEffects(files, 20, (9000, true), (9000, false)); files.Seal();
        var duplicate = files.Compile(); Assert.Null(duplicate.Data);
        Assert.Equal(NEngine.Admission.EveStaticData.EveStaticDataFailure.DuplicateAssignment,
            duplicate.Error!.Category);
    }
}
