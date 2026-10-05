using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.NativeFitting.WeaponTailQualification;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;

internal static class WeaponTailHostOutcome
{
    internal static void FinalReference(JsonNode expected, EveOrdinaryQualificationResult result)
    {
        Assert.Equal(5, (int)result.Scope);
        if (expected["AnalyzeFailure"] is not { } error)
        {
            WeaponTailAssertions.Outcome(expected, result, 5);
            Equal(expected["Analysis"]!["Resources"], Serialize(result.Resources.Select(r =>
                new { r.Id, r.Unit, r.Used, r.Capacity, r.Remaining, r.WithinCapacity })));
            WeaponTailHostLayout.Actual(result, expected["Analysis"]);
            foreach (var final in result.CompletedWeaponChecks)
            {
                Assert.Equal(final.PairPlan.RootCount, final.Reads.Count);
                Assert.Same(final.PairPlan.Installation, final.Installation);
                Assert.Same(final.PairPlan.CompletedPair, final.CompletedPair);
                NativeFitting.Graph.Explanation.ExplanationAssertions.ReadOnly(final.Components);
            }
            return;
        }
        Assert.Null(expected["Analysis"]); Assert.Null(expected["Compile"]);
        Assert.False(result.IsComplete); Assert.False(result.PermitsUserReads);
        Assert.Empty(result.CompletedWeaponChecks); Assert.Empty(result.CompletedMissileFlights);
        Assert.Empty(result.CompletedWeaponTails);
        var f = Assert.IsType<EveOrdinaryQualificationFailure>(result.Failure);
        Equal(error, Serialize(new { f.Code, f.Message, f.Details, f.Issues }));
        Equal(expected["CompileFailure"], Serialize(new { f.Code, f.Message, f.Details, f.Issues }));
        Assert.NotNull(f.WeaponContext); Assert.Null(f.Attempt); Assert.Null(f.ReadIndex);
        var first = result.Plan.WeaponPlan!.Pairs[0];
        Assert.Same(first.Pair, f.WeaponContext.Pair);
        var count = f.Code == "EVE_WEAPON_VALUE" ? 5 : first.RootCount;
        Assert.Equal(first.RootOffset + count, result.Reads.Count);
        Assert.Equal(5, result.Resources.Count);
        WeaponTailHostLayout.Actual(result, null);
    }

    internal static void Group(JsonObject expected, EveOrdinaryQualificationResult result, JsonNode analysis)
    {
        Assert.Null(expected["AnalyzeFailure"]); Assert.True(result.IsComplete); Assert.Null(result.Failure);
        Assert.Equal(5, (int)result.Scope);
        var projection = expected["Analysis"]!;
        Equal(projection["Errors"], Serialize(result.Diagnostics.Select(d =>
            new { d.Code, d.Message, d.InstanceId, d.Details })));
        Equal(projection["Warnings"], Serialize(result.Warnings.Select(d =>
            new { d.Code, d.Message, d.InstanceId, d.Details })));
        var rows = projection["Resources"]!.AsArray();
        Equal(new JsonArray(rows.Select(r => r!.DeepClone()).ToArray()), Serialize(result.Resources.Select(r =>
            new { r.Id, r.Unit, r.Used, r.Capacity, r.Remaining, r.WithinCapacity })));
        Assert.Equal(result.Diagnostics.Count == 0, result.PermitsUserReads);
        WeaponTailHostLayout.Actual(result, analysis);
        foreach (var trace in expected["Sources"]!["TracesInRuleOrder"]!.AsArray())
        {
            var read = Assert.Single(result.Reads, r => $"{r.Key.Item}/{r.Key.Attribute}" ==
                trace!["Key"]!.GetValue<string>());
            Assert.Equal(trace!["Value"]!.GetValue<string>(), read.ValueBits!.Value.ToString("x16"));
            Equal(trace["UnitId"], Serialize(read.Source.Definition.UnitId));
        }
        foreach (var issue in result.Diagnostics)
        {
            foreach (var read in issue.Sources) Assert.Same(result.Reads[read.ReadIndex], read);
            Assert.Equal(issue.Details!.Dependencies, issue.Sources.Select(r => $"{r.Key.Item}/{r.Key.Attribute}"));
        }
        foreach (var row in result.Resources)
            foreach (var read in row.Sources) Assert.Same(result.Reads[read.ReadIndex], read);
    }
}
