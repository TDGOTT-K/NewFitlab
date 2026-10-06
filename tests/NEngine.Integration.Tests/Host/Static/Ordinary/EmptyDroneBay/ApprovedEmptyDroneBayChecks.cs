using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Output;
using NEngine.Integration.Tests.Host.Static.Ordinary.WeaponTails;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneBay;

internal static class ApprovedEmptyDroneBayChecks
{
    internal static OutputRun Run(ApprovedEmptyDroneBayFixture fixture)
    {
        var service = new EveNativeStaticService(fixture.Files.Admit());
        var run = new OutputRun(service.EvaluateOrdinary(fixture.Input, DefaultBayChecks.Users),
            service.ExplainOrdinaryInitialEvaluation(fixture.Input, DefaultBayChecks.Users));
        Check(fixture, run); return run;
    }

    internal static void Overflow(ApprovedEmptyDroneBayFixture fixture, Action entrance, string entry)
    {
        var expected = fixture.Observed[entry + "Failure"]!;
        Assert.Null(fixture.Observed["Analysis"]); Assert.Null(fixture.Observed["Compile"]);
        Assert.Null(fixture.Observed["CompileAnalysis"]); Assert.Null(expected["EngineFailure"]);
        Assert.Null(expected["Code"]); Assert.Null(expected["Details"]); Assert.Null(expected["Issues"]);
        var error = Assert.Throws<OverflowException>(entrance);
        Assert.Equal(expected["ThrowType"]!.GetValue<string>(), error.GetType().FullName);
        Assert.Equal(expected["ThrowMessage"]!.GetValue<string>(), error.Message);
        Assert.Equal(expected["Message"]!.GetValue<string>(), error.Message);
    }

