using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Graph;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Application;

public sealed class ApplicationControlTests(ApplicationFixture fixture) : IClassFixture<ApplicationFixture>
{
    [Theory]
    [InlineData(ApplicationControl.IdentityMismatch)]
    [InlineData(ApplicationControl.SameIdentityObject)]
    [InlineData(ApplicationControl.SameEffectDifferentSource)]
    [InlineData(ApplicationControl.DuplicateReference)]
    [InlineData(ApplicationControl.MissingDogma)]
    [InlineData(ApplicationControl.EmptyEffects)]
    [InlineData(ApplicationControl.AbsentPilotState)]
    [InlineData(ApplicationControl.MarkerBeforeGate)]
    [InlineData(ApplicationControl.SkillBeforeOperation)]
    [InlineData(ApplicationControl.ValidateBeforeInactive)]
    [InlineData(ApplicationControl.CategoryZeroOffline)]
    [InlineData(ApplicationControl.CategoryTwoDefault)]
    [InlineData(ApplicationControl.CategoryTwoNonDefault)]
    [InlineData(ApplicationControl.CategoryOneDefault)]
    [InlineData(ApplicationControl.CategoryOneNonDefault)]
    [InlineData(ApplicationControl.HotDeclaration)]
    [InlineData(ApplicationControl.UnknownCategory)]
    [InlineData(ApplicationControl.UnknownMetadata)]
    [InlineData(ApplicationControl.EmptyAdapter)]
    [InlineData(ApplicationControl.LaterDeclarationFailure)]
    [InlineData(ApplicationControl.ChangedLegalTuple)]
    [InlineData(ApplicationControl.MissingRequiredFields)]
    [InlineData(ApplicationControl.OwnershipAndPending)]
    [InlineData(ApplicationControl.JumpPortal)]
    public void Twenty_four_real_signature_controls_preserve_boundaries_and_failure_order(ApplicationControl name)
    {
        var files = new StaticDataFixture();
        var request = fixture.Request(ApplicationControlCases.Caracal(name));
        ApplicationControlCases.Change(name, files, request);
        if (name != ApplicationControl.SameIdentityObject) files.Seal();
        if (name == ApplicationControl.DuplicateReference)
        {
            var rejectedData = files.Compile();
            Assert.False(rejectedData.Succeeded); Assert.Null(rejectedData.Data);
            Assert.Equal(EveStaticDataFailure.DuplicateAssignment, rejectedData.Error!.Category);
            Assert.Equal(587, rejectedData.Error.Id);
            Assert.Equal("dogmaEffects[2].effectID", rejectedData.Error.Field);
            Assert.Equal(28, rejectedData.Error.Line);
            Assert.Equal(StaticDataFixture.MainPath("typeDogma"), rejectedData.Error.Path);
            // T113 rejects duplicate references before a Plan exists. Keep the original admitted input.
            var original = ApplicationFixture.Success(ApplicationFixture.Apply(fixture.Plan(fixture.Request())));
            var selection = original.Selections[0];
            var duplicate = EveNativeGraphAdmission.Compile(original.InstancePlan, original.Data,
                [new(selection.SourceId, selection.EffectId), new(selection.SourceId, selection.EffectId)],
                [new StaticAttributeQuery("ship", 37)]);
            Assert.False(duplicate.Succeeded); Assert.Null(duplicate.Query);
            Assert.Equal(EveNativeGraphFailure.Selections, duplicate.Error!.Category);
            Assert.Equal(1, duplicate.Error.SelectionIndex); Assert.Equal("selections[1]", duplicate.Error.Path);
            return;
        }
        var data = files.Admit();
        var instances = fixture.Plan(request, name is ApplicationControl.IdentityMismatch
            or ApplicationControl.SameIdentityObject
            ? fixture.Original.Data : data);
        var result = ApplicationFixture.Apply(instances, data);
        if (name == ApplicationControl.SameIdentityObject)
        {
            Assert.NotSame(instances.Data, data); Assert.Equal(instances.Binding, data.Binding);
            Assert.Same(data, result.Plan!.Data); Assert.Same(instances, result.Plan.InstancePlan);
        }
        switch (name)
        {
            case ApplicationControl.IdentityMismatch:
                Rejected(result, "DATA_BINDING", EveOrdinaryEffectFailure.DataBinding);
                Assert.Null(result.Error!.InstanceOrdinal); Assert.Empty(result.InstanceCoverage);
                Assert.Empty(result.Coverage); Assert.Empty(result.SemanticBindings);
                break;
            case ApplicationControl.SameEffectDifferentSource:
                Rejected(result, "ORDINARY_SIGNATURE_UNSUPPORTED");
                Assert.Equal("module.gyro1", result.Error!.Instance!.Id);
                Assert.Equal(5779, result.Error.Reference!.EffectId); Assert.Equal(4, result.Error.EffectOrdinal);
                break;
            case ApplicationControl.ValidateBeforeInactive:
            case ApplicationControl.JumpPortal:
                Rejected(result, "ORDINARY_SPECIAL_UNSUPPORTED");
                Assert.False(result.Error!.DeclaredState!.Active);
                Assert.Equal(2, result.Error.InstanceOrdinal); Assert.Equal(2, result.Error.EffectOrdinal);
                break;
            case ApplicationControl.UnknownCategory:
            case ApplicationControl.UnknownMetadata:
            case ApplicationControl.ChangedLegalTuple:
                Rejected(result, "ORDINARY_SIGNATURE_UNSUPPORTED");
                Assert.Equal(name == ApplicationControl.UnknownCategory ? 34 : 89,
                    result.Error!.Reference!.EffectId);
                break;
            case ApplicationControl.EmptyAdapter:
                Rejected(result, "IMPERATIVE_EFFECT_ADAPTER_MISSING");
                Assert.Equal(89, result.Error!.Reference!.EffectId);
                break;
            case ApplicationControl.LaterDeclarationFailure:
                Rejected(result, "DOGMA_OPERATION", EveOrdinaryEffectFailure.Declaration);
                Assert.Equal(1, result.Error!.InstanceOrdinal); Assert.Equal(2, result.Error.EffectOrdinal);
                Assert.Equal(2, result.Error.DeclarationError!.ModifierIndex);
                Assert.EndsWith("/modifierInfo/2/operation", result.Error.Path, StringComparison.Ordinal);
                Assert.Equal(2, result.Coverage.Count);
                Assert.Empty(result.SemanticBindings);
                Assert.Equal(new[] { 1024, 2809 }, result.Coverage.Select(c => c.Effect.Record.Id));
                break;
            case ApplicationControl.MissingRequiredFields:
                Rejected(result, "DOGMA_DECLARATION", EveOrdinaryEffectFailure.Declaration);
                Assert.EndsWith("/modifierInfo/0/modifiedAttributeID", result.Error!.Path,
                    StringComparison.Ordinal);
                break;
            case ApplicationControl.CategoryOneDefault:
            case ApplicationControl.CategoryOneNonDefault:
                Rejected(result, "IMPERATIVE_EFFECT_ADAPTER_MISSING");
                Assert.Equal(name == ApplicationControl.CategoryOneDefault
                    ? EveOrdinaryEffectState.OutsideStaticProjection : EveOrdinaryEffectState.InactiveState,
                    result.Coverage.Single(c => c.Instance.Id == "module.launcher1"
                        && c.Reference.EffectId == 101).State);
                Assert.Equal("skill.3321", result.Error!.Instance!.Id);
                break;
            default:
                var plan = ApplicationFixture.Success(result);
                ApplicationAssertions.Provenance(plan);
                CheckSuccess(name, plan);
                break;
        }
        if (result.Error?.Instance is { } source)
        {
            var error = result.Error;
            Assert.Same(instances.Instances[error.InstanceOrdinal!.Value], source);
            Assert.Same(instances.DeclaredStates.SingleOrDefault(s => s.InstanceId == source.Id),
                error.DeclaredState);
            Assert.Same(data.TypeDogma.Single(d => d.Record.Id == source.TypeId).Record, error.TypeDogmaSource);
            Assert.Same(data.Effects.Single(e => e.Record.Id == error.Reference!.EffectId), error.Effect);
            data.TryGetRecord(EveStaticTable.Groups, source.GroupId, out var group);
            data.TryGetRecord(EveStaticTable.Categories, source.CategoryId, out var category);
            Assert.Same(group, error.GroupSource); Assert.Same(category, error.CategorySource);
            Assert.NotEmpty(source.TypeSource!.Sources); Assert.NotEmpty(error.TypeDogmaSource!.Sources);
            Assert.NotEmpty(error.Effect!.Record.Sources);
        }
        ReadOnly(result.InstanceCoverage); ReadOnly(result.Coverage); ReadOnly(result.SemanticBindings);
    }

