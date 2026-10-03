using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Output;

public sealed class EveNativeStaticOutputTests
{
    [Theory]
    [InlineData("rifter-example-skills", false)]
    [InlineData("rifter-example-skills", true)]
    [InlineData("caracal-heavy-example-skills", false)]
    [InlineData("caracal-heavy-example-skills", true)]
    public void RealRequestsPreserveEveryFieldAndFrozenOrderedValues(string name, bool reorder)
    {
        var fixture = new InstanceFixture();
        var directory = Path.Combine(StaticDataFixture.Root, "artifacts", "T118",
            Guid.NewGuid().ToString("N"));
        try
        {
            var store = fixture.Store(directory);
            var bytes = fixture.Request(name);
            var rifter = name.StartsWith("rifter", StringComparison.Ordinal);
            EveNativeEffectSelection[] selections = rifter ? [new("module.gyro1", 89), new("module.gyro1", 92)]
                : [new("ship", 1024), new("ship", 5131)];
            StaticAttributeQuery[] roots = rifter
                ? [new("module.gun1", 51), new("module.gun1", 64), new("ship", 37), new("pilot", 458)]
                : [new("charge.launcher1", 37), new("module.launcher1", 51), new("ship", 37), new("pilot", 458)];
            if (reorder)
            {
                var request = JsonNode.Parse(bytes)!.AsObject();
                var items = request["items"]!.AsArray();
                var reversed = items.Select(i => i!.DeepClone()).Reverse().ToArray();
                request["items"] = new JsonArray(reversed);
                request["name"] = "中文 <output>"; request["notes"] = "line\n\"quoted\"";
                request["folderId"] = "folder"; request["tags"] = new JsonArray("z", "a");
                bytes = InstanceFixture.Bytes(request); Array.Reverse(selections); Array.Reverse(roots);
            }
            var result = ServiceAssertions.Check(new(fixture.Data), bytes, selections, roots, store);
            using var json = OutputAssertions.Check(result);
            Assert.All(result.Evaluation!.Results, r => Assert.Equal(StaticQueryStatus.Success, r.Status));
            Assert.Contains(result.Evaluation.Results, r => r.Definition!.UnitId is not null);
            Assert.All(result.InstanceAdmission.Plan!.Instances.SelectMany(i => i.Attributes.Values),
                v => Assert.NotEmpty(v.Source.Sources));
            if (reorder) Assert.Contains("\\u", Encoding.UTF8.GetString(EveNativeStaticOutput.Serialize(result)));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    [Theory]
    [InlineData("json", EveFitInstanceFailure.Json)]
    [InlineData("structure", EveFitInstanceFailure.Structure)]
    [InlineData("identity", EveFitInstanceFailure.Identity)]
    [InlineData("reference", EveFitInstanceFailure.Reference)]
    [InlineData("state", EveFitInstanceFailure.State)]
    [InlineData("capability", EveFitInstanceFailure.Capability)]
    [InlineData("budget", EveFitInstanceFailure.Budget)]
    [InlineData("data", EveFitInstanceFailure.DataSource)]
    public void InputErrorsWinOverInvalidSelectionsAndRoots(string kind, EveFitInstanceFailure expected)
    {
        var files = NativeGraphFixture.Files();
        if (kind == "data")
        {
            var types = StaticDataFixture.Lines(files.Content[StaticDataFixture.MainPath("types")])
                .Select(l => JsonNode.Parse(l)!.AsObject()).ToArray();
            types.Single(t => t["_key"]!.GetValue<int>() == 10)["mass"] = -1;
            InstanceFixture.Rows(files, "types", types);
        }
        files.Seal();
        var request = EffectFixture.Request();
        switch (kind)
        {
            case "structure": request["items"] = null; break;
            case "identity": request["id"] = "bad/id"; break;
            case "reference": request["shipTypeId"] = 999999; break;
            case "state": request["items"]![0]!["active"] = true; break;
            case "capability": request["context"] = new JsonObject(); break;
            case "budget": request["items"] = new JsonArray(Enumerable.Range(0, 129).Select(i =>
                (JsonNode?)new JsonObject { ["id"] = "m" + i, ["typeId"] = 20 }).ToArray()); break;
        }
        var bytes = kind == "json" ? Encoding.UTF8.GetBytes("{") : InstanceFixture.Bytes(request);
        var result = ServiceAssertions.Check(new(files.Admit()), bytes, [new("", -1)], []);
        Assert.Equal(expected, result.InstanceAdmission.Error!.Category);
        using var json = OutputAssertions.Check(result);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("semanticBindings").ValueKind);
    }

    [Theory]
    [InlineData("selection", EveNativeGraphFailure.Selections)]
    [InlineData("queries", EveNativeGraphFailure.Queries)]
    [InlineData("emptyqueries", EveNativeGraphFailure.Budget)]
    [InlineData("budget", EveNativeGraphFailure.Budget)]
    [InlineData("adapter", EveNativeGraphFailure.RequiresAdapter)]
    [InlineData("effect", EveNativeGraphFailure.Effect)]
    public void GraphStageRejectsRetainPlanAndError(string kind, EveNativeGraphFailure expected)
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        EveNativeEffectSelection[] selections = kind switch
        {
            "selection" => [new("ship", 9000), new("ship", 9000)],
            "budget" => Enumerable.Range(0, 257).Select(i => new EveNativeEffectSelection("ship", i + 1)).ToArray(),
            "adapter" => [new("ship", 101)], "effect" => [new("absent", 9000)], _ => []
        };
        StaticAttributeQuery[] roots = kind switch
        { "queries" => [new("", 37)], "emptyqueries" => [], _ => [new("ship", 37)] };
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(EffectFixture.Request()),
            selections, roots);
        Assert.Equal(expected, result.GraphAdmission!.Error!.Category);
        using var json = OutputAssertions.Check(result);
        Assert.Empty(json.RootElement.GetProperty("semanticBindings").EnumerateArray());
    }

    [Fact]
    public void PartialRootsPreserveNullsDefaultsSignedZeroAndUnit()
    {
        var files = NativeGraphFixture.Files();
        NativeGraphFixture.SetAttributes(files, 10, (116, +0.0));
        NativeGraphFixture.Definitions(files, rows =>
        {
            rows.Single(r => r["_key"]!.GetValue<int>() == 117)["defaultValue"] = -0.0;
            rows.Single(r => r["_key"]!.GetValue<int>() == 37)["unitID"] = 1;
        });
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        StaticAttributeQuery[] roots = [new("ship", 114), new("ship", 116), new("ship", 117, true),
            new("module.gun2", 117), new("ship", 118), new("absent", 37), new("ship", 999999), new("ship", 37)];
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(EffectFixture.Request()),
            [], roots, fixture.Store);
        Assert.NotEmpty(result.InstanceAdmission.Plan!.Diagnostics);
        Assert.Equal(new[] { StaticQueryStatus.Success, StaticQueryStatus.Success, StaticQueryStatus.Success,
            StaticQueryStatus.DefaultNotAllowed, StaticQueryStatus.MissingValue, StaticQueryStatus.UnknownItem,
            StaticQueryStatus.UnknownAttribute, StaticQueryStatus.Success },
            result.Evaluation!.Results.Select(r => r.Status));
        using var json = OutputAssertions.Check(result);
        var values = json.RootElement.GetProperty("evaluation").GetProperty("results");
        Assert.Equal("8000000000000000", values[0].GetProperty("valueBits").GetString());
        Assert.Equal("0000000000000000", values[1].GetProperty("valueBits").GetString());
        Assert.Equal("8000000000000000",
            values[2].GetProperty("definition").GetProperty("defaultValueBits").GetString());
        Assert.Equal("Meter", values[7].GetProperty("unit").GetProperty("name").GetString());
    }

    [Theory]
    [InlineData(5, 0.0, true, true, AttributeFault.DivideByZero)]
    [InlineData(4, double.MaxValue, true, true, AttributeFault.NonFinite)]
    [InlineData(2, 2.0, false, true, AttributeFault.DefaultMissing)]
    [InlineData(2, 2.0, true, false, AttributeFault.DefaultMissing)]
    [InlineData(7, 0.0, true, true, AttributeFault.AssignmentConflict)]
    public void FaultKeepsSuccessfulPrefixAndUnevaluatedSuffix(int operation, double source,
        bool hasSource, bool targetBase, AttributeFault fault)
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(operation, source, hasSource, targetBase),
            EffectFixture.Request());
        EveNativeEffectSelection[] selections = operation == 7
            ? [new("module.gun2", 9000), new("ship", 9000)] : [new("module.gun2", 9000)];
        StaticAttributeQuery[] roots = [new("pilot", 458), new("ship", 37), new("ship", 114), new("absent", 37)];
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(EffectFixture.Request()),
            selections, roots, fixture.Store);
        Assert.Equal(1, result.Evaluation!.FirstFaultIndex);
        Assert.Equal(new[] { 0 }, result.Evaluation.CompletedRootIndices);
        Assert.Equal(fault, result.Evaluation.Results[1].Fault);
        Assert.Equal(StaticQueryStatus.NotEvaluated, result.Evaluation.Results[2].Status);
        Assert.Equal(StaticQueryStatus.UnknownItem, result.Evaluation.Results[3].Status);
        using var json = OutputAssertions.Check(result);
    }

    [Fact]
    public void UnsupportedCycleIsDistinctFromFaultAndPreservesDeclarations()
    {
        var files = NativeGraphFixture.Files(modifiers: [EffectFixture.Modifier(function: "ItemModifier",
            from: 37, target: 37, operation: 2)]);
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(EffectFixture.Request()),
            [new("ship", 9000)], [new("pilot", 458), new("ship", 37), new("ship", 114)], fixture.Store);
        Assert.Equal(1, result.Evaluation!.UnsupportedQueryIndex); Assert.Equal(-1, result.Evaluation.FirstFaultIndex);
        Assert.Equal(StaticQueryStatus.UnsupportedCycle, result.Evaluation.Results[1].Status);
        Assert.Equal(AttributeFault.None, result.Evaluation.Results[1].Fault);
        Assert.Equal(StaticQueryStatus.NotEvaluated, result.Evaluation.Results[2].Status);
        using var json = OutputAssertions.Check(result);
        Assert.NotEmpty(result.Evaluation.Results[1].Modifiers);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SemanticBindingsSurviveSuccessAndLaterRejection(bool rejected)
    {
        var modifier = EffectFixture.Modifier(function: "LocationRequiredSkillModifier", skill: 3319);
        var files = EffectFixture.Control(6110, [modifier]);
        if (rejected) InstanceFixture.Rows(files, "dogmaEffects", EffectFixture.Effect(101, []),
            EffectFixture.Effect(6110, [modifier.DeepClone().AsObject()]),
            EffectFixture.Effect(9000, [modifier.DeepClone().AsObject()]));
        NativeGraphFixture.SetAttributes(files, 10, (547, 10));
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        EveNativeEffectSelection[] selections = rejected
            ? [new("ship", 6110), new("ship", 9000)] : [new("ship", 6110)];
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(EffectFixture.Request()),
            selections, [new("charge.gun2", 37)], rejected ? null : fixture.Store);
        if (rejected)
        {
            var frozen = NativeGraphOracle.Assemble(fixture.Plan, fixture.Store, selections,
                "DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED");
            NativeGraphOracle.CompareBindings(frozen.Bindings, result.GraphAdmission!.SemanticBindings);
            Assert.Equal("DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED", result.GraphAdmission.Error!.EffectError!.Code);
            Assert.Equal(2, result.GraphAdmission.SemanticBindings.Count);
        }
        Assert.Equal(EveSemanticBindingState.BoundPayload, result.GraphAdmission!.SemanticBindings[0].BindingState);
        using var json = OutputAssertions.Check(result);
    }

    [Fact]
    public void ResolvedNoTargetsIsAnEmptyExpansion()
    {
        var files = NativeGraphFixture.Files(modifiers: [EffectFixture.Modifier(domain: "structureID")]);
        using var fixture = new EffectFixture(files, EffectFixture.Request());
        var result = ServiceAssertions.Check(new(fixture.Data), InstanceFixture.Bytes(EffectFixture.Request()),
            [new("ship", 9000)], [new("ship", 37)], fixture.Store);
        Assert.Equal(EveDeclarativeEffectState.ResolvedNoTargets, result.GraphAdmission!.Query!.Expansions[0].State);
        Assert.Empty(result.GraphAdmission.Query.Expansions[0].Edges);
        using var json = OutputAssertions.Check(result);
    }

    [Fact]
    public async Task BytesAreCultureStableIndependentAndSafeToInterleave()
    {
        using var fixture = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        var service = new EveNativeStaticService(fixture.Data);
        var a = ServiceAssertions.Check(service, InstanceFixture.Bytes(EffectFixture.Request()),
            [new("module.gun2", 9000)], [new("ship", 37)], fixture.Store);
        var b = ServiceAssertions.Check(service, Encoding.UTF8.GetBytes("{"), [], []);
        var expectedA = EveNativeStaticOutput.Serialize(a); var expectedB = EveNativeStaticOutput.Serialize(b);
        var culture = CultureInfo.CurrentCulture;
        try
        {
            foreach (var separator in new[] { ",", ";", "٫", "·" })
            {
                var varied = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                varied.NumberFormat.NumberDecimalSeparator = separator;
                varied.NumberFormat.NegativeSign = "minus";
                CultureInfo.CurrentCulture = varied;
                Assert.Equal(separator, CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator);
                Assert.Equal("0" + separator + "5", 0.5.ToString(CultureInfo.CurrentCulture));
                Assert.Equal("minus0" + separator + "5", (-0.5).ToString(CultureInfo.CurrentCulture));
                Assert.Equal(expectedA, EveNativeStaticOutput.Serialize(a));
                Assert.Equal(expectedB, EveNativeStaticOutput.Serialize(b));
            }
        }
        finally { CultureInfo.CurrentCulture = culture; }
        await Task.WhenAll(Enumerable.Range(0, 16).Select(i => Task.Run(() =>
        {
            var result = i % 2 == 0 ? a : b; var expected = i % 2 == 0 ? expectedA : expectedB;
            var owned = EveNativeStaticOutput.Serialize(result);
            Assert.Equal(expected, owned); Assert.NotSame(expected, owned);
            owned[0] = 0; Assert.Equal(expected, EveNativeStaticOutput.Serialize(result));
        })));
        using var jsonA = OutputAssertions.Check(a); using var jsonB = OutputAssertions.Check(b);
        Assert.Equal(12.0, a.Evaluation!.Results[0].Value);
        Assert.Equal(10.0, a.InstanceAdmission.Plan!.Instances.Single(i => i.Id == "ship").Attributes[37].Value);
    }
}
