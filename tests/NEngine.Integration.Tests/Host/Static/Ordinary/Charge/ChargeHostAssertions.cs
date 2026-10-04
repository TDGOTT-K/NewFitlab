using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.NativeFitting.ChargeValidation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Charge;

internal sealed record ChargeHostView(EveNativeStaticState State, EveFitInstanceResult Instances,
    EveOrdinaryChargeResult? Charge, EveOrdinaryEffectResult? Application,
    EveOrdinaryQualificationPlanningResult? Planning, EveNativeGraphAdmissionResult? Graph,
    EveOrdinaryQualificationResult? Qualification, EveNativeQueryEvaluation? Evaluation,
    EveNativeQueryExplanation? Explanation);

internal static class ChargeHostAssertions
{
    internal static ChargeHostView Run(EveNativeStaticService service, byte[] bytes, bool explain,
        IReadOnlyList<StaticAttributeQuery> roots)
    {
        if (explain)
        {
            var r = service.ExplainOrdinaryInitialEvaluation(bytes, roots);
            return new(r.State, r.InstanceAdmission, r.ChargeValidation, r.Application,
                r.QualificationPlanning, r.GraphAdmission, r.Qualification, r.Explanation?.Evaluation, r.Explanation);
        }
        var value = service.EvaluateOrdinary(bytes, roots);
        return new(value.State, value.InstanceAdmission, value.ChargeValidation, value.Application,
            value.QualificationPlanning, value.GraphAdmission, value.Qualification, value.Evaluation, null);
    }

    internal static EveOrdinaryChargeResult Owned(ChargeHostView host, EveNativeStaticService service)
    {
        var check = Assert.IsType<EveOrdinaryChargeResult>(host.Charge);
        var plan = Assert.IsType<EveFitInstancePlan>(host.Instances.Plan);
        Assert.Same(plan, check.Plan); Assert.Same(service.Data, plan.Data);
        Assert.Equal(EveOrdinaryChargeScope.RawConventionalWeaponChargePairAndWeaponSources, check.Scope);
        ChargeAssertions.Pending(plan);
        foreach (var pair in check.CompletedPairs.Select(c => c.Pair)
            .Concat(check.Failure is { } failure ? [failure.Pair] : Array.Empty<EveOrdinaryChargePair>()))
        {
            Assert.Same(plan.Instances[pair.ModuleInstanceIndex], pair.Module);
            Assert.Same(plan.Instances[pair.ChargeInstanceIndex], pair.Charge);
            Assert.Same(plan.Instances.Where(i => i.CategoryId == 7).ElementAt(pair.ModuleIndex), pair.Module);
            Assert.Equal(pair.Charge.Id, pair.Module.OtherId);
            Assert.Same(pair.Module.TypeSource, pair.ModuleTypeSource);
            Assert.Same(pair.Charge.TypeSource, pair.ChargeTypeSource);
            Assert.Same(plan.Data.TypeDogma.SingleOrDefault(d => d.Record.Id == pair.Module.TypeId), pair.ModuleDogma);
            Assert.Same(plan.Data.TypeDogma.SingleOrDefault(d => d.Record.Id == pair.Charge.TypeId), pair.ChargeDogma);
        }
        foreach (var a in check.Attempts)
        {
            Assert.Same(plan.Instances[a.InstanceIndex], a.Instance);
            Assert.Same(plan.Data.Attributes.SingleOrDefault(d => d.Record.Id == a.AttributeId), a.Definition);
            var raw = plan.Data.Attribute(a.Instance.TypeId, a.AttributeId);
            Assert.Equal(raw.Status, a.Raw.Status); Assert.Equal(raw.Origin, a.Raw.Origin);
            Assert.Equal(raw.UnitId, a.Raw.UnitId); Assert.Same(raw.Source, a.Raw.Source);
            Assert.Equal(raw.Value.HasValue, a.Raw.Value.HasValue);
            if (raw.Value.HasValue)
                Assert.Equal(BitConverter.DoubleToInt64Bits(raw.Value.Value),
                    BitConverter.DoubleToInt64Bits(a.Raw.Value!.Value));
        }
        foreach (var a in check.ValidatedInputs) Assert.Contains(check.Attempts, item => ReferenceEquals(a, item));
        if (check.Failure?.Attempt is { } attempted) Assert.Same(check.Attempts[^1], attempted);
        Assert.Throws<NotSupportedException>(() =>
            ((IList<EveOrdinaryChargeCompletedPair>)check.CompletedPairs).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveOrdinaryChargeAttempt>)check.Attempts).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<EveOrdinaryChargeAttempt>)check.ValidatedInputs).Clear());
        if (host.Application is { } application)
            Assert.Same(plan, application.InstallationValidation!.Instances);
        if (host.Planning?.Plan is { } planning) Assert.Same(plan, planning.InstancePlan);
        if (host.Graph?.Query is { } query) Assert.Same(plan, query.InstancePlan);
        if (host.Qualification is { } qualification) Assert.Same(host.Planning!.Plan, qualification.Plan);
        if (host.Explanation is { } explanation)
        {
            Assert.Same(host.Graph!.Query, explanation.Query);
            OrdinaryAssertions.Explanation(explanation);
        }
        return check;
    }

    internal static void Stopped(ChargeHostView host)
    {
        Assert.Null(host.Application); Assert.Null(host.Planning); Assert.Null(host.Graph);
        Assert.Null(host.Qualification); Assert.Null(host.Evaluation); Assert.Null(host.Explanation);
    }
}
