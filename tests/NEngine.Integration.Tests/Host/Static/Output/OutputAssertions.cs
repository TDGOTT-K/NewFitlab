using System.Globalization;
using System.Text.Json;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Output;

internal static class OutputAssertions
{
    internal static JsonDocument Check(EveNativeStaticResult result)
    {
        var document = JsonDocument.Parse(EveNativeStaticOutput.Serialize(result));
        var json = document.RootElement;
        Shape(json, "format", "state", "instanceError", "graphError", "instancePlan", "queryPlan",
            "semanticBindings", "evaluation");
        Scalar(json.GetProperty("format"), "native-static-output-v1");
        Scalar(json.GetProperty("state"), result.State);
        Optional(json.GetProperty("instanceError"), result.InstanceAdmission.Error, (j, e) =>
        {
            Shape(j, "category", "path", "detail", "source");
            Members(j, e, "Category", "Path", "Detail"); Record(j.GetProperty("source"), e.Source);
        });
        Optional(json.GetProperty("graphError"), result.GraphAdmission?.Error, (j, e) =>
        {
            Shape(j, "category", "path", "selectionIndex", "graphError", "location", "effectError");
            Members(j, e, "Category", "Path", "SelectionIndex", "GraphError", "Location");
            Optional(j.GetProperty("effectError"), e.EffectError, (ej, ee) =>
            {
                Shape(ej, "category", "code", "path", "modifierIndex", "detail", "source");
                Members(ej, ee, "Category", "Code", "Path", "ModifierIndex", "Detail");
                Record(ej.GetProperty("source"), ee.Source);
            });
        });
        Optional(json.GetProperty("instancePlan"), result.InstanceAdmission.Plan, Plan);
        Optional(json.GetProperty("queryPlan"), result.GraphAdmission?.Query, QueryPlan);
        if (result.GraphAdmission is null) Scalar(json.GetProperty("semanticBindings"), null);
        else List(json.GetProperty("semanticBindings"), result.GraphAdmission.SemanticBindings, (j, b) =>
        {
            Shape(j, "sourceId", "effectId", "modifierIndex", "targetAttribute", "bindingState", "targetIds",
                "consumerState", "executionState", "ruleVersion");
            Members(j, b, "SourceId", "EffectId", "ModifierIndex", "TargetAttribute", "BindingState",
                "ConsumerState", "ExecutionState", "RuleVersion");
            List(j.GetProperty("targetIds"), b.TargetIds, Scalar);
        });
        Optional(json.GetProperty("evaluation"), result.Evaluation, (j, e) =>
        {
            Shape(j, "results", "completedRootIndices", "firstFaultIndex", "unsupportedQueryIndex");
            Members(j, e, "FirstFaultIndex", "UnsupportedQueryIndex");
            List(j.GetProperty("completedRootIndices"), e.CompletedRootIndices, (v, n) => Scalar(v, n));
            List(j.GetProperty("results"), e.Results, (v, r) => Value(v, r, result.InstanceAdmission.Plan!.Data));
        });
        return document;
    }

