using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;

internal static class WeaponTailHostOwnership
{
    internal static void Check(EveOrdinaryEffectResult application,
        EveOrdinaryQualificationPlanningResult planning, EveOrdinaryQualificationResult result,
        AdmittedEveNativeQuery query, EveNativeQueryEvaluation evaluation)
    {
        var plan = planning.Plan!;
        Assert.Same(plan, result.Plan); Assert.Same(application, plan.Application);
        Assert.Same(application.Plan!.InstancePlan, plan.InstancePlan);
        Assert.Same(application.InstallationValidation, plan.InstallationValidation);
        Assert.Same(application.InstallationValidation!.Slots, plan.Slots);
        Assert.Same(plan.RootPlan, query.QualificationRootPlan);
        Assert.Same(plan.InstancePlan, query.InstancePlan);
        Assert.Same(plan.InstancePlan, plan.RootPlan.InstancePlan);
        Assert.Equal(plan.RootPlan.RootPlanSha256, query.RootPlanSha256);
        Assert.Equal(application.Plan.Expansions.Count, query.Expansions.Count);
        for (var i = 0; i < query.Expansions.Count; i++)
            Assert.Same(application.Plan.Expansions[i], query.Expansions[i]);
        foreach (var read in result.Reads)
        {
            Assert.Same(evaluation.Qualification!.Reads[read.ReadIndex], read);
            Assert.Equal(plan.RootPlan.Roots[read.PlanOrdinal ?? read.ReadIndex].Key, read.Key);
            Assert.Same(plan.InstancePlan.Instances.Single(i => i.Id == read.Key.Item), read.Source.Item);
            Assert.Same(plan.InstancePlan.Definitions.Single(d => d.Record.Id == read.Key.Attribute),
                read.Source.Definition);
            foreach (var modifier in read.Source.Modifiers)
                Assert.Same(query.Expansions[modifier.SelectionIndex].Edges.Single(e => e.Id == modifier.Edge.Id),
                    modifier.Edge);
        }
        foreach (var issue in result.Diagnostics)
        {
            if (issue.Code is "SLOT_UNAVAILABLE" or "RIG_SIZE") Assert.Contains(issue.Origin, plan.Slots);
            else Assert.Null(issue.Origin);
            foreach (var source in issue.Sources) Assert.Same(result.Reads[source.ReadIndex], source);
            Assert.Equal(issue.Details!.Dependencies,
                issue.Sources.Select(r => $"{r.Key.Item}/{r.Key.Attribute}"));
            ExplanationAssertions.ReadOnly(issue.Sources);
        }
        foreach (var row in result.Resources)
        {
            foreach (var source in row.Sources) Assert.Same(result.Reads[source.ReadIndex], source);
            ExplanationAssertions.ReadOnly(row.Sources);
        }
        ExplanationAssertions.ReadOnly(result.Reads); ExplanationAssertions.ReadOnly(result.Resources);
        ExplanationAssertions.ReadOnly(result.Diagnostics); ExplanationAssertions.ReadOnly(result.Warnings);
        ExplanationAssertions.ReadOnly(result.CompletedWeaponChecks);
        ExplanationAssertions.ReadOnly(result.CompletedMissileFlights);
        ExplanationAssertions.ReadOnly(result.CompletedWeaponTails);
        OrdinaryAssertions.Pending(plan.InstancePlan);
    }
}
