using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.Graph.Qualification.QualificationConsumptionTests;

namespace NEngine.Integration.Tests.NativeFitting.Graph.Qualification;

public sealed class QualificationAdmissionTests
{
    [Fact]
    public void Cold_admission_owns_order_and_requires_the_identical_instance_plan()
    {
        using var f = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        EveNativeQualificationRoot[] roots = [new("ship", 37), new("ship", 37)];
        var admitted = EveNativeQualificationRootAdmission.Admit(f.Plan, roots).Plan!;
        var hash = admitted.RootPlanSha256;
        roots[0] = new("ship", 114);
        Assert.Equal(37, admitted.Roots[0].AttributeId); Assert.Equal(hash, admitted.RootPlanSha256);
        Assert.Same(f.Plan, admitted.InstancePlan); ExplanationAssertions.ReadOnly(admitted.Roots);
        Assert.Equal(hash, EveNativeQualificationRootAdmission.Admit(f.Plan,
            [new("ship", 37), new("ship", 37)]).Plan!.RootPlanSha256);
        Assert.NotEqual(hash, EveNativeQualificationRootAdmission.Admit(f.Plan, roots).Plan!.RootPlanSha256);
        var second = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(EffectFixture.Request()), f.Data).Plan!;
        Assert.Equal(f.Plan.InputSha256, second.InputSha256);
        var rejected = EveNativeGraphAdmission.CompileExpandedQualified(second, f.Data, [],
            [new("ship", 37)], admitted);
        Assert.Equal(EveNativeGraphFailure.DataBinding, rejected.Error!.Category);
        Assert.Equal("rootPlan", rejected.Error.Path);
        Assert.Equal(EveNativeGraphFailure.DataBinding,
            EveNativeGraphAdmission.CompileExpandedQualified(f.Plan, f.Data, [], [new("ship", 37)], null!)
                .Error!.Category);
        var q = Query(f, roots);
        var old = NativeGraphFixture.Query(f);
        Assert.Equal(old.GraphSha256, q.GraphSha256); Assert.Equal(old.RuleVersion, q.RuleVersion);
        Assert.Equal(old.SelectionSha256, q.SelectionSha256);
    }

    [Theory]
    [InlineData("", 37, EveNativeQualificationRootFailure.Root)]
    [InlineData("ship", 0, EveNativeQualificationRootFailure.Root)]
    [InlineData("missing", 37, EveNativeQualificationRootFailure.UnknownItem)]
    [InlineData("ship", 999999, EveNativeQualificationRootFailure.UnknownAttribute)]
    public void Invalid_roots_have_typed_rejections(string item, int attribute, EveNativeQualificationRootFailure error)
    {
        using var f = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        var result = EveNativeQualificationRootAdmission.Admit(f.Plan, [new("ship", 37), new(item, attribute)]);
        Assert.False(result.Succeeded); Assert.Equal(error, result.Error!.Category);
        Assert.Equal("roots[1]", result.Error.Path);
    }

    [Fact]
    public void Null_and_empty_lists_are_distinct_and_models_cannot_be_forged()
    {
        using var f = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        Assert.Equal(EveNativeQualificationRootFailure.Instances,
            EveNativeQualificationRootAdmission.Admit(null!, []).Error!.Category);
        Assert.Equal(EveNativeQualificationRootFailure.Roots,
            EveNativeQualificationRootAdmission.Admit(f.Plan, null!).Error!.Category);
        Assert.Equal(EveNativeQualificationRootFailure.Root,
            EveNativeQualificationRootAdmission.Admit(f.Plan, [null!]).Error!.Category);
        Assert.Empty(EveNativeQualificationRootAdmission.Admit(f.Plan, []).Plan!.Roots);
        Assert.Empty(typeof(AdmittedEveNativeQualificationRootPlan).GetConstructors());
        Assert.Empty(typeof(EveNativeQualificationSession).GetConstructors());
        Assert.Empty(typeof(EveNativeQualificationSource).GetConstructors());
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Qualification_does_not_consume_user_budget_or_change_duplicate_policy(bool overBudget)
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.Definitions(files, rows =>
        {
            for (var i = 0; i < 257; i++)
            { var row = InstanceFixture.Attribute(9000 + i); row["defaultValue"] = 1.0; rows.Add(row); }
        });
        using var f = new EffectFixture(files, EffectFixture.Request());
        var roots = EveNativeQualificationRootAdmission.Admit(f.Plan,
            [new("ship", 37), new("ship", 37)]).Plan!;
        var users = Enumerable.Range(9000, overBudget ? 257 : 256)
            .Select(i => new StaticAttributeQuery("ship", i, true)).ToArray();
        var result = EveNativeGraphAdmission.CompileExpandedQualified(f.Plan, f.Data, [], users, roots);
        if (overBudget) Assert.Equal(EveNativeGraphFailure.Budget, result.Error!.Category);
        else
        {
            var evaluation = result.Query!.Evaluate(); Assert.Equal(256, evaluation.CompletedRootIndices.Count);
            Assert.Equal(255, evaluation.Results[^1].RequestIndex);
            ServiceAssertions.Evaluation(NativeGraphFixture.Query(f, roots: users).Evaluate(), evaluation);
        }
        Assert.Equal(EveNativeGraphFailure.Queries,
            EveNativeGraphAdmission.CompileExpandedQualified(f.Plan, f.Data, [],
                [new("ship", 37), new("ship", 37, true)], roots).Error!.Category);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Empty_qualification_preserves_old_evaluation_explanation_and_real_signatures(bool fault)
    {
        using var f = new EffectFixture(NativeGraphFixture.Files(operation: 1, source: fault ? 0 : 2),
            EffectFixture.Request());
        EveNativeEffectSelection[] selections = [new("module.gun2", 9000)];
        StaticAttributeQuery[] users = [new("bad", 37), new("pilot", 192), new("ship", 37), new("ship", 114)];
        var old = NativeGraphFixture.Query(f, selections, users); var q = Query(f, [], users, selections);
        var expected = old.ExplainInitialEvaluation(); var actual = q.ExplainInitialEvaluation();
        ServiceAssertions.Evaluation(expected.Evaluation, actual.Evaluation);
        Assert.Equal(expected.Events.Select(e => e.ReplayEvent), actual.Events.Select(e => e.ReplayEvent));
        Assert.Equal(expected.Slots.Select(s => s.ReplaySlot), actual.Slots.Select(s => s.ReplaySlot));
        Assert.Equal(expected.Reads.Select(r => (r.RequestIndex, r.RootOrdinal, r.Slot)),
            actual.Reads.Select(r => (r.RequestIndex, r.RootOrdinal, r.Slot)));
        Assert.Empty(actual.Evaluation.Qualification!.Reads);
        NativeGraphFixture.Compare(f, old); NativeGraphFixture.Compare(f, q);
        Assert.NotNull(typeof(EveNativeQueryEvaluation).GetConstructor([typeof(IReadOnlyList<EveNativeQueryValue>),
            typeof(IReadOnlyList<int>), typeof(int), typeof(int)]));
        Assert.NotNull(typeof(EveNativeQueryValue).GetConstructor([typeof(int), typeof(StaticAttributeQuery),
            typeof(StaticQueryStatus), typeof(double?), typeof(NEngine.Kernel.Attributes.AttributeFault),
            typeof(string), typeof(EveAttributeMetadata), typeof(EveFitInstance), typeof(string),
            typeof(IReadOnlyList<EveNativeEdgeSource>)]));
        Assert.NotNull(typeof(EveNativeGraphAdmission).GetMethod("CompileExpanded",
            [typeof(EveFitInstancePlan), typeof(AdmittedEveStaticData),
                typeof(IReadOnlyList<EveDeclarativeEffectPlan>), typeof(IReadOnlyList<StaticAttributeQuery>)]));
        // Actually invoke the old four-argument entry and four-argument result constructor.
        var legacy = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, q.Expansions, users).Query!;
        ServiceAssertions.Evaluation(old.Evaluate(), legacy.Evaluate());
        var value = new EveNativeQueryEvaluation(expected.Evaluation.Results,
            expected.Evaluation.CompletedRootIndices, expected.Evaluation.FirstFaultIndex,
            expected.Evaluation.UnsupportedQueryIndex);
        ServiceAssertions.Evaluation(expected.Evaluation, value);
    }
}
