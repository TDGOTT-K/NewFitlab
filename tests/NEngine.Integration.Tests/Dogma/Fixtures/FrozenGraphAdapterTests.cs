using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Dogma.Import;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.Dogma.Fixtures;

public sealed class FrozenGraphAdapterTests
{
    [Fact]
    public void ControlledImportedValuesFormulasPenaltiesBoundsAndInstanceIdentityMatchOracleBits()
    {
        var source = ControlledImportCases.Values();
        var graph = FrozenGraphAdapter.Read(Wire.Encode(source));
        var roots = ControlledImportCases.ValueRoots;
        var result = DogmaProgramCompiler.Compile(graph, roots);
        Assert.True(result.Compiled, result.ToString());
        var compiled = result.Value!;
        var actual = compiled.CreateState();
        var oracle = new DogmaEvaluator(source);
        for (var i = 0; i < roots.Length; i++)
        {
            Assert.Equal(roots[i], compiled.RootKey(i));
            Assert.Equal(AttributeFault.None, actual.FaultOf(compiled.RootSlot(i)));
            EqualBits(oracle.Evaluate(roots[i].Item, roots[i].Attribute).Value, actual.Get(compiled.RootSlot(i)));
        }
        Assert.Equal(-1, compiled.FirstFaultedRoot(actual));
        Assert.False(compiled.TrySlot(new("ship", 3), out _)); // Missing nominal source is not a formula read.
        Assert.Null(graph.Definitions.Single(d => d.Id == 3).DefaultValue);
        Assert.NotEqual(compiled.RootSlot(0), compiled.RootSlot(1));
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(actual.Get(compiled.RootSlot(0))));
        Assert.Equal(0, BitConverter.DoubleToInt64Bits(actual.Get(compiled.RootSlot(1))));
    }

    [Theory]
    [InlineData("source-before-conflict", AttributeFault.DefaultMissing)]
    [InlineData("formula-left-before-right", AttributeFault.FormulaDomain)]
    [InlineData("signed-zero-assignment", AttributeFault.AssignmentConflict)]
    public void ControlledImportedFaultsKeepCategoryAndFirstRequestedRoot(string scenario, AttributeFault expected)
    {
        var source = ControlledImportCases.Fault(scenario);
        var roots = new AttributeKey[] { new("ship", 5), new("ship", 1), new("ship", 2) };
        var result = DogmaProgramCompiler.Compile(FrozenGraphAdapter.Read(Wire.Encode(source)), roots);
        Assert.True(result.Compiled, result.ToString());
        var compiled = result.Value!;
        var actual = compiled.CreateState();
        var oracle = new DogmaEvaluator(source);
        var firstFailure = -1;
        for (var i = 0; i < roots.Length; i++)
        {
            double value = 0;
            var exception = Record.Exception(() => value = oracle.Evaluate(roots[i].Item, roots[i].Attribute).Value);
            if (exception is EngineException fault)
            {
                if (firstFailure < 0) firstFailure = i;
                Assert.Equal(Code(actual.FaultOf(compiled.RootSlot(i))), fault.Code);
                var actualFailure = Assert.Throws<AttributeFaultException>(() => actual.Get(compiled.RootSlot(i)));
                Assert.Equal(compiled.RootSlot(i), actualFailure.Slot);
            }
            else
            {
                Assert.Null(exception);
                Assert.Equal(AttributeFault.None, actual.FaultOf(compiled.RootSlot(i)));
                EqualBits(value, actual.Get(compiled.RootSlot(i)));
            }
        }
        Assert.Equal(expected, actual.FaultOf(compiled.RootSlot(1)));
        Assert.Equal(1, firstFailure);
        Assert.Equal(firstFailure, compiled.FirstFaultedRoot(actual));
        Assert.Equal(roots[firstFailure], compiled.RootKey(firstFailure));
    }

    [Theory]
    [InlineData("unknown-guard")]
    [InlineData("wrapped-operation")]
    [InlineData("definition-identity")]
    [InlineData("noncanonical-key")]
    [InlineData("unknown-formula")]
    [InlineData("incomplete-reference")]
    [InlineData("null-arguments")]
    [InlineData("null-value")]
    [InlineData("unknown-metadata-field")]
    [InlineData("wrong-metadata-type")]
    public void UnrepresentableOrMalformedInputIsRejectedWithoutDiscardingFields(string scenario)
    {
        var json = JsonNode.Parse(Wire.Encode(ControlledImportCases.Values()))!.AsObject();
        var modifier = json["modifiers"]![0]!;
        switch (scenario)
        {
            case "unknown-guard": modifier["guard"] = 1; break;
            case "wrapped-operation": modifier["operation"] = 257; break;
            case "definition-identity": json["definitions"]!["1"]!["id"] = 999; break;
            case "noncanonical-key":
                var definitions = json["definitions"]!.AsObject();
                var definition = definitions["1"]!.DeepClone();
                definitions.Remove("1");
                definitions["01"] = definition;
                break;
            case "unknown-formula": modifier["formula"] = JsonNode.Parse("""{"operation":"power"}"""); break;
            case "incomplete-reference":
                modifier["formula"] = JsonNode.Parse("""{"operation":"constant","constant":1,"itemId":"ship"}""");
                break;
            case "null-arguments":
                modifier["formula"] = JsonNode.Parse("""{"operation":"constant","constant":1,"arguments":null}""");
                break;
            case "null-value": json["items"]![1]!["attributes"]!["2"] = null; break;
            case "unknown-metadata-field": json["items"]![0]!["active"] = true; break;
            case "wrong-metadata-type": json["items"]![0]!["otherId"] = 123; break;
            default: throw new ArgumentException("Unknown rejection case.", nameof(scenario));
        }
        Assert.Throws<JsonException>(() => FrozenGraphAdapter.Read(json.ToJsonString()));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"definitions":{},"definitions":{},"items":[],"modifiers":[]}""")]
    [InlineData("""{"definitions":null,"items":[],"modifiers":[]}""")]
    [InlineData("""{"definitions":{},"items":[null],"modifiers":[]}""")]
    [InlineData("""{"definitions":{},"items":[],"modifiers":[],"version":1}""")]
    public void NullDuplicateOrUnknownGraphFieldsAreRejected(string json) =>
        Assert.Throws<JsonException>(() => FrozenGraphAdapter.Read(json));

    [Fact]
    public void OmittedGraphContainersKeepFrozenEmptyDefaults()
    {
        var graph = FrozenGraphAdapter.Read("{}");
        Assert.Empty(graph.Definitions);
        Assert.Empty(graph.Items);
        Assert.Empty(graph.Modifiers);
        Assert.True(DogmaProgramCompiler.Compile(graph, []).Compiled);
    }

    [Fact]
    public void ImportedCycleRemainsExplicitlyUnsupported()
    {
        var source = new DogmaGraph();
        source.Definitions.Add(1, new(1, "controlled-cycle", null, 1, true));
        source.Items.Add(new() { Id = "ship", OwnerId = "pilot", ShipId = "ship" });
        source.Modifiers.Add(new("loop", "ship", 1, "ship", 1, 2, false, 0));
        var input = FrozenGraphAdapter.Read(Wire.Encode(source));
        Assert.Single(input.Modifiers);
        Assert.Equal("DOGMA_CYCLE", Assert.Throws<EngineException>(
            () => new DogmaEvaluator(source).Evaluate("ship", 1)).Code);
        Assert.Equal(GraphError.UnsupportedCycle, DogmaProgramCompiler.Compile(input, [new("ship", 1)]).Error);
    }

    [Fact]
    public void FrozenFormulaDepthAndNodeLimitsRemainAdmissionLimits()
    {
        var source = ControlledImportCases.Fault("formula-left-before-right");
        var formula = new DogmaFormula { Operation = "constant", Constant = 1 };
        for (var i = 0; i < 24; i++) formula = Add(formula, new() { Operation = "constant", Constant = 1 });
        source.Modifiers[0] = source.Modifiers[0] with { Formula = formula };
        var valid = DogmaProgramCompiler.Compile(FrozenGraphAdapter.Read(Wire.Encode(source)), [new("ship", 1)]);
        Assert.True(valid.Compiled, valid.ToString());
        EqualBits(new DogmaEvaluator(source).Evaluate("ship", 1).Value,
            valid.Value!.CreateState().Get(valid.Value.RootSlot(0)));
        source.Modifiers[0] = source.Modifiers[0] with
            { Formula = Add(formula, new() { Operation = "constant", Constant = 1 }) };
        Assert.Throws<JsonException>(() => FrozenGraphAdapter.Read(Wire.Encode(source)));
        Assert.Equal("DOGMA_FORMULA", Assert.Throws<EngineException>(() => new DogmaEvaluator(source)).Code);
        formula = new() { Operation = "constant", Constant = 1 };
        for (var i = 0; i < 6; i++) formula = Add(formula, formula); // 127 nodes, depth 6.
        source.Modifiers[0] = source.Modifiers[0] with { Formula = formula };
        var bounded = DogmaProgramCompiler.Compile(FrozenGraphAdapter.Read(Wire.Encode(source)), [new("ship", 1)]);
        Assert.True(bounded.Compiled, bounded.ToString());
        source.Modifiers[0] = source.Modifiers[0] with
            { Formula = Add(formula, new() { Operation = "constant", Constant = 1 }) }; // 129 nodes, depth 7.
        Assert.Throws<JsonException>(() => FrozenGraphAdapter.Read(Wire.Encode(source)));
        Assert.Equal("DOGMA_FORMULA", Assert.Throws<EngineException>(() => new DogmaEvaluator(source)).Code);
    }

    private static DogmaFormula Add(DogmaFormula left, DogmaFormula right) =>
        new() { Operation = "add", Arguments = [left, right] };

    private static string Code(AttributeFault fault) => fault switch
    {
        AttributeFault.DefaultMissing => "DOGMA_DEFAULT_MISSING",
        AttributeFault.FormulaDomain => "DOGMA_FORMULA_DOMAIN",
        AttributeFault.AssignmentConflict => "DOGMA_ASSIGNMENT_CONFLICT",
        _ => throw new InvalidOperationException("Unexpected controlled fault: " + fault),
    };

    private static void EqualBits(double expected, double actual) =>
        Assert.Equal(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual));
}
