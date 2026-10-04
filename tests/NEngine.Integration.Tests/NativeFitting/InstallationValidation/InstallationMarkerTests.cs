using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.InstallationValidation;

public sealed class InstallationMarkerTests
{
    [Theory]
    [InlineData("rifter-example-skills", 31680)]
    [InlineData("caracal-heavy-example-skills", 34268)]
    public void OriginalBaselinesAndTwoRealRigs(string name, int type)
    {
        var request = InstallationFixture.Request(name);
        using (var baseline = new EffectFixture(new StaticDataFixture(), request))
        {
            var result = InstallationFixture.Compare(baseline, request);
            Assert.Equal(request["items"]!.AsArray().Count, result.Slots.Count);
        }
        InstallationFixture.Rig(request, type, true);
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        var actual = InstallationFixture.Compare(fixture, request);
        var rig = actual.Slots.Last();
        Assert.Equal(EveInstallationSlot.Rig, rig.Slot); Assert.Equal(1137, rig.CapacityAttributeId);
    }

    [Theory]
    [InlineData(12, EveInstallationSlot.High, 14)]
    [InlineData(13, EveInstallationSlot.Mid, 13)]
    [InlineData(11, EveInstallationSlot.Low, 12)]
    [InlineData(2663, EveInstallationSlot.Rig, 1137)]
    public void FourOriginalMappings(int marker, EveInstallationSlot slot, int capacity)
    {
        var request = InstallationFixture.Request();
        if (slot == EveInstallationSlot.Mid)
        {
            request["items"]!.AsArray().Add(new JsonObject
                { ["id"] = "mid1", ["typeId"] = 377, ["slotIndex"] = 0 });
            foreach (var skill in new[] { "3425", "3413", "3402" }) request["skills"]![skill] = 5;
        }
        if (slot == EveInstallationSlot.Rig) InstallationFixture.Rig(request, 31680, true);
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        var actual = InstallationFixture.Compare(fixture, request);
        var matches = actual.Slots.Where(s => s.MarkerReference.EffectId == marker).ToArray();
        Assert.NotEmpty(matches);
        Assert.All(matches, s => { Assert.Equal(slot, s.Slot); Assert.Equal(capacity, s.CapacityAttributeId); });
    }

    [Theory]
    [InlineData(false, false, false)] [InlineData(true, false, false)]
    [InlineData(false, true, false)] [InlineData(true, true, false)]
    [InlineData(false, false, true)] [InlineData(true, false, true)]
    public void OccupancyUsesOriginalIndexRegardlessOfOnlineOrOrder(bool offline, bool reverse, bool omit)
    {
        var request = InstallationFixture.Request(); var items = request["items"]!.AsArray();
        for (var i = 0; i < 3; i++)
        {
            items[i]!["slotIndex"] = 0;
            if (omit) items[i]!.AsObject().Remove("slotIndex");
        }
        items[0]!["online"] = !offline; items[0]!["id"] = "module.gun1";
        if (reverse)
        {
            var rows = items.Select(i => i!.DeepClone()).Reverse().ToArray(); items.Clear();
            foreach (var row in rows) items.Add(row);
        }
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        var actual = InstallationFixture.Compare(fixture, request);
        Assert.Equal(4, actual.Slots.Count); // low index zero is independent of high index zero.
        Assert.Equal(2, actual.Diagnostics.Count);
        Assert.Equal(reverse ? new[] { "gun2", "module.gun1" } : new[] { "gun2", "gun3" },
            actual.Diagnostics.Select(d => d.InstanceId));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void ActiveAndHotDoNotChangeOccupancy(bool hot)
    {
        var request = InstallationFixture.Request();
        request["items"]![0]!["active"] = true; request["items"]![0]!["overheated"] = hot;
        request["items"]![1]!["slotIndex"] = 0;
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        Assert.Single(InstallationFixture.Compare(fixture, request).Diagnostics);
    }

    [Theory]
    [InlineData(false, false)] [InlineData(true, false)] [InlineData(false, true)] [InlineData(true, true)]
    public void RigOccupancyPrecedesOfflineAndRetainsBothDescriptions(bool firstOffline, bool secondOffline)
    {
        var request = InstallationFixture.Request();
        InstallationFixture.Rig(request, 31680, !firstOffline);
        InstallationFixture.Rig(request, 31680, !secondOffline, "rig2");
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        var actual = InstallationFixture.Compare(fixture, request);
        var expected = new List<string>();
        if (firstOffline) expected.Add("RIG_OFFLINE");
        expected.Add("SLOT_OCCUPIED");
        if (secondOffline) expected.Add("RIG_OFFLINE");
        Assert.Equal(expected, actual.Diagnostics.Select(d => d.Code)); Assert.Equal(6, actual.Slots.Count);
    }

    [Fact]
    public void UncheckedRigSizeRemainsARealReferenceError()
    {
        var request = InstallationFixture.Request(); InstallationFixture.Rig(request, 34268, true);
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        Assert.True(InstallationFixture.Compare(fixture, request, "RIG_SIZE").Succeeded);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void ZeroOrMultipleMarkersRetainEveryErrorAndLaterLegalSlots(bool multiple)
    {
        var files = InstallationFixture.ChangeDogma(484, row =>
        {
            var effects = row["dogmaEffects"]!.AsArray();
            if (multiple) effects.Add(new JsonObject { ["effectID"] = 13, ["isDefault"] = false });
            else effects.Remove(effects.Single(e => e!["effectID"]!.GetValue<int>() == 12));
        });
        var request = InstallationFixture.Request();
        InstallationFixture.Rig(request, 31680, false);
        using var fixture = new EffectFixture(files, request);
        var actual = InstallationFixture.Compare(fixture, request);
        Assert.Equal(new[] { "SLOT_UNSUPPORTED", "SLOT_UNSUPPORTED", "SLOT_UNSUPPORTED", "RIG_OFFLINE" },
            actual.Diagnostics.Select(d => d.Code));
        Assert.Equal(new[] { "gyro1", "rig1" }, actual.Slots.Select(s => s.Origin.InstanceId));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void MissingDogmaIsTypedDataFailureAndDoesNotStopLaterModules(bool offline)
    {
        var request = InstallationFixture.Request(); request["items"]![0]!["online"] = !offline;
        InstallationFixture.Rig(request, 31680, false);
        using var fixture = new EffectFixture(InstallationFixture.ChangeDogma(484, null), request);
        var actual = EveOrdinaryInstallationValidation.Validate(fixture.Plan);
        Assert.False(actual.Succeeded); Assert.Equal(4, actual.Diagnostics.Count);
        Assert.All(actual.Diagnostics.Take(3), d =>
        {
            Assert.Equal(EveInstallationDiagnosticKind.DataMissing, d.Kind);
            Assert.Equal("SDE_RECORD_MISSING", d.Code); Assert.Equal("typeDogma:484", d.Message);
            Assert.Null(d.Details); Assert.Null(d.Origin.TypeDogma);
        });
        Assert.Equal("RIG_OFFLINE", actual.Diagnostics[3].Code); Assert.Equal(2, actual.Slots.Count);
        InstallationFixture.Origins(fixture, actual);
    }
}
