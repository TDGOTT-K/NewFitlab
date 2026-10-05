using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayQualification;

public sealed class EmptyDroneBayQualificationTests
{
    [Theory]
    [InlineData("natural", "40d3880000000000", 0)]
    [InlineData("range-upper", "41cdcd6500000000", 0)]
    [InlineData("range-over", "41cdcd6500000001", 0)]
    [InlineData("count-intmax", "40d3880000000000", 2147483647)]
    [InlineData("count-intmax-plus-one", "40d3880000000000", 0)]
    [InlineData("final-zero", "0000000000000000", 0)]
    [InlineData("final-minus-zero", "8000000000000000", 0)]
    [InlineData("final-negative", "bff0000000000000", 0)]
    [InlineData("count-over-final-negative", "bff0000000000000", 0)]
    public void Frozen_public_entrances_establish_nine_boundaries_before_both_native_modes(
        string name, string rangeBits, int maximum)
    {
        var files = EmptyDroneBayFixture.Files(name); var input = EmptyDroneBayFixture.Input();
        using var fixture = new WeaponFixture(files, input);
        var rejected = name is "range-over" or "final-negative" or "count-over-final-negative";
        var overflow = name == "count-intmax-plus-one";
        var observed = EmptyDroneBayOracle.Observe(fixture, files, input, name);
        foreach (var original in new[] { observed.Analyze, observed.Compile })
        {
            if (rejected)
            {
                var error = Assert.IsType<EngineException>(original.Error);
                Assert.Equal("EVE_DRONE_CONTROL_RANGE", error.Code);
                Assert.Equal(EmptyDroneBayFixture.RangeMessage, error.Message);
                Assert.Null(error.Details); Assert.Null(error.Issues); Assert.Null(original.Analysis);
            }
            else if (overflow)
            {
                Assert.Equal(EmptyDroneBayFixture.OverflowMessage,
                    Assert.IsType<OverflowException>(original.Error).Message);
                Assert.Null(original.Analysis);
            }
            else
            {
                Assert.Null(original.Error);
                var bay = Assert.IsType<EveDroneBayProjection>(original.Analysis!.DroneBay);
                Assert.Equal(rangeBits, BitConverter.DoubleToInt64Bits(bay.ControlRangeMeters).ToString("x16"));
                Assert.Equal(maximum, bay.MaximumActive);
                StaticDataFixture.Bits(0, bay.CapacityCubicMeters);
                StaticDataFixture.Bits(0, bay.BandwidthMegabitsPerSecond);
            }
        }
        var plan = EmptyDroneBayFixture.Plan(fixture.Plan);
        var old = EmptyDroneFixture.Plan(fixture.Plan);
        Assert.Equal(old.RootPlan.Roots, plan.RootPlan.Roots.Take(old.RootPlan.Roots.Count));
        Assert.Equal(old.RootPlan.ReloadSpans, plan.RootPlan.ReloadSpans);
        Assert.Equal(EmptyDroneBayFixture.Suffix, plan.RootPlan.Roots.TakeLast(6));
        Assert.Equal(old.WeaponPlan!.Pairs.Select(p => (p.RootOffset, p.RootCount)),
            plan.WeaponPlan!.Pairs.Select(p => (p.RootOffset, p.RootCount)));
        Assert.Equal(old.TailPlan!.Pairs.Select(p => (p.RootOffset, p.RootCount)),
            plan.TailPlan!.Pairs.Select(p => (p.RootOffset, p.RootCount)));
        var query = EmptyDroneBayFixture.Query(plan);
        foreach (var explain in new[] { false, true })
        {
            var session = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
            Assert.Empty(session.Reads);
            if (overflow)
            {
                Assert.Equal(EmptyDroneBayFixture.OverflowMessage, Assert.Throws<OverflowException>(() =>
                    EveOrdinaryQualification.Consume(plan, session)).Message);
                Assert.Equal(plan.RootPlan.Roots.Count, session.Reads.Count);
                Assert.Equal(new[] { 352, 283, 1271, 458, 283, 1271 },
                    session.Reads.TakeLast(6).Select(r => r.Key.Attribute));
                Assert.False(session.IsCompleted);
                EmptyDroneBayFixture.Close(session, explain, false, 0); continue;
            }
            var result = EveOrdinaryQualification.Consume(plan, session);
            Assert.Equal(6, (int)result.Scope); Assert.False(session.IsCompleted);
            Assert.Equal(2, result.CompletedWeaponChecks.Count); Assert.Single(result.CompletedMissileFlights);
            Assert.Equal(2, result.CompletedWeaponTails.Count); Assert.Empty(result.Diagnostics);
            Assert.Empty(result.Warnings); Sources(result, files, input);
            Assert.Equal(new[] { "cpu", "powergrid", "calibration", "droneBay", "droneBandwidth",
                "activeDrones", "launcherHardpoints", "turretHardpoints" }, result.Resources.Select(r => r.Id));
            Assert.Equal(rangeBits, result.Reads.Single(r => r.Key.Attribute == 458).ValueBits!.Value.ToString("x16"));
            if (rejected)
            {
                Assert.Null(result.DroneBay); Assert.False(result.PermitsUserReads);
                var error = Assert.IsType<EveOrdinaryQualificationFailure>(result.Failure);
                Assert.Equal(12, (int)error.Kind); Assert.Equal("EVE_DRONE_CONTROL_RANGE", error.Code);
                Assert.Equal(EmptyDroneBayFixture.RangeMessage, error.Message);
                Assert.Null(error.Details); Assert.Null(error.Issues); Assert.Null(error.ReadIndex);
                Assert.Null(error.Attempt); Assert.Null(error.Capability);
                Assert.Null(error.WeaponContext); Assert.Null(error.ReloadContext);
                Assert.Equal(plan.RootPlan.Roots.Count - 2, result.Reads.Count);
                Assert.Equal(458, result.Reads[^1].Key.Attribute);
            }
            else
            {
                Assert.Null(result.Failure); Assert.True(result.PermitsUserReads);
                Assert.Equal(plan.RootPlan.Roots.Count, result.Reads.Count);
                var bay = Assert.IsType<EveOrdinaryEmptyDroneBay>(result.DroneBay);
                Assert.Equal(maximum, bay.MaximumActive);
                var expectedBay = observed.Analyze.Analysis!.DroneBay!;
                StaticDataFixture.Bits(expectedBay.CapacityCubicMeters, bay.CapacityCubicMeters);
                StaticDataFixture.Bits(expectedBay.BandwidthMegabitsPerSecond,
                    bay.BandwidthMegabitsPerSecond);
                StaticDataFixture.Bits(expectedBay.ControlRangeMeters, bay.ControlRangeMeters);
                for (var i = 0; i < result.Resources.Count; i++)
                {
                    var expected = observed.Analyze.Analysis.Resources[i]; var row = result.Resources[i];
                    Assert.Equal(expected.Id, row.Id); Assert.Equal(expected.Unit, row.Unit);
                    StaticDataFixture.Bits(expected.Used, row.Used);
                    StaticDataFixture.Bits(expected.Capacity, row.Capacity);
                    StaticDataFixture.Bits(expected.Remaining, row.Remaining);
                    Assert.Equal(expected.WithinCapacity, row.WithinCapacity);
                }
                BayReferences(result);
            }
            EmptyDroneBayFixture.Close(session, explain, result.PermitsUserReads, rejected ? 0 : 3);
        }
    }

