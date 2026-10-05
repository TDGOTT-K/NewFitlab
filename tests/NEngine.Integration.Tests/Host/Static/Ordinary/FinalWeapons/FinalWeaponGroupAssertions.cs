using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.OrdinaryQualification.QualificationFixture;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.FinalWeapons;

internal static class FinalWeaponGroupAssertions
{
    // Scope2 comparison keeps every original GroupQualificationFixture.Compare assertion.
    internal static void Compare(JsonObject expected, EveOrdinaryQualificationResult result)
    {
        Assert.Null(expected["AnalyzeFailure"]); Assert.True(result.IsComplete); Assert.Null(result.Failure);
        Assert.Equal(2, (int)result.Scope);
        var analysis = expected["Analysis"]!;
        Equal(analysis["Errors"], Serialize(result.Diagnostics.Select(d =>
            new { d.Code, d.Message, d.InstanceId, d.Details })));
        Equal(analysis["Warnings"], Serialize(result.Warnings.Select(d =>
            new { d.Code, d.Message, d.InstanceId, d.Details })));
        var rows = analysis["Resources"]!.AsArray().Where(r => r!["Id"]!.GetValue<string>() is
            "cpu" or "powergrid" or "calibration" or "launcherHardpoints" or "turretHardpoints");
        Equal(new JsonArray(rows.Select(r => r!.DeepClone()).ToArray()), Serialize(result.Resources.Select(r =>
            new { r.Id, r.Unit, r.Used, r.Capacity, r.Remaining, r.WithinCapacity })));
        Assert.Equal(result.Diagnostics.Count == 0, result.PermitsUserReads);
        Assert.Equal(result.Plan.RootPlan.Roots.Count, result.Reads.Count);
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
