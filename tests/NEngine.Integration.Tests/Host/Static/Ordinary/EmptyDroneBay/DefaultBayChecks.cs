using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneResources;
using NEngine.Integration.Tests.Host.Static.Ordinary.Output;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneBayQualification;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.EmptyDroneBay;

internal static class DefaultBayChecks
{
    internal static readonly StaticAttributeQuery[] Users =
        [new("ship", 283), new("pilot", 458, true), new("pilot", 352, true)];

    internal static (StaticDataFixture Files, byte[] Input) Input(string name)
    {
        var mixed = MixedTailCases.All.Single(c => c.Id == (name == "skip" ? "final56-skip-raw1"
            : name == "tail" ? "first-reload-later-final" : "gun-missile"));
        return (EmptyDroneBayFixture.Files(name, mixed), EmptyDroneBayFixture.Input(mixed));
    }

    internal static OutputRun Run(StaticDataFixture files, byte[] input, string name,
        IReadOnlyList<StaticAttributeQuery>? users = null)
    {
        var run = EmptyDroneHostChecks.Run(new(files.Admit()), input, users ?? Users);
        Check(run, files, input, name);
        return run;
    }

    internal static void Check(OutputRun run, StaticDataFixture files, byte[] input, string name)
    {
        foreach (var explain in new[] { false, true })
        {
            var result = explain ? run.Explanation.Qualification! : run.Value.Qualification!;
            var evaluation = explain ? run.Explanation.Explanation!.Evaluation : run.Value.Evaluation!;
            Assert.Equal(6, (int)result.Scope);
            Assert.Equal(EmptyDroneBayFixture.Suffix, result.Plan.RootPlan.Roots.TakeLast(6));
            EmptyDroneBayQualificationTests.Sources(result, files, input);
            var blocked = name is "range-over" or "final-negative" or "count-over-final-negative"
                or "count-negative" or "bay-unit" or "bandwidth-negative" or "tail" or "context-negative";
            Assert.Equal(!blocked, result.PermitsUserReads);
            Assert.Equal(blocked ? EveNativeStaticState.QualificationRejected : EveNativeStaticState.Evaluated,
                explain ? run.Explanation.State : run.Value.State);
            if (blocked)
            {
                Assert.Null(result.DroneBay); Assert.Empty(evaluation.CompletedRootIndices);
                Assert.All(evaluation.Results, r => Assert.Equal(StaticQueryStatus.NotEvaluated, r.Status));
                if (explain) Assert.Empty(run.Explanation.Explanation!.Reads);
                var failure = result.Failure!;
                var range = name is "range-over" or "final-negative" or "count-over-final-negative"
                    or "context-negative";
                Assert.Equal(range ? "EVE_DRONE_CONTROL_RANGE" : name == "tail" ? "EVE_RELOAD_VOLUME"
                    : name == "count-negative" ? "EVE_DRONE_COUNT" : name == "bay-unit"
                        ? "EVE_UNIT" : "EVE_DRONE_VALUE", failure.Code);
                Assert.Null(failure.Details); Assert.Null(failure.Issues);
                if (range)
                {
                    Assert.Equal(EveOrdinaryQualificationFailureKind.DroneControlRange, failure.Kind);
                    Assert.Equal(EmptyDroneBayFixture.RangeMessage, failure.Message);
                    Assert.Null(failure.Attempt); Assert.Null(failure.ReadIndex); Assert.Null(failure.Capability);
                    Assert.Null(failure.WeaponContext); Assert.Null(failure.ReloadContext);
                    Assert.Equal(result.Plan.RootPlan.Roots.Count - 2, result.Reads.Count);
                    Assert.Equal(458, result.Reads[^1].Key.Attribute);
                    Assert.Equal(8, result.Resources.Count); Assert.Equal(2, result.CompletedWeaponTails.Count);
                    Assert.Equal(RangeBits(name), result.Reads[^1].ValueBits!.Value.ToString("x16"));
                }
                else
                {
                    Assert.DoesNotContain(result.Reads, r => r.Key.Attribute == 458);
                    if (name == "tail")
                        Assert.DoesNotContain(result.Reads, r => r.Key.Attribute is 352 or 283 or 1271);
                }
            }
            else
            {
                Assert.Null(result.Failure);
                var bay = Assert.IsType<EveOrdinaryEmptyDroneBay>(result.DroneBay);
                Assert.Equal(name == "count-intmax" ? int.MaxValue : name == "nonzero" ? 5 : 0,
                    bay.MaximumActive);
                StaticDataFixture.Bits(name == "nonzero" ? 12.5 : name == "negative-zero" ? -0d : 0d,
                    bay.CapacityCubicMeters);
                StaticDataFixture.Bits(name == "nonzero" ? 7.25 : name == "negative-zero" ? -0d : 0d,
                    bay.BandwidthMegabitsPerSecond);
                Assert.Equal(RangeBits(name), BitConverter.DoubleToInt64Bits(bay.ControlRangeMeters).ToString("x16"));
                EmptyDroneBayQualificationTests.BayReferences(result); ExplanationAssertions.ReadOnly(bay.Reads);
                var skipped = name == "skip" ? 3 : 0;
                Assert.Equal(result.Plan.RootPlan.Roots.Count - skipped, result.Reads.Count);
                var suffix = result.Reads.TakeLast(6).ToArray();
                Assert.Equal(new int?[] { null, 9, 128, 1, 9, 128 },
                    suffix.Select(r => r.Source.Definition.UnitId));
                for (var i = 0; i < suffix.Length; i++)
                {
                    var ordinal = result.Plan.RootPlan.Roots.Count - 6 + i;
                    Assert.Equal(ordinal - skipped, suffix[i].ReadIndex);
                    Assert.Equal(ordinal, suffix[i].PlanOrdinal ?? suffix[i].ReadIndex);
                }
            }
            var bytes = Bytes(run, explain);
            Assert.Equal((byte)'{', bytes[0]); Assert.Equal((byte)'}', bytes[^1]);
            using var json = JsonDocument.Parse(bytes);
            var ordinary = explain ? json.RootElement.GetProperty("result") : json.RootElement;
            var qualification = ordinary.GetProperty("qualification");
            Assert.Equal("droneBay", qualification.EnumerateObject().Last().Name);
            if (blocked) Assert.Equal(JsonValueKind.Null, qualification.GetProperty("droneBay").ValueKind);
            else
            {
                var bay = qualification.GetProperty("droneBay");
                Assert.Equal(RangeBits(name), bay.GetProperty("controlRangeMetersBits").GetString());
                Assert.Equal("finite", bay.GetProperty("controlRangeMetersClass").GetString());
                Assert.Equal(new[] { 352, 458, 283, 1271 }, bay.GetProperty("reads").EnumerateArray()
                    .Select(r => r.GetProperty("key").GetProperty("attributeId").GetInt32()));
            }
        }
        // Existing fixed schema checks every field, source, bit, null and sequence in both real results.
        OutputModelAssertions.Check(run);
    }

    internal static string RangeBits(string name) => name switch
    {
        "range-upper" => "41cdcd6500000000", "range-over" => "41cdcd6500000001",
        "final-zero" => "0000000000000000", "final-minus-zero" or "negative-zero" => "8000000000000000",
        "final-negative" or "count-over-final-negative" or "context-negative" => "bff0000000000000",
        _ => "40d3880000000000",
    };

    internal static byte[] Bytes(OutputRun run, bool explain)
        => explain ? EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation)
            : EveOrdinaryStaticOutput.Serialize(run.Value);
}