    private static void Plan(JsonElement json, EveFitInstancePlan plan)
    {
        Shape(json, "inputSha256", "binding", "subsetSha256", "sourceManifestSha256", "id", "name", "notes",
            "folderId", "tags", "pending", "declaredStates", "diagnostics", "instances");
        Identity(json, plan.InputSha256, plan.Binding, plan.SubsetSha256, plan.SourceManifestSha256);
        Members(json, plan, "Id", "Name", "Notes", "FolderId");
        List(json.GetProperty("tags"), plan.Tags, Scalar);
        Shape(json.GetProperty("pending"), "effects", "chargeCompatibility", "activationApplicability",
            "installation", "resources");
        Members(json.GetProperty("pending"), plan, "Effects", "ChargeCompatibility",
            "ActivationApplicability", "Installation", "Resources");
        List(json.GetProperty("declaredStates"), plan.DeclaredStates, (j, s) =>
        {
            Shape(j, "instanceId", "active", "slotIndex"); Members(j, s, "InstanceId", "Active", "SlotIndex");
        });
        List(json.GetProperty("diagnostics"), plan.Diagnostics, (j, d) =>
        {
            Shape(j, "kind", "path", "instanceId", "skillTypeId", "actualLevel", "requiredLevel");
            Members(j, d, "Kind", "Path", "InstanceId", "SkillTypeId", "ActualLevel", "RequiredLevel");
        });
        List(json.GetProperty("instances"), plan.Instances, (j, i) =>
        {
            Shape(j, "id", "typeId", "groupId", "categoryId", "ownerId", "shipId", "locationId", "otherId",
                "online", "overheated", "typeSource", "requiredSkills", "attributes");
            Members(j, i, "Id", "TypeId", "GroupId", "CategoryId", "OwnerId", "ShipId", "LocationId",
                "OtherId", "Online", "Overheated");
            Record(j.GetProperty("typeSource"), i.TypeSource);
            var skills = j.GetProperty("requiredSkills").EnumerateArray().ToArray();
            Assert.Equal(i.RequiredSkills.Keys.Order(), skills.Select(s => s.GetProperty("skillTypeId").GetInt32()));
            foreach (var s in skills)
            {
                Shape(s, "skillTypeId", "level");
                Scalar(s.GetProperty("level"), i.RequiredSkills[s.GetProperty("skillTypeId").GetInt32()]);
            }
            var attributes = j.GetProperty("attributes").EnumerateArray().ToArray();
            Assert.Equal(i.Attributes.Keys.Order(), attributes.Select(a => a.GetProperty("attributeId").GetInt32()));
            foreach (var a in attributes)
            {
                Shape(a, "attributeId", "value", "valueBits", "origin", "source");
                var actual = i.Attributes[a.GetProperty("attributeId").GetInt32()];
                Number(a, "value", actual.Value); Scalar(a.GetProperty("origin"), actual.Origin);
                Record(a.GetProperty("source"), actual.Source);
            }
        });
    }

    private static void QueryPlan(JsonElement json, AdmittedEveNativeQuery plan)
    {
        Shape(json, "ruleVersion", "inputSha256", "binding", "subsetSha256", "sourceManifestSha256",
            "selectionSha256", "graphSha256", "selections", "queries", "expansions");
        Identity(json, plan.InputSha256, plan.Binding, plan.SubsetSha256, plan.SourceManifestSha256);
        Members(json, plan, "RuleVersion", "SelectionSha256", "GraphSha256");
        List(json.GetProperty("selections"), plan.Selections, Selection);
        List(json.GetProperty("queries"), plan.Queries, Query);
        List(json.GetProperty("expansions"), plan.Expansions, (j, e) =>
        {
            Shape(j, "inputSha256", "binding", "subsetSha256", "sourceManifestSha256", "sourceId", "effectId",
                "state", "effectSource", "edges");
            Identity(j, e.InputSha256, e.Binding, e.SubsetSha256, e.SourceManifestSha256);
            Members(j, e, "SourceId", "EffectId", "State"); Record(j.GetProperty("effectSource"), e.EffectSource);
            List(j.GetProperty("edges"), e.Edges, Edge);
        });
    }

    private static void Value(JsonElement json, EveNativeQueryValue value, AdmittedEveStaticData data)
    {
        Shape(json, "requestIndex", "query", "status", "value", "valueBits", "fault", "location", "origin",
            "itemId", "definition", "unit", "modifiers");
        Members(json, value, "RequestIndex", "Status", "Fault", "Location", "Origin");
        Query(json.GetProperty("query"), value.Query); Number(json, "value", value.Value);
        Scalar(json.GetProperty("itemId"), value.Item?.Id);
        Optional(json.GetProperty("definition"), value.Definition, (j, d) =>
        {
            Shape(j, "record", "name", "unitId", "defaultValue", "defaultValueBits", "stackable",
                "minAttributeId", "maxAttributeId");
            Members(j, d, "Name", "UnitId", "Stackable", "MinAttributeId", "MaxAttributeId");
            Number(j, "defaultValue", d.DefaultValue); Record(j.GetProperty("record"), d.Record);
        });
        var unit = data.Units.FirstOrDefault(u => u.Record.Id == value.Definition?.UnitId);
        Optional(json.GetProperty("unit"), unit, (j, u) =>
        { Shape(j, "record", "name"); Members(j, u, "Name"); Record(j.GetProperty("record"), u.Record); });
        List(json.GetProperty("modifiers"), value.Modifiers, (j, m) =>
        {
            Shape(j, "selectionIndex", "selection", "effectSource", "edge");
            Members(j, m, "SelectionIndex"); Selection(j.GetProperty("selection"), m.Selection);
            Record(j.GetProperty("effectSource"), m.EffectSource); Edge(j.GetProperty("edge"), m.Edge);
        });
    }