    internal static void BayReferences(EveOrdinaryQualificationResult result)
    {
        var bay = Assert.IsType<EveOrdinaryEmptyDroneBay>(result.DroneBay);
        var suffix = result.Reads.TakeLast(6).ToArray();
        Assert.Equal(EmptyDroneBayFixture.Suffix.Select(r => r.Key), suffix.Select(r => r.Key));
        Assert.Same(suffix[0], bay.CountRead); Assert.Same(suffix[3], bay.RangeRead);
        Assert.Same(suffix[4], bay.CapacityRead); Assert.Same(suffix[5], bay.BandwidthRead);
        Assert.Equal(new[] { bay.CountRead, bay.RangeRead, bay.CapacityRead, bay.BandwidthRead }, bay.Reads);
        for (var i = 0; i < 4; i++) Assert.Same(new[] { suffix[0], suffix[3], suffix[4], suffix[5] }[i], bay.Reads[i]);
        Assert.Equal(suffix[1].Slot, suffix[4].Slot); Assert.Equal(suffix[2].Slot, suffix[5].Slot);
        Assert.NotSame(suffix[1], suffix[4]); Assert.NotSame(suffix[2], suffix[5]);
        Assert.Same(suffix[1].Source.Item, suffix[4].Source.Item);
        Assert.Same(suffix[1].Source.Definition, suffix[4].Source.Definition);
        Assert.Same(suffix[1].Source.BaseSource, suffix[4].Source.BaseSource);
        Assert.Same(suffix[2].Source.Item, suffix[5].Source.Item);
        Assert.Same(suffix[2].Source.Definition, suffix[5].Source.Definition);
        Assert.Same(suffix[2].Source.BaseSource, suffix[5].Source.BaseSource);
        Assert.Equal(suffix[1].ReadIndex + 3, suffix[4].ReadIndex);
        Assert.Equal(suffix[2].ReadIndex + 3, suffix[5].ReadIndex);
        StaticDataFixture.Bits(bay.RangeRead.Value, bay.ControlRangeMeters);
        StaticDataFixture.Bits(bay.CapacityRead.Value, bay.CapacityCubicMeters);
        StaticDataFixture.Bits(bay.BandwidthRead.Value, bay.BandwidthMegabitsPerSecond);
        foreach (var row in result.Resources.Where(r => r.Id is "droneBay" or "droneBandwidth" or "activeDrones"))
        {
            var source = Assert.Single(row.Sources);
            Assert.Same(row.Id == "droneBay" ? suffix[1] : row.Id == "droneBandwidth" ? suffix[2] : suffix[0], source);
            StaticDataFixture.Bits(0, row.Used); StaticDataFixture.Bits(source.Value, row.Capacity);
        }
    }

