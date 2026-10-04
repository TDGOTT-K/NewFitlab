using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;

namespace NEngine.Host.Static;

public sealed class EveNativeStaticExplanationResult
{
    internal EveNativeStaticExplanationResult(EveFitInstanceResult instanceAdmission,
        EveNativeGraphAdmissionResult? graphAdmission, EveNativeQueryExplanation? explanation)
        : this(instanceAdmission, graphAdmission, explanation, null) { }

    internal EveNativeStaticExplanationResult(EveFitInstanceResult instanceAdmission,
        EveNativeGraphAdmissionResult? graphAdmission, EveNativeQueryExplanation? explanation,
        EveOrdinaryEffectResult? application)
        : this(instanceAdmission, graphAdmission, explanation, application, null, null) { }

    internal EveNativeStaticExplanationResult(EveFitInstanceResult instanceAdmission,
        EveNativeGraphAdmissionResult? graphAdmission, EveNativeQueryExplanation? explanation,
        EveOrdinaryEffectResult? application, EveOrdinaryQualificationPlanningResult? qualificationPlanning,
        EveOrdinaryQualificationResult? qualification)
        : this(instanceAdmission, graphAdmission, explanation, application, qualificationPlanning, qualification,
            null) { }

    internal EveNativeStaticExplanationResult(EveFitInstanceResult instanceAdmission,
        EveNativeGraphAdmissionResult? graphAdmission, EveNativeQueryExplanation? explanation,
        EveOrdinaryEffectResult? application, EveOrdinaryQualificationPlanningResult? qualificationPlanning,
        EveOrdinaryQualificationResult? qualification, EveOrdinaryChargeResult? chargeValidation)
    {
        InstanceAdmission = instanceAdmission; GraphAdmission = graphAdmission; Explanation = explanation;
        Application = application;
        QualificationPlanning = qualificationPlanning; Qualification = qualification;
        ChargeValidation = chargeValidation;
    }

    public EveNativeStaticState State => !InstanceAdmission.Succeeded ? EveNativeStaticState.InstanceRejected
        : ChargeValidation is { Status: not EveOrdinaryChargeStatus.LimitedComplete }
            ? EveNativeStaticState.ChargeRejected
        : Application is { Succeeded: false } ? EveNativeStaticState.ApplicationRejected
        : QualificationPlanning is { Succeeded: false } ? EveNativeStaticState.QualificationRejected
        : !GraphAdmission!.Succeeded ? EveNativeStaticState.GraphRejected
        : Qualification is { PermitsUserReads: false } ? EveNativeStaticState.QualificationRejected
        : EveNativeStaticState.Evaluated;
    public EveFitInstanceResult InstanceAdmission { get; }
    public EveNativeGraphAdmissionResult? GraphAdmission { get; }
    public EveNativeQueryExplanation? Explanation { get; }
    public EveOrdinaryEffectResult? Application { get; }
    public EveOrdinaryQualificationPlanningResult? QualificationPlanning { get; }
    public EveOrdinaryQualificationResult? Qualification { get; }
    public EveOrdinaryChargeResult? ChargeValidation { get; }
}

public static class EveNativeStaticExplanation
{
    public static EveNativeStaticExplanationResult ExplainInitialEvaluation(EveNativeStaticService service,
        ReadOnlyMemory<byte> requestJson, IReadOnlyList<EveNativeEffectSelection> orderedSelections,
        IReadOnlyList<StaticAttributeQuery> orderedQueries)
    {
        var instances = EveFitInstanceAdmission.Compile(requestJson, service.Data);
        if (!instances.Succeeded) return new(instances, null, null);
        var graph = EveNativeGraphAdmission.Compile(instances.Plan!, service.Data, orderedSelections, orderedQueries);
        return new(instances, graph, graph.Query?.ExplainInitialEvaluation());
    }
}
