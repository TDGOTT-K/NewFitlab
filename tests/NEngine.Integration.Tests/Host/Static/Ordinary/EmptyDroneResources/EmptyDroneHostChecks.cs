using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.Host.Static.Ordinary.Output;
using NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneResources;

internal static class EmptyDroneHostChecks
{
    internal static readonly StaticAttributeQuery[] Users = [new("ship", 283), new("pilot", 352, true)];

    internal static OutputRun Run(EveNativeStaticService service, byte[] input,
        IReadOnlyList<StaticAttributeQuery>? users = null)
    {
        var run = new OutputRun(service.EvaluateOrdinary(input, users ?? Users),
            service.ExplainOrdinaryInitialEvaluation(input, users ?? Users));
        OutputModelAssertions.Check(run);
        foreach (var explain in new[] { false, true })
        {
            var result = explain ? run.Explanation.Qualification! : run.Value.Qualification!;
            var app = explain ? run.Explanation.Application! : run.Value.Application!;
            var planning = explain ? run.Explanation.QualificationPlanning! : run.Value.QualificationPlanning!;
            var graph = explain ? run.Explanation.GraphAdmission! : run.Value.GraphAdmission!;
            var evaluation = explain ? run.Explanation.Explanation!.Evaluation : run.Value.Evaluation!;
            Assert.Equal(6, (int)result.Scope);
            WeaponTailHostOwnership.Check(app, planning, result, graph.Query!, evaluation);
            WeaponTailHostLayout.Plan(result.Plan,
                explain ? run.Explanation.ChargeValidation! : run.Value.ChargeValidation!,
                JsonNode.Parse(input)!.AsObject());
            Assert.Equal(result.Reads, evaluation.Qualification!.Reads);
            foreach (var row in result.Resources)
                foreach (var read in row.Sources) Assert.Same(result.Reads[read.ReadIndex], read);
            Assert.Equal(result.PermitsUserReads ? EveNativeStaticState.Evaluated
                : EveNativeStaticState.QualificationRejected, explain ? run.Explanation.State : run.Value.State);
            if (!result.PermitsUserReads)
            {
                Assert.Empty(evaluation.CompletedRootIndices);
                Assert.All(evaluation.Results, r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
                if (explain) Assert.Empty(run.Explanation.Explanation!.Reads);
            }
        }
        Assert.Equal(run.Value.Qualification!.Reads.Select(r => (r.Key, r.ValueBits, r.PlanOrdinal)),
            run.Explanation.Qualification!.Reads.Select(r => (r.Key, r.ValueBits, r.PlanOrdinal)));
        return run;
    }

    internal static void Resources(JsonNode expected, EveOrdinaryQualificationResult result)
        => HullJson.Equal(expected, Serialize(result.Resources.Select(r =>
            new { r.Id, r.Unit, r.Used, r.Capacity, r.Remaining, r.WithinCapacity })), "resources/full");

    internal static void Suffix(EveOrdinaryQualificationResult result, int skipped = 0)
    {
        Assert.Equal(new[] { "pilot/352", "ship/283", "ship/1271", "pilot/458", "ship/283", "ship/1271" },
            result.Plan.RootPlan.Roots.TakeLast(6)
            .Select(r => $"{r.ItemId}/{r.AttributeId}"));
        var reads = result.Reads.TakeLast(6).Take(3).ToArray();
        Assert.Equal(new[] { 352, 283, 1271 }, reads.Select(r => r.Key.Attribute));
        Assert.Equal(new int?[] { null, 9, 128 }, reads.Select(r => r.Source.Definition.UnitId));
        for (var i = 0; i < reads.Length; i++)
        {
            var ordinal = result.Plan.RootPlan.Roots.Count - 6 + i;
            Assert.Equal(ordinal, reads[i].PlanOrdinal ?? reads[i].ReadIndex);
            Assert.Equal(ordinal - skipped, reads[i].ReadIndex);
        }
        Assert.Equal(new[] { "droneBay", "droneBandwidth", "activeDrones" },
            result.Resources.Skip(3).Take(3).Select(r => r.Id));
        foreach (var row in result.Resources.Skip(3).Take(3))
        {
            Assert.Equal(0L, BitConverter.DoubleToInt64Bits(row.Used));
            var read = Assert.Single(row.Sources);
            Assert.Same(result.Reads[read.ReadIndex], read);
            Assert.Equal(read.ValueBits, BitConverter.DoubleToInt64Bits(row.Capacity));
        }
        NativeFitting.EmptyDroneBayQualification.EmptyDroneBayQualificationTests.BayReferences(result);
    }
}