    internal static void Sources(EveOrdinaryQualificationResult result, StaticDataFixture files, byte[] input)
    {
        var instances = result.Plan.InstancePlan; WeaponSourceAssertions.Verify(instances, files, input);
        for (var i = 0; i < result.Reads.Count; i++)
        {
            var read = result.Reads[i]; var source = read.Source;
            Assert.Equal(i, read.ReadIndex);
            Assert.Same(instances.Instances.Single(x => x.Id == read.Key.Item), source.Item);
            Assert.Same(instances.Definitions.Single(x => x.Record.Id == read.Key.Attribute), source.Definition);
            Assert.Equal(source.Definition.UnitId, source.Unit?.Record.Id);
            if (source.Definition.UnitId.HasValue)
                Assert.Same(instances.Data.Units.Single(x => x.Record.Id == source.Definition.UnitId), source.Unit);
            source.Item.Attributes.TryGetValue(read.Key.Attribute, out var explicitValue);
            Assert.Same(explicitValue, source.ExplicitValue);
            Assert.Equal(explicitValue?.Origin ?? (source.Definition.DefaultValue.HasValue
                ? "declared_dogma_default" : null), source.Origin);
            Assert.Same(explicitValue?.Source ?? (source.Definition.DefaultValue.HasValue
                ? source.Definition.Record : null), source.BaseSource);
            var edges = result.Plan.Application.Plan!.Expansions.SelectMany(e => e.Edges)
                .Where(e => e.TargetId == read.Key.Item && e.TargetAttribute == read.Key.Attribute).ToArray();
            Assert.Equal(edges, source.Modifiers.Select(m => m.Edge));
            foreach (var modifier in source.Modifiers)
            {
                var expansion = result.Plan.Application.Plan.Expansions[modifier.SelectionIndex];
                Assert.Same(expansion.EffectSource, modifier.EffectSource);
                Assert.Contains(modifier.Edge, expansion.Edges);
                Assert.Equal(expansion.SourceId, modifier.Selection.SourceId);
                Assert.Equal(expansion.EffectId, modifier.Selection.EffectId);
            }
        }
    }
}
