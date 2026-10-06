using System.Text;
using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Kernel.Attributes;
using Xunit;
using Xunit.Sdk;

namespace NEngine.Integration.Tests.NativeFitting.Propulsion;

public sealed class PropulsionFormulaTests
{
    [Fact]
    public void Original_sixteen_formula_observations_compare_adapter_AST_bits_and_genuine_compiler_boundaries()
    {
        using var reference = Corpus();
        var files = new StaticDataFixture();
        using var fixture = new PropulsionFixture("formula-corpus", files, PropulsionFixture.Natural(files));
        var application = EveOrdinaryEffectApplication.Compile(fixture.Plan, fixture.Data);
        fixture.Write("native-application.json", application); Assert.Null(application.Error);
        var expansion = Assert.Single(application.Plan!.Expansions, e => e.EffectId == 6731);
        var velocity = Assert.Single(expansion.Edges, e => e.TargetAttribute == 37);
        var formula = Assert.IsType<AttributeFormula>(velocity.Formula);
        var expected = reference.RootElement.GetProperty("Cases")[0].GetProperty("Edges")[1].GetProperty("Formula");
        var original = JsonSerializer.Deserialize<DogmaFormula>(expected.GetRawText(), JsonOptions())!;
        Formula(Rename(original, "module", velocity.SourceId), formula);
        var observations = new List<object>();
        var formulas = reference.RootElement.GetProperty("Formulas").EnumerateArray().ToArray();
        Assert.Equal(16, formulas.Length);
        foreach (var row in formulas)
        {
            var bits = row.GetProperty("InputBits").EnumerateArray().Select(v => v.GetString()!).ToArray();
            var values = bits.Select(FromBits).ToArray();
            var graph = new AttributeGraph(new[] { 4, 20, 37, 567 }.Select(id =>
                new AttributeDefinition(id, null, true)).ToArray(),
                [new("ship", new Dictionary<int, double> { [4] = values[0], [37] = 1 }),
                 new(velocity.SourceId, new Dictionary<int, double> { [567] = values[1], [20] = values[2] })],
                [new(velocity.Id, new(velocity.SourceId, 20), new("ship", 37), (ModifierOperation)4,
                    true, "post_multiply", formula)]);
            var compiled = DogmaProgramCompiler.Compile(graph, [new("ship", 37)]);
            if (values.Any(value => !double.IsFinite(value)))
            {
                Assert.Equal("NON_FINITE", row.GetProperty("Exception").GetProperty("Code").GetString());
                Assert.Null(compiled.Value); Assert.Equal(GraphError.ItemValue, compiled.Error);
                observations.Add(new { original = row, compiled, boundary = "cold graph rejects nonfinite input" });
                continue;
            }
            Assert.Equal(GraphError.None, compiled.Error); var program = compiled.Value!;
            var state = program.CreateState();
            var slot = program.RootSlot(0);
            if (row.GetProperty("Result").ValueKind != JsonValueKind.Null)
            {
                Assert.Equal(AttributeFault.None, state.FaultOf(slot));
                Assert.Equal(row.GetProperty("Result").GetProperty("Bits").GetString(),
                    BitConverter.DoubleToUInt64Bits(state.Get(slot)).ToString("x16"));
            }
            else
            {
                Assert.Equal("DOGMA_FORMULA_DOMAIN", row.GetProperty("Exception").GetProperty("Code").GetString());
                Assert.Equal(AttributeFault.FormulaDomain, state.FaultOf(slot));
            }
            observations.Add(new { original = row, compiled.Error, fault = state.FaultOf(slot) });
        }
        fixture.Write("formula-corpus-results.json", observations);
        fixture.Complete();
    }

