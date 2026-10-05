using System.Reflection;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output;

internal sealed record OutputRun(EveNativeStaticResult Value, EveNativeStaticExplanationResult Explanation);

internal static class OutputPipeline
{
    internal static OutputRun Run(AdmittedEveStaticData data, byte[] input,
        IReadOnlyList<StaticAttributeQuery>? users = null)
    {
        // Two real pipelines, each with one admission, application, graph and session completion.
        return new((EveNativeStaticResult)Execute(false), (EveNativeStaticExplanationResult)Execute(true));

        object Execute(bool explain)
        {
            var instances = EveFitInstanceAdmission.Compile(input, data);
            EveOrdinaryChargeResult? charge = null;
            EveOrdinaryEffectResult? application = null;
            EveOrdinaryQualificationPlanningResult? planning = null;
            EveNativeGraphAdmissionResult? graph = null;
            EveOrdinaryQualificationResult? qualification = null;
            object? output = null;
            if (instances.Succeeded)
            {
                charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(instances.Plan!);
                if (charge.Status == EveOrdinaryChargeStatus.LimitedComplete)
                {
                    application = EveOrdinaryEffectApplication.CompileWithInstallation(instances.Plan!, data);
                    if (application.Succeeded)
                    {
                        planning = EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponTails(application, charge);
                        if (planning.Succeeded)
                        {
                            graph = EveNativeGraphAdmission.CompileExpandedQualified(instances.Plan!, data,
                                application.Plan!.Expansions, users ?? [new("ship", 49), new("ship", 48)],
                                planning.Plan!.RootPlan);
                            if (graph.Succeeded)
                            {
                                var session = explain ? graph.Query!.BeginQualifiedExplanation()
                                    : graph.Query!.BeginQualifiedEvaluation();
                                qualification = EveOrdinaryQualification.Consume(planning.Plan!, session);
                                output = explain ? session.CompleteUserExplanation(qualification.PermitsUserReads)
                                    : session.CompleteUserEvaluation(qualification.PermitsUserReads);
                            }
                        }
                    }
                }
            }
            // Only the exact seven-parameter Host container is reflected; stage objects stay original.
            var type = explain ? typeof(EveNativeStaticExplanationResult) : typeof(EveNativeStaticResult);
            Type[] signature = [typeof(EveFitInstanceResult), typeof(EveNativeGraphAdmissionResult),
                explain ? typeof(EveNativeQueryExplanation) : typeof(EveNativeQueryEvaluation),
                typeof(EveOrdinaryEffectResult), typeof(EveOrdinaryQualificationPlanningResult),
                typeof(EveOrdinaryQualificationResult), typeof(EveOrdinaryChargeResult)];
            return type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, signature, null)!
                .Invoke([instances, graph, output, application, planning, qualification, charge]);
        }
    }
}
