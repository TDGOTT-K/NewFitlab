using System.Reflection;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Output.EmptyDroneBay;

internal static class EmptyDroneBayOutputPipeline
{
    // Each mode independently runs the real pipeline and closes exactly one session.
    internal static OutputRun Run(AdmittedEveStaticData data, byte[] input, int scope = 6, bool explainFirst = false)
    {
        if (explainFirst)
        {
            var explanation = (EveNativeStaticExplanationResult)Execute(true);
            return new((EveNativeStaticResult)Execute(false), explanation);
        }
        return new((EveNativeStaticResult)Execute(false), (EveNativeStaticExplanationResult)Execute(true));

        object Execute(bool explain)
        {
            var instances = EveFitInstanceAdmission.Compile(input, data);
            EveOrdinaryChargeResult? charge = null; EveOrdinaryEffectResult? application = null;
            EveOrdinaryQualificationPlanningResult? planning = null; EveNativeGraphAdmissionResult? graph = null;
            EveOrdinaryQualificationResult? qualification = null; object? output = null;
            if (instances.Succeeded)
            {
                charge = EveOrdinaryChargeValidation.ValidateWithWeaponSources(instances.Plan!);
                if (charge.Status == EveOrdinaryChargeStatus.LimitedComplete)
                {
                    application = EveOrdinaryEffectApplication.CompileWithInstallation(instances.Plan!, data);
                    if (application.Succeeded)
                    {
                        planning = scope switch
                        {
                            0 => EveOrdinaryQualificationPlanning.Create(application),
                            1 => EveOrdinaryQualificationPlanning.CreateWithGroups(application),
                            2 => EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeapons(application, charge),
                            3 => EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponFlights(application, charge),
                            4 => EveOrdinaryQualificationPlanning.CreateWithGroupsAndWeaponTails(application, charge),
                            5 => EveOrdinaryQualificationPlanning
                                .CreateWithGroupsWeaponTailsAndEmptyDroneResources(application, charge),
                            6 => EveOrdinaryQualificationPlanning
                                .CreateWithGroupsWeaponTailsAndEmptyDroneBay(application, charge),
                            _ => throw new ArgumentOutOfRangeException(nameof(scope)),
                        };
                        if (planning.Succeeded)
                        {
                            graph = EveNativeGraphAdmission.CompileExpandedQualified(instances.Plan!, data,
                                application.Plan!.Expansions,
                                [new StaticAttributeQuery("ship", 283), new("pilot", 458, true)],
                                planning.Plan!.RootPlan);
                            if (graph.Succeeded)
                            {
                                var session = explain ? graph.Query!.BeginQualifiedExplanation()
                                    : graph.Query!.BeginQualifiedEvaluation();
                                qualification = EveOrdinaryQualification.Consume(planning.Plan!, session);
                                Assert.Equal(scope, (int)qualification.Scope);
                                output = explain ? session.CompleteUserExplanation(qualification.PermitsUserReads)
                                    : session.CompleteUserEvaluation(qualification.PermitsUserReads);
                            }
                        }
                    }
                }
            }
            var type = explain ? typeof(EveNativeStaticExplanationResult) : typeof(EveNativeStaticResult);
            Type[] signature = [typeof(EveFitInstanceResult), typeof(EveNativeGraphAdmissionResult),
                explain ? typeof(EveNativeQueryExplanation) : typeof(EveNativeQueryEvaluation),
                typeof(EveOrdinaryEffectResult), typeof(EveOrdinaryQualificationPlanningResult),
                typeof(EveOrdinaryQualificationResult), typeof(EveOrdinaryChargeResult)];
            var result = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, signature, null)!
                .Invoke([instances, graph, output, application, planning, qualification, charge]);
            if (result is EveNativeStaticResult value)
            {
                Assert.Same(instances, value.InstanceAdmission); Assert.Same(graph, value.GraphAdmission);
                Assert.Same(application, value.Application); Assert.Same(charge, value.ChargeValidation);
                Assert.Same(planning, value.QualificationPlanning); Assert.Same(qualification, value.Qualification);
                Assert.Same(output, value.Evaluation);
            }
            else
            {
                var explanation = (EveNativeStaticExplanationResult)result;
                Assert.Same(instances, explanation.InstanceAdmission); Assert.Same(graph, explanation.GraphAdmission);
                Assert.Same(application, explanation.Application); Assert.Same(charge, explanation.ChargeValidation);
                Assert.Same(planning, explanation.QualificationPlanning);
                Assert.Same(qualification, explanation.Qualification);
                Assert.Same(output, explanation.Explanation);
            }
            return result;
        }
    }
}
