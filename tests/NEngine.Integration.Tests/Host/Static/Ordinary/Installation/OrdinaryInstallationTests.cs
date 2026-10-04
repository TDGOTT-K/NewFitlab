using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.InstallationValidation;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Ordinary.Installation;

public sealed class OrdinaryInstallationTests
{
    [Theory]
    [InlineData(false, false, false)] [InlineData(true, false, false)]
    [InlineData(false, true, false)] [InlineData(true, true, false)]
    [InlineData(false, false, true)] [InlineData(true, false, true)]
    public void OccupancyRejectsOnlineAndOfflineInOriginalInputOrder(bool offline, bool reverse, bool omit)
    {
        var request = InstallationFixture.Request(); var items = request["items"]!.AsArray();
        for (var i = 0; i < 3; i++)
        {
            items[i]!["slotIndex"] = 0;
            if (omit) items[i]!.AsObject().Remove("slotIndex");
        }
        items[0]!["online"] = !offline; items[0]!["id"] = "module.gun1";
        if (reverse) request["items"] = new JsonArray(items.Reverse().Select(i => i!.DeepClone()).ToArray());
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        foreach (var app in InstallationHostAssertions.Compare(fixture, request, true))
        {
            Assert.Equal(4, app.InstallationValidation!.Slots.Count);
            Assert.Equal(reverse ? new[] { "gun2", "module.gun1" } : new[] { "gun2", "gun3" },
                app.InstallationValidation.Diagnostics.Select(d => d.InstanceId));
        }
        var old = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        Assert.True(old.Succeeded); Assert.Null(old.InstallationValidation);
    }

    [Theory]
    [InlineData(false, false)] [InlineData(true, false)] [InlineData(false, true)] [InlineData(true, true)]
    public void DuplicateRigsKeepOfflineDiagnosticOrderAndBothSlots(bool firstOffline, bool secondOffline)
    {
        var request = InstallationFixture.Request();
        InstallationFixture.Rig(request, 31680, !firstOffline);
        InstallationFixture.Rig(request, 31680, !secondOffline, "rig2");
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        foreach (var app in InstallationHostAssertions.Compare(fixture, request, true))
        {
            var codes = new List<string>();
            if (firstOffline) codes.Add("RIG_OFFLINE");
            codes.Add("SLOT_OCCUPIED");
            if (secondOffline) codes.Add("RIG_OFFLINE");
            Assert.Equal(codes, app.InstallationValidation!.Diagnostics.Select(d => d.Code));
            Assert.Equal(6, app.InstallationValidation.Slots.Count);
        }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void EveryUnsupportedMarkerIsPreservedBeforeLaterOfflineRig(bool multiple)
    {
        var files = InstallationFixture.ChangeDogma(484, row =>
        {
            var effects = row["dogmaEffects"]!.AsArray();
            if (multiple) effects.Add(new JsonObject { ["effectID"] = 13, ["isDefault"] = false });
            else effects.Remove(effects.Single(e => e!["effectID"]!.GetValue<int>() == 12));
        });
        var request = InstallationFixture.Request(); InstallationFixture.Rig(request, 31680, false);
        using var fixture = new EffectFixture(files, request);
        foreach (var app in InstallationHostAssertions.Compare(fixture, request, true))
        {
            Assert.Equal(new[] { "SLOT_UNSUPPORTED", "SLOT_UNSUPPORTED", "SLOT_UNSUPPORTED", "RIG_OFFLINE" },
                app.InstallationValidation!.Diagnostics.Select(d => d.Code));
            Assert.Equal(new[] { "gyro1", "rig1" }, app.InstallationValidation.Slots.Select(s => s.Origin.InstanceId));
        }
    }

    [Theory]
    [InlineData(31680)] [InlineData(34268)]
    public void CrossSlotIndexZeroSucceedsWithoutClaimingRigSizeEligibility(int rig)
    {
        var request = InstallationFixture.Request(); InstallationFixture.Rig(request, rig, true);
        using var fixture = new EffectFixture(new StaticDataFixture(), request);
        foreach (var app in InstallationHostAssertions.Compare(fixture, request, false,
            rig == 34268 ? ["RIG_SIZE"] : []))
        {
            Assert.True(app.InstallationValidation!.Succeeded); Assert.Equal(5, app.InstallationValidation.Slots.Count);
            Assert.Equal(new[] { EveInstallationSlot.High, EveInstallationSlot.Low, EveInstallationSlot.Rig },
                app.InstallationValidation.Slots.Where(s => s.SlotIndex == 0).Select(s => s.Slot));
        }
    }
}