    private static void CheckSuccess(ApplicationControl name, EveOrdinaryEffectApplicationPlan plan)
    {
        switch (name)
        {
            case ApplicationControl.MissingDogma:
            case ApplicationControl.EmptyEffects:
                Assert.Equal(name == ApplicationControl.MissingDogma ? EveOrdinaryInstanceState.TypeDogmaMissing
                    : EveOrdinaryInstanceState.EmptyEffects, plan.InstanceCoverage[1].State);
                Assert.DoesNotContain(plan.Coverage, c => c.Instance.Id == "ship");
                break;
            case ApplicationControl.AbsentPilotState:
                Assert.Null(plan.InstanceCoverage[0].DeclaredState);
                Assert.Equal(EveOrdinaryInstanceState.PilotSkipped, plan.InstanceCoverage[0].State);
                break;
            case ApplicationControl.MarkerBeforeGate:
                Assert.All(plan.Coverage.Where(c => c.Reference.EffectId == 16),
                    c => Assert.Equal(EveOrdinaryEffectState.InstallationMarker, c.State));
                break;
            case ApplicationControl.SkillBeforeOperation:
                Assert.Equal(7, plan.Coverage.Count(c => c.State == EveOrdinaryEffectState.ExternalSkillState));
                Assert.DoesNotContain(plan.Selections, s => s.EffectId == 132);
                break;
            case ApplicationControl.CategoryZeroOffline:
                Assert.Contains(plan.Selections, s => s.SourceId == "module.gun1" && s.EffectId == 253);
                Assert.DoesNotContain(plan.Selections, s => s.SourceId == "module.gyro1" && s.EffectId == 89);
                break;
            case ApplicationControl.CategoryTwoDefault:
            case ApplicationControl.CategoryTwoNonDefault:
                Assert.Equal(name == ApplicationControl.CategoryTwoDefault
                    ? EveOrdinaryEffectState.OutsideStaticProjection : EveOrdinaryEffectState.InactiveState,
                    plan.Coverage.Single(c => c.Instance.Id == "module.gun1" && c.Reference.EffectId == 34).State);
                Assert.Equal(EveOrdinaryEffectState.InactiveState,
                    plan.Coverage.Single(c => c.Instance.Id == "module.gun1" && c.Reference.EffectId == 263).State);
                break;
            case ApplicationControl.HotDeclaration:
                var hot = plan.Selections.Single(s => s.SourceId == "module.gun1" && s.EffectId == 3025);
                Assert.All(hot.Expansion.Edges, e => Assert.False(e.PenaltyEligible));
                break;
            case ApplicationControl.OwnershipAndPending:
                Assert.Empty(typeof(EveOrdinaryEffectApplicationPlan).GetConstructors());
                ReadOnly(plan.Selections); ReadOnly(plan.Coverage); ReadOnly(plan.InstanceCoverage);
                ReadOnly(plan.SemanticBindings);
                Assert.All(plan.Selections, s => ReadOnly(s.Expansion.Edges));
                Assert.Contains(plan.Selections, s => s.Expansion.State == EveDeclarativeEffectState.ResolvedNoTargets);
                Assert.Equal(EveFitPendingStatus.Pending, plan.InstancePlan.Effects);
                Assert.Equal(EveFitPendingStatus.Pending, plan.InstancePlan.ChargeCompatibility);
                Assert.Equal(EveFitPendingStatus.Pending, plan.InstancePlan.ActivationApplicability);
                Assert.Equal(EveFitPendingStatus.Pending, plan.InstancePlan.Installation);
                Assert.Equal(EveFitPendingStatus.Pending, plan.InstancePlan.Resources);
                break;
        }
    }
    private static void Rejected(EveOrdinaryEffectApplicationResult result, string code,
        EveOrdinaryEffectFailure category = EveOrdinaryEffectFailure.Capability)
    {
        Assert.False(result.Succeeded); Assert.Null(result.Plan); Assert.NotNull(result.Error);
        Assert.Equal(category, result.Error.Category); Assert.Equal(code, result.Error.Code);
    }
    private static void ReadOnly<T>(IReadOnlyList<T> values)
        => Assert.Throws<NotSupportedException>(() => ((IList<T>)values).Clear());
}