    internal static void Check(ApprovedEmptyDroneBayFixture fixture, OutputRun run)
    {
        foreach (var explain in new[] { false, true })
        {
            var result = explain ? run.Explanation.Qualification! : run.Value.Qualification!;
            var app = explain ? run.Explanation.Application! : run.Value.Application!;
            var planning = explain ? run.Explanation.QualificationPlanning! : run.Value.QualificationPlanning!;
            var query = explain ? run.Explanation.GraphAdmission!.Query! : run.Value.GraphAdmission!.Query!;
            var evaluation = explain ? run.Explanation.Explanation!.Evaluation : run.Value.Evaluation!;
            Assert.Equal(6, (int)result.Scope);
            WeaponTailHostOwnership.Check(app, planning, result, query, evaluation);
            Assert.Equal(fixture.Rejected ? EveNativeStaticState.QualificationRejected : EveNativeStaticState.Evaluated,
                explain ? run.Explanation.State : run.Value.State);
            Assert.Empty(result.Diagnostics); Assert.Empty(result.Warnings);
            Local(fixture, result);
            if (fixture.Rejected)
            {
                Assert.Null(fixture.Observed["Analysis"]); Assert.Null(fixture.Observed["Compile"]);
                Assert.Null(fixture.Observed["CompileAnalysis"]);
                Assert.Null(result.DroneBay); Assert.False(result.PermitsUserReads);
                var failure = Assert.IsType<EveOrdinaryQualificationFailure>(result.Failure);
                foreach (var entry in new[] { "AnalyzeFailure", "CompileFailure" })
                {
                    var expected = fixture.Observed[entry]!;
                    Assert.Equal(expected["Code"]!.GetValue<string>(), failure.Code);
                    Assert.Equal(expected["Message"]!.GetValue<string>(), failure.Message);
                    Assert.Equal(expected["ThrowMessage"]!.GetValue<string>(), failure.Message);
                    Assert.Null(expected["Details"]); Assert.Null(failure.Details);
                    Assert.Null(expected["Issues"]); Assert.Null(failure.Issues);
                }
                Assert.Equal(EveOrdinaryQualificationFailureKind.DroneControlRange, failure.Kind);
                Assert.Null(failure.Attempt); Assert.Null(failure.ReadIndex); Assert.Null(failure.Capability);
                Assert.Null(failure.WeaponContext); Assert.Null(failure.ReloadContext);
                Assert.Empty(evaluation.CompletedRootIndices);
                Assert.All(evaluation.Results, r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
                if (explain) Assert.Empty(run.Explanation.Explanation!.Reads);
            }
            else
            {
                Assert.Null(result.Failure); Assert.True(result.PermitsUserReads);
                var bay = Assert.IsType<EveOrdinaryEmptyDroneBay>(result.DroneBay);
                foreach (var analysis in new[] { fixture.Observed["Analysis"], fixture.Observed["CompileAnalysis"],
                             fixture.Observed["Compile"]!["Analysis"] })
                {
                    var expected = analysis!["DroneBay"]!;
                    Assert.Equal(expected["MaximumActive"]!.GetValue<int>(), bay.MaximumActive);
                    Bits(expected["CapacityCubicMeters"], bay.CapacityCubicMeters);
                    Bits(expected["BandwidthMegabitsPerSecond"], bay.BandwidthMegabitsPerSecond);
                    Bits(expected["ControlRangeMeters"], bay.ControlRangeMeters);
                }
                Assert.Equal(new[] { 0, 1, 2 }, evaluation.CompletedRootIndices);
                Assert.All(evaluation.Results, r => Assert.Equal(StaticQueryStatus.Success, r.Status));
            }
        }
        OutputModelAssertions.Check(run);
        Assert.Equal(run.Value.Qualification!.Reads.Select(r => (r.Key, r.ValueBits, r.PlanOrdinal)),
            run.Explanation.Qualification!.Reads.Select(r => (r.Key, r.ValueBits, r.PlanOrdinal)));
    }

    internal static void Local(ApprovedEmptyDroneBayFixture fixture, EveOrdinaryQualificationResult result)
    { Prefix(fixture, result); Sources(fixture, result); Reads(fixture, result); }

    private static void Prefix(ApprovedEmptyDroneBayFixture fixture, EveOrdinaryQualificationResult result)
    {
        var resources = fixture.Prefix["Resources"]!.AsArray();
        Assert.Equal(resources.Select(r => r!["Id"]!.GetValue<string>()), result.Resources.Select(r => r.Id));
        for (var i = 0; i < resources.Count; i++)
        {
            var expected = resources[i]!; var actual = result.Resources[i];
            Assert.Equal(expected["Unit"]!.GetValue<string>(), actual.Unit);
            Bits(expected["Used"], actual.Used); Bits(expected["Capacity"], actual.Capacity);
            Bits(expected["Remaining"], actual.Remaining);
            Assert.Equal(expected["WithinCapacity"]!.GetValue<bool>(), actual.WithinCapacity);
        }
        ApprovedEmptyDroneBayWeapons.Check(fixture.Prefix["Weapons"]!.AsObject(), result);
    }

    private static void Reads(ApprovedEmptyDroneBayFixture fixture, EveOrdinaryQualificationResult result)
    {
        var roots = result.Plan.RootPlan.Roots;
        Assert.Equal(new[] { "pilot/352", "ship/283", "ship/1271", "pilot/458", "ship/283", "ship/1271" },
            roots.TakeLast(6).Select(r => r.ItemId + "/" + r.AttributeId));
        var expectedCount = fixture.Rejected ? 4 : 6;
        Assert.Equal(roots.Count - (6 - expectedCount), result.Reads.Count);
        var suffix = result.Reads.Skip(roots.Count - 6).ToArray(); Assert.Equal(expectedCount, suffix.Length);
        Assert.Equal(new int?[] { null, 9, 128, 1, 9, 128 }.Take(expectedCount),
            suffix.Select(r => r.Source.Definition.UnitId));
        Assert.Equal(ApprovedEmptyDroneBayFixture.Bits(fixture.Count), suffix[0].ValueBits!.Value.ToString("x16"));
        Assert.Equal(ApprovedEmptyDroneBayFixture.Bits(fixture.Range), suffix[3].ValueBits!.Value.ToString("x16"));
        for (var i = 0; i < suffix.Length; i++)
        {
            Assert.Equal(roots.Count - 6 + i, suffix[i].ReadIndex);
            Assert.Equal(roots.Count - 6 + i, suffix[i].PlanOrdinal);
            Assert.Equal(roots[roots.Count - 6 + i].Key, suffix[i].Key);
        }
        foreach (var resource in result.Resources.Where(r => r.Id is "activeDrones" or "droneBay"
                     or "droneBandwidth"))
            Assert.Same(suffix[resource.Id == "activeDrones" ? 0 : resource.Id == "droneBay" ? 1 : 2],
                Assert.Single(resource.Sources));
        if (fixture.Rejected) return;
        var bay = result.DroneBay!;
        Assert.Same(suffix[0], bay.CountRead); Assert.Same(suffix[3], bay.RangeRead);
        Assert.Same(suffix[4], bay.CapacityRead); Assert.Same(suffix[5], bay.BandwidthRead);
        Assert.Equal(4, bay.Reads.Count);
        var indices = new[] { 0, 3, 4, 5 };
        for (var i = 0; i < indices.Length; i++) Assert.Same(suffix[indices[i]], bay.Reads[i]);
        Assert.Throws<NotSupportedException>(() => ((IList<EveNativeQualificationRead>)bay.Reads).Clear());
        for (var i = 1; i <= 2; i++)
        {
            Assert.NotSame(suffix[i], suffix[i + 3]); Assert.Equal(suffix[i].Slot, suffix[i + 3].Slot);
            Assert.Equal(suffix[i].ValueBits, suffix[i + 3].ValueBits);
            Assert.Same(suffix[i].Source.Item, suffix[i + 3].Source.Item);
            Assert.Same(suffix[i].Source.Definition, suffix[i + 3].Source.Definition);
            Assert.Same(suffix[i].Source.BaseSource, suffix[i + 3].Source.BaseSource);
            Assert.Equal(suffix[i].ReadIndex + 3, suffix[i + 3].ReadIndex);
        }
    }

    private static void Sources(ApprovedEmptyDroneBayFixture fixture, EveOrdinaryQualificationResult result)
    {
        var plan = result.Plan.InstancePlan;
        Assert.Equal(StaticDataFixture.Hash(fixture.Input), plan.InputSha256);
        Assert.Equal(StaticDataFixture.Hash(fixture.Files.ManifestBytes), plan.Binding.ManifestSha256);
        var files = fixture.Files.Content.ToDictionary(p => p.Key, p =>
            (Lines: StaticDataFixture.Lines(p.Value), p.Value.Length,
                Sha: StaticDataFixture.Hash(p.Value), Blob: StaticDataFixture.Blob(p.Value)), StringComparer.Ordinal);
        foreach (var record in plan.Data.Records)
            foreach (var source in record.Sources)
            {
                var file = files[source.File.Path];
                Assert.Equal(file.Length, source.File.Bytes);
                Assert.Equal(file.Sha, source.File.Sha256);
                Assert.Equal(file.Blob, source.File.GitBlob);
                Assert.Equal(file.Lines[source.Line - 1], source.RawLine);
                Assert.Equal(record.Id, JsonNode.Parse(source.RawLine)!["_key"]!.GetValue<int>());
                Assert.Equal(source.RawLine, source.Raw.GetRawText());
            }
        foreach (var read in result.Reads)
        {
            Assert.Same(plan.Instances.Single(i => i.Id == read.Key.Item), read.Source.Item);
            Assert.Same(plan.Definitions.Single(d => d.Record.Id == read.Key.Attribute), read.Source.Definition);
            read.Source.Item.Attributes.TryGetValue(read.Key.Attribute, out var explicitValue);
            Assert.Same(explicitValue, read.Source.ExplicitValue);
            Assert.Same(explicitValue?.Source ?? (read.Source.Definition.DefaultValue.HasValue
                ? read.Source.Definition.Record : null), read.Source.BaseSource);
        }
    }

    internal static void Bits(JsonNode? expected, double actual)
        => Assert.Equal(expected!.GetValue<string>(), ApprovedEmptyDroneBayFixture.Bits(actual));
}