    private static void Identity(JsonElement json, string input, EveStaticDataBinding binding,
        string subset, string sources)
    {
        Scalar(json.GetProperty("inputSha256"), input); Scalar(json.GetProperty("subsetSha256"), subset);
        Scalar(json.GetProperty("sourceManifestSha256"), sources);
        Shape(json.GetProperty("binding"), "format", "sourceCommit", "buildNumber", "officialArchiveSha256",
            "manifestSha256");
        Members(json.GetProperty("binding"), binding, "Format", "SourceCommit", "BuildNumber",
            "OfficialArchiveSha256", "ManifestSha256");
    }

    private static void Record(JsonElement json, EveStaticRecord? record) => Optional(json, record, (j, r) =>
    {
        Shape(j, "table", "id", "status", "sources"); Members(j, r, "Table", "Id", "Status");
        List(j.GetProperty("sources"), r.Sources, (sj, s) =>
        {
            Shape(sj, "file", "line"); Members(sj, s, "Line");
            Shape(sj.GetProperty("file"), "path", "bytes", "sha256", "gitBlob");
            Members(sj.GetProperty("file"), s.File, "Path", "Bytes", "Sha256", "GitBlob");
        });
    });

    private static void Selection(JsonElement json, EveNativeEffectSelection selection)
    { Shape(json, "sourceId", "effectId"); Members(json, selection, "SourceId", "EffectId"); }

    private static void Query(JsonElement json, StaticAttributeQuery query)
    {
        Shape(json, "itemId", "attributeId", "allowDeclaredDefault");
        Members(json, query, "ItemId", "AttributeId", "AllowDeclaredDefault");
    }

    private static void Edge(JsonElement json, EveDeclarativeEdge edge)
    {
        Shape(json, "id", "sourceId", "sourceAttribute", "targetId", "targetAttribute", "operation",
            "penaltyEligible", "effectId", "penaltyGroup", "formula");
        Members(json, edge, "Id", "SourceId", "SourceAttribute", "TargetId", "TargetAttribute", "Operation",
            "PenaltyEligible", "EffectId", "PenaltyGroup", "Formula");
    }

    // Read only the explicitly listed scalar members of the actual object; never serialize an expected DTO.
    private static void Members(JsonElement json, object actual, params string[] names)
    {
        foreach (var name in names)
        {
            var value = actual.GetType().GetProperty(name)!.GetValue(actual);
            var key = char.ToLowerInvariant(name[0]) + name[1..];
            Scalar(json.GetProperty(key), value);
        }
    }

    internal static void Number(JsonElement json, string name, double? value)
    {
        var number = json.GetProperty(name); var bits = json.GetProperty(name + "Bits");
        if (value is null) { Scalar(number, null); Scalar(bits, null); return; }
        Assert.Equal(BitConverter.DoubleToInt64Bits(value.Value), BitConverter.DoubleToInt64Bits(number.GetDouble()));
        var expected = unchecked((ulong)BitConverter.DoubleToInt64Bits(value.Value));
        var text = Assert.IsType<string>(bits.GetString());
        Assert.Equal(16, text.Length); Assert.Equal(text.ToLowerInvariant(), text);
        Assert.Equal(expected, ulong.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }

    private static void Scalar(JsonElement json, object? value)
    {
        switch (value)
        {
            case null: Assert.Equal(JsonValueKind.Null, json.ValueKind); break;
            case string s: Assert.Equal(s, json.GetString()); break;
            case Enum e: Assert.Equal(e.ToString(), json.GetString()); break;
            case bool b: Assert.Equal(b, json.GetBoolean()); break;
            case int i: Assert.Equal(i, json.GetInt32()); break;
            default: throw new InvalidOperationException(value.GetType().Name);
        }
    }

    private static void Shape(JsonElement json, params string[] names)
        => Assert.Equal(names, json.EnumerateObject().Select(p => p.Name));

    private static void Optional<T>(JsonElement json, T? actual, Action<JsonElement, T> check) where T : class
    {
        if (actual is null) Scalar(json, null);
        else { Assert.Equal(JsonValueKind.Object, json.ValueKind); check(json, actual); }
    }

    private static void List<T>(JsonElement json, IEnumerable<T> actual, Action<JsonElement, T> check)
    {
        var elements = json.EnumerateArray().ToArray(); var values = actual.ToArray();
        Assert.Equal(values.Length, elements.Length);
        for (var i = 0; i < values.Length; i++) check(elements[i], values[i]);
    }
}
