using System.Collections;
using System.Reflection;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneResourceQualification;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayQualification;

public sealed class EmptyDroneBayOwnershipTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Reload_skip_keeps_actual_suffix_indices_sources_signed_zero_and_closed_interleaved_bay(bool explain)
    {
        var mixed = new MixedTailCase("skip", Target56: true, GunCapacity: 0);
        var files = EmptyDroneBayFixture.Files("negative-zero", mixed); var input = EmptyDroneBayFixture.Input(mixed);
        var plan = EmptyDroneBayFixture.Plan(EmptyDroneBayFixture.Instances(files, input));
        var query = EmptyDroneBayFixture.Query(plan);
        var first = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var second = explain ? query.BeginQualifiedExplanation() : query.BeginQualifiedEvaluation();
        var result = EveOrdinaryQualification.Consume(plan, first); Assert.Empty(second.Reads);
        Assert.True(result.PermitsUserReads); EmptyDroneBayQualificationTests.BayReferences(result);
        EmptyDroneBayQualificationTests.Sources(result, files, input);
        var bay = result.DroneBay!; var reads = result.Reads.ToArray(); var bayReads = bay.Reads.ToArray();
        Assert.Equal("ONE_CHARGE_PER_ACTIVATION_REQUIRED", result.CompletedWeaponTails[0].Reason);
        Assert.Null(result.CompletedWeaponTails[0].Reload);
        Assert.Equal(plan.RootPlan.Roots.Count - 3, result.Reads.Count);
        var suffix = result.Reads.TakeLast(6).ToArray();
        for (var i = 0; i < suffix.Length; i++)
        {
            Assert.Equal(plan.RootPlan.Roots.Count - 6 + i, suffix[i].PlanOrdinal);
            Assert.Equal(suffix[i].PlanOrdinal - 3, suffix[i].ReadIndex);
            Assert.Equal(long.MinValue, suffix[i].ValueBits);
        }
        Assert.Equal(0, bay.MaximumActive); StaticDataFixture.Bits(-0.0, bay.ControlRangeMeters);
        StaticDataFixture.Bits(-0.0, bay.CapacityCubicMeters);
        StaticDataFixture.Bits(-0.0, bay.BandwidthMegabitsPerSecond);
        Assert.Throws<NotSupportedException>(() => ((IList)bay.Reads).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList)result.Reads).Clear());
        var other = EveOrdinaryQualification.Consume(plan, second);
        Assert.NotSame(bay, other.DroneBay); Assert.NotSame(result.Reads, other.Reads);
        for (var i = 0; i < 4; i++)
        { Assert.NotSame(bay.Reads[i], other.DroneBay!.Reads[i]); Assert.Same(bayReads[i], bay.Reads[i]); }
        if (explain)
        {
            var replay = first.CompleteUserExplanation(true); Assert.Equal(3, replay.Reads.Count);
            Assert.Same(replay, first.CompleteUserExplanation(true));
            Assert.DoesNotContain(replay.Events, e => e.Key.Item == "module.z.gun.20"
                && e.Key.Attribute is 38 or 1795);
            foreach (var read in suffix)
            {
                var slot = replay.Slots.Single(s => s.Key == read.Key);
                Assert.Same(read.Source.Item, slot.Item); Assert.Same(read.Source.Definition, slot.Definition);
                Assert.Same(read.Source.BaseSource, slot.BaseSource);
                StaticDataFixture.Bits(read.Value, slot.ReplaySlot.Value);
            }
            second.CompleteUserExplanation(true);
        }
        else
        { EmptyDroneBayFixture.Close(first, false, true, 3); EmptyDroneBayFixture.Close(second, false, true, 3); }
        Assert.Equal(reads, result.Reads); Assert.Equal(bayReads, bay.Reads);
        Assert.False(first.HasNextQualificationRoot);
    }

    [Fact]
    public void Public_bay_contract_and_appended_enum_positions_are_fixed()
    {
        var type = typeof(EveOrdinaryEmptyDroneBay);
        Assert.True(type.IsPublic); Assert.True(type.IsSealed); Assert.Empty(type.GetConstructors());
        Assert.Equal(new[] { "CapacityCubicMeters", "BandwidthMegabitsPerSecond", "MaximumActive",
            "ControlRangeMeters", "CountRead", "RangeRead", "CapacityRead", "BandwidthRead", "Reads" },
            type.GetProperties().Select(p => p.Name));
        Assert.All(type.GetProperties(), p => { Assert.True(p.CanRead); Assert.False(p.CanWrite); });
        Assert.Equal(typeof(int), type.GetProperty("MaximumActive")!.PropertyType);
        foreach (var name in new[] { "CapacityCubicMeters", "BandwidthMegabitsPerSecond", "ControlRangeMeters" })
            Assert.Equal(typeof(double), type.GetProperty(name)!.PropertyType);
        Assert.Equal(Enumerable.Range(0, 7), Enum.GetValues<EveOrdinaryQualificationScope>().Select(v => (int)v));
        Assert.Equal(Enumerable.Range(0, 13),
            Enum.GetValues<EveOrdinaryQualificationFailureKind>().Select(v => (int)v));
        Assert.Equal(12, (int)EveOrdinaryQualificationFailureKind.DroneControlRange);
        Assert.Equal(6, (int)EveOrdinaryQualificationScope
            .SlotCapacityRigSizeHardpointsGroupsCpuPowergridCalibrationConventionalWeaponTailsAndEmptyDroneBay);
        Assert.DoesNotContain(typeof(EveOrdinaryQualificationPlan).GetProperties(), p => p.Name == "EmptyDroneBay");
        Assert.Equal(6, typeof(EveOrdinaryQualificationFailure).GetMethod("Deconstruct")!.GetParameters().Length);
    }

    [Fact]
    public void Old_internal_constructor_chains_keep_flags_false_and_null_bay()
    {
        var instances = EmptyDroneBayFixture.Instances(EmptyDroneBayFixture.Files());
        var plan = EmptyDroneFixture.Plan(instances);
        object?[] args = [plan.Application, plan.RootPlan, plan.RigSize, 0, plan.GroupPlan,
            plan.WeaponPlan, plan.FlightPlan, plan.TailPlan, false];
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        foreach (var constructor in typeof(EveOrdinaryQualificationPlan).GetConstructors(flags)
            .Where(c => c.GetParameters().Length <= 9))
        {
            var old = (EveOrdinaryQualificationPlan)constructor
                .Invoke(args.Take(constructor.GetParameters().Length).ToArray());
            Assert.False((bool)typeof(EveOrdinaryQualificationPlan)
                .GetProperty("EmptyDroneBay", flags)!.GetValue(old)!);
        }
        object?[] results = [plan, null, new List<EveOrdinaryQualificationDiagnostic>(),
            new List<EveOrdinaryQualificationDiagnostic>(), new List<EveOrdinaryQualificationResource>(),
            Array.Empty<EveNativeQualificationRead>(), new List<EveOrdinaryCompletedWeaponCheck>(),
            new List<EveOrdinaryCompletedMissileFlight>(), new List<EveOrdinaryCompletedWeaponTail>()];
        foreach (var constructor in typeof(EveOrdinaryQualificationResult).GetConstructors(flags)
            .Where(c => c.GetParameters().Length <= 9))
        {
            var old = (EveOrdinaryQualificationResult)constructor
                .Invoke(results.Take(constructor.GetParameters().Length).ToArray());
            Assert.Null(old.DroneBay); Assert.Equal(5, (int)old.Scope);
        }
        var oldResult = EveOrdinaryQualification.Consume(plan,
            EmptyDroneFixture.Query(plan).BeginQualifiedEvaluation());
        Assert.Null(oldResult.DroneBay); Assert.DoesNotContain(oldResult.Reads, r => r.Key.Attribute == 458);
        var high = EmptyDroneBayFixture.Instances(EmptyDroneBayFixture.Files("count-intmax-plus-one"));
        var highPlan = EmptyDroneFixture.Plan(high);
        var highResult = EveOrdinaryQualification.Consume(highPlan,
            EmptyDroneFixture.Query(highPlan).BeginQualifiedEvaluation());
        Assert.True(highResult.PermitsUserReads); StaticDataFixture.Bits(2147483648d, highResult.Resources[5].Capacity);
        Assert.Null(highResult.DroneBay);
    }
}