    [Theory]
    [InlineData(439)] [InlineData(434)]
    public void Later_mass_and_speedFactor_declarations_are_read_from_final_graph_not_cold_values(int type)
    {
        var files = new StaticDataFixture();
        var declaration = EffectFixture.Effect(999997,
            [EffectFixture.Modifier("shipID", "ItemModifier", 2, 796, 4),
             EffectFixture.Modifier("itemID", "ItemModifier", 2, 554, 20)]);
        var path = StaticDataFixture.MainPath("dogmaEffects");
        files.Content[path] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(files.Content[path])
            + declaration.ToJsonString() + "\n");
        PropulsionFixture.Value(files, type, 554, 17);
        PropulsionFixture.Mutate(files, "typeDogma", type, row => row["dogmaEffects"]!.AsArray().Add(
            new System.Text.Json.Nodes.JsonObject { ["effectID"] = 999997, ["isDefault"] = false }));
        using var fixture = new PropulsionFixture("final-values-" + type, files,
            PropulsionFixture.Natural(files, type));
        var expected = PropulsionReference.Run(fixture);
        Assert.Null(expected.CompileFailure); Assert.NotNull(expected.Snapshot);
        var native = PropulsionReference.Application(fixture, expected);
        var query = PropulsionReference.Query(native.Plan!, [new("ship", 4), new("ship", 37),
            new("module.propulsion", 20), new("module.propulsion", 567)]);
        var explanation = query.ExplainInitialEvaluation();
        Assert.Same(query, explanation.Query);
        var coldMass = fixture.Plan.Instances.Single(i => i.Id == "ship").Attributes[4].Value;
        Assert.NotEqual(BitConverter.DoubleToInt64Bits(coldMass),
            BitConverter.DoubleToInt64Bits(expected.Traces!["ship/4"].Value));
        Assert.Contains(explanation.Events, e => e.RelatedKey == new AttributeKey("ship", 4));
        Assert.Contains(explanation.Events, e => e.RelatedKey == new AttributeKey("module.propulsion", 567));
        fixture.Write("direct-formula-explanation.json", explanation);
        fixture.Complete();
    }

    [Fact]
    public void Compound_comparator_rejects_operation_constants_positive_reference_order_and_null_changes()
    {
        using var corpus = Corpus();
        var json = corpus.RootElement.GetProperty("Cases")[0].GetProperty("Edges")[1].GetProperty("Formula");
        var original = JsonSerializer.Deserialize<DogmaFormula>(json.GetRawText(), JsonOptions())!;
        var actual = ConvertFormula(original); Formula(original, actual);
        foreach (var change in new[] { actual with { Operation = FormulaOp.Multiply },
            actual with { Constant = -0.0 }, actual with { RequirePositive = true },
            actual with { Reference = new("ship", 4) }, actual with { Arguments = [] },
            actual with { Arguments = actual.Arguments!.Reverse().ToArray() } })
            Assert.ThrowsAny<XunitException>(() => Formula(original, change));
        Assert.ThrowsAny<XunitException>(() => Formula(original, null));
        var slot = original.Arguments[1].Arguments[0].Arguments[0];
        var converted = ConvertFormula(slot);
        Assert.ThrowsAny<XunitException>(() => Formula(slot, converted with { RequirePositive = false }));
        Assert.ThrowsAny<XunitException>(() => Formula(slot, converted with { Reference = new("ship", 4) }));
        Formula(null, null);
    }

    internal static JsonDocument Corpus()
    {
        var path = Path.Combine(StaticDataFixture.Root,
            "docs/requests/T178/testing/fixed-reference/probe-1/public-helper.stdout.bin");
        var raw = File.ReadAllBytes(path);
        Assert.Equal("346b55b0372946295f96ddecd56aacca836b9fb7202f544d70f4e887738456aa",
            StaticDataFixture.Hash(raw));
        return JsonDocument.Parse(raw);
    }

    internal static JsonSerializerOptions JsonOptions() => new() { PropertyNameCaseInsensitive = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
    internal static double FromBits(string bits) => BitConverter.UInt64BitsToDouble(Convert.ToUInt64(bits, 16));
    private static DogmaFormula Rename(DogmaFormula f, string from, string to) => f with
        { ItemId = f.ItemId == from ? to : f.ItemId,
            Arguments = f.Arguments.Select(a => Rename(a, from, to)).ToList() };
    private static FormulaOp Operation(string operation) => operation switch
    {
        "constant" => FormulaOp.Constant, "reference" => FormulaOp.Slot, "add" => FormulaOp.Add,
        "multiply" => FormulaOp.Multiply, "divide" => FormulaOp.Divide,
        "min" => FormulaOp.Minimum, "max" => FormulaOp.Maximum,
        _ => throw new InvalidOperationException(operation)
    };
    private static AttributeFormula ConvertFormula(DogmaFormula f) => new(Operation(f.Operation), f.Constant,
        f.ItemId is { } item && f.AttributeId is { } id ? new(item, id) : null, f.RequirePositive,
        f.Arguments.Count == 0 ? null : f.Arguments.Select(ConvertFormula).ToArray());

    internal static void Formula(DogmaFormula? expected, object? actual)
    {
        if (expected is null) { Assert.Null(actual); return; }
        var right = Assert.IsType<AttributeFormula>(actual);
        Assert.Equal(Operation(expected.Operation), right.Operation);
        StaticDataFixture.Bits(expected.Constant, right.Constant);
        Assert.Equal(expected.ItemId, right.Reference?.Item);
        Assert.Equal(expected.AttributeId, right.Reference?.Attribute);
        Assert.Equal(expected.RequirePositive, right.RequirePositive);
        Assert.Equal(expected.Arguments.Count, right.Arguments?.Count ?? 0);
        for (var i = 0; i < expected.Arguments.Count; i++) Formula(expected.Arguments[i], right.Arguments![i]);
    }

    internal static string GraphIdentity(AdmittedEveNativeQuery query, EveFittingGraphSnapshot snapshot)
    {
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        Text(writer, "native-graph"); Text(writer, "native-explicit-graph-v1");
        var binding = query.Binding;
        Text(writer, binding.Format); Text(writer, binding.SourceCommit); writer.Write(binding.BuildNumber);
        Text(writer, binding.OfficialArchiveSha256); Text(writer, binding.ManifestSha256);
        Text(writer, query.SubsetSha256); Text(writer, query.SourceManifestSha256);
        Text(writer, query.InputSha256); Text(writer, Selection(query));
        writer.Write(query.InstancePlan.Definitions.Count);
        foreach (var d in query.InstancePlan.Definitions)
        {
            writer.Write(d.Record.Id); Number(writer, d.DefaultValue); writer.Write(d.Stackable);
            Integer(writer, d.MinAttributeId); Integer(writer, d.MaxAttributeId);
        }
        writer.Write(snapshot.Graph.Items.Count);
        foreach (var item in snapshot.Graph.Items)
        {
            Text(writer, item.Id); writer.Write(item.Attributes.Count);
            foreach (var id in query.InstancePlan.Instances.Single(i => i.Id == item.Id).Attributes.Keys)
            { writer.Write(id); writer.Write(BitConverter.DoubleToInt64Bits(item.Attributes[id].Value)); }
        }
        writer.Write(snapshot.Graph.Modifiers.Count);
        foreach (var e in snapshot.Graph.Modifiers)
        {
            Text(writer, e.Id); Text(writer, e.SourceId); writer.Write(e.SourceAttribute);
            Text(writer, e.TargetId); writer.Write(e.TargetAttribute); writer.Write(e.Operation);
            writer.Write(e.PenaltyEligible); writer.Write(e.EffectId);
            Text(writer, e.PenaltyGroup); Encode(writer, e.Formula);
        }
        return StaticDataFixture.Hash(stream.ToArray());
    }

    private static string Selection(AdmittedEveNativeQuery query)
    {
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        Text(writer, "native-selection"); Text(writer, "native-explicit-graph-v1");
        writer.Write(query.Selections.Count);
        foreach (var selection in query.Selections)
        { Text(writer, selection.SourceId); writer.Write(selection.EffectId); }
        return StaticDataFixture.Hash(stream.ToArray());
    }
    private static void Encode(BinaryWriter writer, DogmaFormula? f)
    {
        writer.Write(f is not null); if (f is null) return;
        writer.Write((int)Operation(f.Operation)); Number(writer, f.Constant);
        writer.Write(f.ItemId is not null && f.AttributeId is not null);
        if (f.ItemId is { } item && f.AttributeId is { } id) { Text(writer, item); writer.Write(id); }
        writer.Write(f.RequirePositive); writer.Write(f.Arguments.Count);
        foreach (var child in f.Arguments) Encode(writer, child);
    }
    private static void Text(BinaryWriter writer, string text)
    { var bytes = Encoding.UTF8.GetBytes(text); writer.Write(bytes.Length); writer.Write(bytes); }
    private static void Number(BinaryWriter writer, double? value)
    { writer.Write(value.HasValue); if (value.HasValue) writer.Write(BitConverter.DoubleToInt64Bits(value.Value)); }
    private static void Integer(BinaryWriter writer, int? value)
    { writer.Write(value.HasValue); if (value.HasValue) writer.Write(value.Value); }
}
