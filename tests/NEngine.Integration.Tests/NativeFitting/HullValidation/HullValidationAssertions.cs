using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.HullReference;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Integration.Tests.NativeFitting.QualificationReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.HullValidation;

internal static class HullValidationAssertions
{
    internal static EveFitInstancePlan Plan(StaticDataFixture files, JsonObject request)
    {
        files.Seal();
        var data = files.Compile();
        Assert.Null(data.Error); Assert.NotNull(data.Data);
        var result = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(request), data.Data);
        Assert.Null(result.Error); return Assert.IsType<EveFitInstancePlan>(result.Plan);
    }

    internal static void Projection(JsonNode expected, EveOrdinaryHullResult actual)
    {
        var fault = expected["AnalyzeFailure"];
        var errors = expected["Analysis"]?["Errors"]?.AsArray()
            .Where(e => e!["Code"]!.GetValue<string>() == "HULL_RESTRICTION").ToArray() ?? [];
        var diagnostics = actual.Diagnostics.Select(d => JsonSerializer.SerializeToNode(new
            { d.Code, d.Message, d.InstanceId, d.Details }, CalibrationCapture.Options)).ToArray();
        HullJson.Equal(new JsonArray(errors.Select(e => e!.DeepClone()).ToArray()),
            new JsonArray(diagnostics), "hull diagnostics");
        HullJson.Equal(fault, actual.SourceFault is { } f ? JsonSerializer.SerializeToNode(new
            { f.Code, f.Message, f.Details, f.Issues }, CalibrationCapture.Options) : null, "source fault");
        Assert.Equal(fault is not null ? EveOrdinaryHullStatus.SourceFault
            : errors.Length != 0 ? EveOrdinaryHullStatus.Rejected : EveOrdinaryHullStatus.LimitedComplete,
            actual.Status);
    }

    internal static void Identity(EveFitInstancePlan plan, EveOrdinaryHullResult result, StaticDataFixture files)
    {
        Assert.Same(plan, result.Plan); Assert.Same(plan.Data, result.Plan.Data);
        Assert.Equal(EveOrdinaryHullScope.RawSourceHullAllowlist, result.Scope);
        var modules = plan.Instances.Select((module, index) => (module, index))
            .Where(p => p.module.CategoryId == 7).ToArray();
        Assert.Equal(result.SourceFault?.ModuleIndex ?? modules.Length, result.CheckedModules.Count);
        for (var i = 0; i < result.CheckedModules.Count; i++)
        {
            var origin = result.CheckedModules[i];
            Assert.Same(modules[i].module, origin.Module);
            Assert.Equal(modules[i].index, origin.InstanceIndex); Assert.Equal(i, origin.ModuleIndex);
            Assert.Equal(origin.Module.Id[7..], origin.InstanceId);
            Assert.Same(plan.Data.TypeDogma.SingleOrDefault(d => d.Record.Id == origin.Module.TypeId),
                origin.TypeDogma);
            var ruleIds = origin.Module.Attributes.Keys.Where(id =>
            {
                var name = plan.Definitions.Single(d => d.Record.Id == id).Name;
                return name.StartsWith("canFitShipGroup", StringComparison.Ordinal)
                    || name.StartsWith("canFitShipType", StringComparison.Ordinal) || name == "fitsToShipType";
            });
            Assert.Equal(ruleIds, origin.Rules.Select(r => r.AttributeId));
            foreach (var rule in origin.Rules)
            {
                Assert.Same(origin.Module.Attributes[rule.AttributeId], rule.Value);
                Assert.Same(plan.Definitions.Single(d => d.Record.Id == rule.AttributeId), rule.Definition);
                RawValue(origin.Module.TypeId, rule);
                Assert.Equal((int)rule.Value.Value, rule.Identifier);
                Assert.Equal(rule.Definition.Name.StartsWith("canFitShipGroup", StringComparison.Ordinal)
                    ? EveOrdinaryHullRuleKind.Group : EveOrdinaryHullRuleKind.Type, rule.Kind);
                Record(rule.Value.Source, files); Record(rule.Definition.Record, files);
            }
            Record(origin.Module.TypeSource!, files);
        }
        foreach (var diagnostic in result.Diagnostics)
        {
            Assert.Same(result.CheckedModules[diagnostic.Origin.ModuleIndex], diagnostic.Origin);
            Assert.Equal(diagnostic.Origin.InstanceId, diagnostic.InstanceId);
            Assert.Equal($"/items/{diagnostic.Origin.ModuleIndex}/typeId", diagnostic.Details.FieldPath);
            Assert.Equal(diagnostic.Origin.Module.TypeId, diagnostic.Details.TypeId);
            Assert.Equal(diagnostic.InstanceId, diagnostic.Details.InstanceId);
            Assert.Equal(diagnostic.Origin.Rules.Select(r => diagnostic.Origin.Module.Id + "/" + r.AttributeId)
                .Order(StringComparer.Ordinal), diagnostic.Details.Dependencies);
            Assert.Null(diagnostic.Details.ResourceId); Assert.Null(diagnostic.Details.Used);
            Assert.Null(diagnostic.Details.Limit); Assert.Null(diagnostic.Details.SkillTypeId);
        }
        if (result.SourceFault is { } fault)
        {
            Assert.Same(modules[fault.ModuleIndex].module, fault.Module);
            Assert.Equal(modules[fault.ModuleIndex].index, fault.InstanceIndex);
            Assert.Equal(fault.Module.Id[7..], fault.InstanceId);
            Assert.Same(fault.Module.Attributes[fault.AttributeId], fault.Value);
            Assert.Same(plan.Definitions.Single(d => d.Record.Id == fault.AttributeId), fault.Definition);
            Record(fault.Value.Source, files); Record(fault.Definition.Record, files);
            RawValue(fault.Module.TypeId, fault.AttributeId, fault.Value);
            Assert.Null(fault.Details); Assert.Null(fault.Issues);
        }
        Assert.Equal(EveFitPendingStatus.Pending, plan.Effects);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ChargeCompatibility);
        Assert.Equal(EveFitPendingStatus.Pending, plan.ActivationApplicability);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Installation);
        Assert.Equal(EveFitPendingStatus.Pending, plan.Resources);
    }

    private static void RawValue(int type, EveOrdinaryHullRule rule)
        => RawValue(type, rule.AttributeId, rule.Value);

    private static void RawValue(int type, int id, EveFitInstanceValue value)
    {
        var record = value.Source;
        if (record.Table == NEngine.Admission.EveStaticData.EveStaticTable.TypeDogma)
        {
            var raw = record.Raw.GetProperty("dogmaAttributes").EnumerateArray()
                .Single(a => a.GetProperty("attributeID").GetInt32() == id).GetProperty("value").GetDouble();
            StaticDataFixture.Bits(raw, value.Value);
            Assert.Equal($"typeDogma:{type}:{id}", value.Origin);
        }
        else
        {
            Assert.Equal(NEngine.Admission.EveStaticData.EveStaticTable.Types, record.Table);
            var field = id switch
            {
                38 => "capacity", 161 => "volume", 4 => "mass",
                _ => throw new Xunit.Sdk.XunitException("Unexpected mapped attribute " + id),
            };
            StaticDataFixture.Bits(record.Raw.GetProperty(field).GetDouble(), value.Value);
            Assert.Equal($"types:{type}:{field}", value.Origin);
        }
    }

    private static void Record(NEngine.Admission.EveStaticData.EveStaticRecord record, StaticDataFixture files)
    {
        Assert.NotEmpty(record.Sources);
        foreach (var source in record.Sources)
        {
            var bytes = files.Content[source.File.Path];
            Assert.Equal(bytes.Length, source.File.Bytes);
            Assert.Equal(StaticDataFixture.Hash(bytes), source.File.Sha256);
            Assert.Equal(StaticDataFixture.Blob(bytes), source.File.GitBlob);
            var lines = System.Text.Encoding.UTF8.GetString(bytes).Split('\n');
            Assert.Equal(lines[source.Line - 1].TrimEnd('\r'), source.RawLine);
            HullJson.Equal(JsonNode.Parse(source.RawLine), JsonNode.Parse(source.Raw.GetRawText()), "raw source");
            Assert.Equal(record.Id, source.Raw.GetProperty("_key").GetInt32());
        }
    }

    internal static JsonObject Read(string directory, string name) => JsonNode.Parse(File.ReadAllBytes(
        Path.Combine(StaticDataFixture.Root, "tests/NEngine.Integration.Tests/NativeFitting", directory, name)))!
        .AsObject();
}
