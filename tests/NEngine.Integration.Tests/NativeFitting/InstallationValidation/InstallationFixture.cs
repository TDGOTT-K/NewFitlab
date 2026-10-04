using System.Collections;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.InstallationValidation;

internal static class InstallationFixture
{
    internal static JsonObject Request(string name = "rifter-example-skills")
        => JsonNode.Parse(new InstanceFixture().Request(name))!.AsObject();

    // Alter only the requested row, preserving every other raw line and file byte.
    internal static StaticDataFixture ChangeDogma(int type, Action<JsonObject>? change)
    {
        var files = new StaticDataFixture();
        foreach (var path in files.Content.Keys.ToArray())
        {
            if (!path.EndsWith("/typeDogma.jsonl", StringComparison.Ordinal)) continue;
            var raw = System.Text.Encoding.UTF8.GetString(files.Content[path]);
            var lines = raw.Split('\n');
            var changed = false;
            for (var i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var row = JsonNode.Parse(lines[i])!.AsObject();
                if (row["_key"]!.GetValue<int>() != type) continue;
                if (change is null) lines[i] = "";
                else { change(row); lines[i] = row.ToJsonString(); }
                changed = true;
            }
            if (changed) files.Content[path] = System.Text.Encoding.UTF8.GetBytes(string.Join('\n', lines));
        }
        return files;
    }

    internal static void Rig(JsonObject request, int type, bool online, string id = "rig1")
        => request["items"]!.AsArray().Add(new JsonObject
        { ["id"] = id, ["typeId"] = type, ["slotIndex"] = 0, ["online"] = online });

    internal static EveInstallationValidationResult Compare(EffectFixture fixture, JsonObject request,
        params string[] otherErrors)
    {
        var expected = new EveFitting(fixture.Store, useAnalysisCache: false)
            .Analyze(Wire.Parse<EveFitRequest>(request.ToJsonString()));
        Assert.True(expected.StaticCoverageComplete);
        Assert.Empty(expected.Warnings);
        var actual = EveOrdinaryInstallationValidation.Validate(fixture.Plan);
        var related = expected.Errors.Where(e => e.Code is "SLOT_UNSUPPORTED" or "SLOT_OCCUPIED" or "RIG_OFFLINE")
            .ToArray();
        Assert.Equal(otherErrors, expected.Errors.Except(related).Select(e => e.Code));
        Assert.Equal(related.Length, actual.Diagnostics.Count);
        Assert.Equal(related.Length == 0, actual.Succeeded);
        for (var i = 0; i < related.Length; i++)
        {
            var e = related[i]; var a = actual.Diagnostics[i];
            Assert.Equal(e.Code, a.Code); Assert.Equal(e.Message, a.Message);
            Assert.Equal(e.InstanceId, a.InstanceId);
            Assert.Equal(e.Code switch
            {
                "SLOT_UNSUPPORTED" => EveInstallationDiagnosticKind.SlotUnsupported,
                "SLOT_OCCUPIED" => EveInstallationDiagnosticKind.SlotOccupied,
                _ => EveInstallationDiagnosticKind.RigOffline,
            }, a.Kind);
            if (e.Details is null) Assert.Null(a.Details);
            else
            {
                Assert.NotNull(a.Details);
                Assert.Equal(e.Details.FieldPath, a.Details.FieldPath);
                Assert.Equal(e.Details.TypeId, a.Details.TypeId);
                Assert.Equal(e.Details.InstanceId, a.Details.InstanceId);
                Assert.Equal(e.Details.ResourceId, a.Details.ResourceId);
                Assert.Equal(e.Details.Used, a.Details.Used); Assert.Equal(e.Details.Limit, a.Details.Limit);
                Assert.Equal(e.Details.SkillTypeId, a.Details.SkillTypeId);
                Assert.Null(e.Details.Dependencies); Assert.Null(a.Details.Dependencies);
            }
        }
        Origins(fixture, actual);
        return actual;
    }

    internal static void Origins(EffectFixture fixture, EveInstallationValidationResult result)
    {
        Assert.Same(fixture.Plan, result.Instances);
        foreach (var origin in result.Slots.Select(s => s.Origin).Concat(result.Diagnostics.Select(d => d.Origin)))
        {
            Assert.Same(fixture.Plan.Instances[origin.InstanceIndex], origin.Module);
            Assert.Same(fixture.Plan.Instances.Where(i => i.CategoryId == 7).ElementAt(origin.ModuleIndex),
                origin.Module);
            Assert.Same(fixture.Plan.DeclaredStates.Single(s => s.InstanceId == origin.Module.Id),
                origin.DeclaredState);
            Assert.Equal("module." + origin.InstanceId, origin.Module.Id);
            Assert.Same(origin.Module.TypeSource, origin.TypeSource);
            Assert.Same(fixture.Data.TypeDogma.SingleOrDefault(d => d.Record.Id == origin.Module.TypeId),
                origin.TypeDogma);
            Assert.Same(origin.TypeDogma?.Record, origin.DogmaSource);
        }
        foreach (var slot in result.Slots)
        {
            Assert.Same(slot.Origin.TypeDogma!.Effects.Single(e => e.EffectId == slot.MarkerReference.EffectId),
                slot.MarkerReference);
            Assert.Same(fixture.Data.Effects.Single(e => e.Record.Id == slot.MarkerReference.EffectId),
                slot.MarkerSource);
            Assert.Equal(slot.Origin.DeclaredState.SlotIndex, slot.SlotIndex);
        }
        ReadOnly(result.Slots); ReadOnly(result.Diagnostics);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.Resources);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, fixture.Plan.ActivationApplicability);
    }

    private static void ReadOnly(object list)
    {
        var collection = Assert.IsAssignableFrom<IList>(list);
        Assert.True(collection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => collection.Clear());
    }
}
