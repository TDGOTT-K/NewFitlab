using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;

namespace NEngine.Host.Static;

/// <summary>Automatic effects and limited numeric qualification over the original read-only service.</summary>
public static class EveOrdinaryStaticService
{
    public static EveNativeStaticResult EvaluateOrdinary(this EveNativeStaticService service,
        ReadOnlyMemory<byte> requestJson, IReadOnlyList<StaticAttributeQuery> orderedQueries)
    {
        var (instances, charge, application, planning, graph) = Prepare(service, requestJson, orderedQueries);
        if (graph?.Query is not { } query) return new(instances, graph, null, application, planning, null, charge);
        var session = query.BeginQualifiedEvaluation();
        var qualification = EveOrdinaryQualification.Consume(planning!.Plan!, session);
        return new(instances, graph, session.CompleteUserEvaluation(qualification.PermitsUserReads),
            application, planning, qualification, charge);
    }

    public static EveNativeStaticExplanationResult ExplainOrdinaryInitialEvaluation(this EveNativeStaticService service,
        ReadOnlyMemory<byte> requestJson, IReadOnlyList<StaticAttributeQuery> orderedQueries)
    {
        var (instances, charge, application, planning, graph) = Prepare(service, requestJson, orderedQueries);
        if (graph?.Query is not { } query) return new(instances, graph, null, application, planning, null, charge);
        var session = query.BeginQualifiedExplanation();
        var qualification = EveOrdinaryQualification.Consume(planning!.Plan!, session);
        return new(instances, graph, session.CompleteUserExplanation(qualification.PermitsUserReads),
            application, planning, qualification, charge);
    }

    private static (EveFitInstanceResult Instances, EveOrdinaryChargeResult? Charge,
        EveOrdinaryEffectResult? Application,
        EveOrdinaryQualificationPlanningResult? Planning, EveNativeGraphAdmissionResult? Graph)
        Prepare(EveNativeStaticService service, ReadOnlyMemory<byte> requestJson,
            IReadOnlyList<StaticAttributeQuery> orderedQueries)
    {
        var instances = EveFitInstanceAdmission.Compile(requestJson, service.Data);
        if (!instances.Succeeded) return (instances, null, null, null, null);
        var charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(instances.Plan!);
        if (charge.Status != EveOrdinaryChargeStatus.LimitedComplete) return (instances, charge, null, null, null);
        var application = EveOrdinaryEffectApplication.CompileWithInstallation(instances.Plan!, service.Data);
        if (!application.Succeeded) return (instances, charge, application, null, null);
        var planning = EveOrdinaryQualificationPlanning
            .CreateWithGroupsWeaponTailsAndEmptyDroneResources(application, charge);
        if (!planning.Succeeded) return (instances, charge, application, planning, null);
        var graph = EveNativeGraphAdmission.CompileExpandedQualified(instances.Plan!, service.Data,
            application.Plan!.Expansions, orderedQueries, planning.Plan!.RootPlan);
        return (instances, charge, application, planning, graph);
    }
}
