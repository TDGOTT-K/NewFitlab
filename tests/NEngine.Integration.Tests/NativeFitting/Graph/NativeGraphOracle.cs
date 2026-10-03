using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Graph;

internal static class NativeGraphOracle
{
    internal static DogmaGraph Project(EveFitInstancePlan plan)
    {
        var graph = new DogmaGraph();
        foreach (var d in plan.Definitions)
            graph.Definitions.Add(d.Record.Id, new(d.Record.Id, d.Name, d.UnitId, d.DefaultValue, d.Stackable)
                { MinAttributeId = d.MinAttributeId, MaxAttributeId = d.MaxAttributeId });
        foreach (var i in plan.Instances)
            graph.Items.Add(new()
            {
                Id = i.Id, TypeId = i.TypeId, GroupId = i.GroupId, CategoryId = i.CategoryId,
                OwnerId = i.OwnerId, ShipId = i.ShipId, LocationId = i.LocationId, OtherId = i.OtherId,
                Online = i.Online, Overheated = i.Overheated,
                RequiredSkills = i.RequiredSkills.ToDictionary(p => p.Key, p => p.Value),
                Attributes = i.Attributes.ToDictionary(p => p.Key, p => new DogmaValue(p.Value.Value, p.Value.Origin)),
            });
        return graph;
    }

    internal static (DogmaGraph Graph, List<EveSemanticBinding> Bindings) Assemble(EveFitInstancePlan plan,
        SdeStore store, IReadOnlyList<EveNativeEffectSelection> selections, string? expectedFailure = null)
    {
        var graph = Project(plan);
        var diagnostics = new List<EveSemanticBinding>();
        var helper = typeof(DogmaGraph).Assembly.GetType("NEngine.Core.Dogma.DogmaDeclarativeModifiers", true)!;
        var operation = helper.GetMethod("Operation", BindingFlags.Static | BindingFlags.NonPublic)!;
        var bind = helper.GetMethod("Bind", BindingFlags.Static | BindingFlags.NonPublic)!;
        foreach (var s in selections)
        {
            var source = graph.Items.Single(i => i.Id == s.SourceId);
            var effect = store.Read("dogmaEffects", s.EffectId);
            var ordinal = 0;
            try
            {
                foreach (var modifier in effect.GetProperty("modifierInfo").EnumerateArray())
                {
                    var op = (int)operation.Invoke(null, [modifier])!;
                    var targets = EveSemanticTargets.Resolve(store, graph, source, s.EffectId, ordinal,
                        modifier, diagnostics);
                    foreach (var target in targets)
                        graph.Modifiers.Add((DogmaModifier)bind.Invoke(null, [source, s.EffectId, ordinal, modifier,
                            target, op, source.CategoryId == 7 && source.Id != "mode"
                                && effect.GetProperty("effectCategoryID").GetInt32() != 5])!);
                    ordinal++;
                }
            }
            catch (EngineException e) when (expectedFailure is not null)
            { Assert.Equal(expectedFailure, e.Code); return (graph, diagnostics); }
        }
        Assert.Null(expectedFailure);
        return (graph, diagnostics);
    }

    internal static void Compare(AdmittedEveNativeQuery query, DogmaGraph graph,
        IReadOnlyList<EveSemanticBinding> diagnostics)
    {
        Assert.Equal(graph.Definitions.Keys, query.InstancePlan.Definitions.Select(d => d.Record.Id));
        foreach (var d in query.InstancePlan.Definitions)
        {
            var expected = graph.Definitions[d.Record.Id];
            Assert.Equal(expected.Name, d.Name); Assert.Equal(expected.UnitId, d.UnitId);
            StaticDataFixture.Bits(expected.DefaultValue, d.DefaultValue);
            Assert.Equal(expected.Stackable, d.Stackable);
            Assert.Equal(expected.MinAttributeId, d.MinAttributeId);
            Assert.Equal(expected.MaxAttributeId, d.MaxAttributeId);
            Assert.NotEmpty(d.Record.Sources);
        }
        Assert.Equal(graph.Items.Count, query.InstancePlan.Instances.Count);
        for (var n = 0; n < graph.Items.Count; n++)
        {
            var expected = graph.Items[n]; var actual = query.InstancePlan.Instances[n];
            Assert.Equal(expected.Id, actual.Id); Assert.Equal(expected.TypeId, actual.TypeId);
            Assert.Equal(expected.GroupId, actual.GroupId); Assert.Equal(expected.CategoryId, actual.CategoryId);
            Assert.Equal(expected.OwnerId, actual.OwnerId); Assert.Equal(expected.ShipId, actual.ShipId);
            Assert.Equal(expected.LocationId, actual.LocationId); Assert.Equal(expected.OtherId, actual.OtherId);
            Assert.Equal(expected.Online, actual.Online); Assert.Equal(expected.Overheated, actual.Overheated);
            Assert.Equal(expected.RequiredSkills.ToArray(), actual.RequiredSkills.ToArray());
            Assert.Equal(expected.Attributes.Keys, actual.Attributes.Keys);
            foreach (var (id, value) in expected.Attributes)
            {
                StaticDataFixture.Bits(value.Value, actual.Attributes[id].Value);
                Assert.Equal(value.Origin, actual.Attributes[id].Origin);
                Assert.NotEmpty(actual.Attributes[id].Source.Sources);
            }
        }
        var edges = query.Expansions.SelectMany(e => e.Edges).ToArray();
        Assert.Equal(graph.Modifiers.Count, edges.Length);
        for (var i = 0; i < edges.Length; i++)
        {
            var e = graph.Modifiers[i]; var a = edges[i];
            Assert.Equal(e.Id, a.Id); Assert.Equal(e.SourceId, a.SourceId);
            Assert.Equal(e.SourceAttribute, a.SourceAttribute); Assert.Equal(e.TargetId, a.TargetId);
            Assert.Equal(e.TargetAttribute, a.TargetAttribute); Assert.Equal(e.Operation, a.Operation);
            Assert.Equal(e.PenaltyEligible, a.PenaltyEligible); Assert.Equal(e.EffectId, a.EffectId);
            Assert.Equal(e.PenaltyGroup, a.PenaltyGroup); Assert.Null(a.Formula);
        }
        CompareBindings(diagnostics, query.SemanticBindings);
        Assert.Equal(SelectionHash(query.Selections), query.SelectionSha256);
        Assert.Equal(GraphHash(query, graph), query.GraphSha256);
        var evaluator = new DogmaEvaluator(graph);
        var result = query.Evaluate();
        var firstFault = -1;
        var completed = new List<int>();
        foreach (var value in result.Results)
        {
            Assert.Equal(query.Queries[value.RequestIndex], value.Query);
            if (value.Status is not (StaticQueryStatus.Success or StaticQueryStatus.ArithmeticFault)
                && value.Fault == NEngine.Kernel.Attributes.AttributeFault.None) continue;
            try
            {
                var trace = evaluator.Evaluate(value.Query.ItemId, value.Query.AttributeId);
                Assert.Equal(StaticQueryStatus.Success, value.Status);
                Assert.Equal(BitConverter.DoubleToInt64Bits(trace.Value), value.ValueBits);
                Assert.Equal(trace.Origin, value.Origin); completed.Add(value.RequestIndex);
            }
            catch (EngineException e)
            {
                Assert.Equal(Code(value.Fault), e.Code); Assert.Null(value.ValueBits);
                firstFault = value.RequestIndex; break;
            }
        }
        Assert.Equal(firstFault, result.FirstFaultIndex);
        Assert.Equal(completed, result.CompletedRootIndices);
        var again = query.Evaluate();
        Assert.Equal(result.Results, again.Results);
    }

    internal static void CompareBindings(IReadOnlyList<EveSemanticBinding> expected,
        IReadOnlyList<EveDeclarativeSemanticBinding> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            var e = expected[i]; var a = actual[i];
            Assert.Equal(e.SourceId, a.SourceId); Assert.Equal(e.EffectId, a.EffectId);
            Assert.Equal(e.ModifierIndex, a.ModifierIndex); Assert.Equal(e.TargetAttribute, a.TargetAttribute);
            Assert.Equal(e.TargetIds, a.TargetIds); Assert.Equal(e.RuleVersion, a.RuleVersion);
            Assert.Equal(e.BindingState, Snake(a.BindingState.ToString()));
            Assert.Equal(e.ConsumerState, Snake(a.ConsumerState.ToString()));
            Assert.Equal(e.ExecutionState, Snake(a.ExecutionState.ToString()));
        }
    }

    private static string Snake(string name) => string.Concat(name.Select((c, i) =>
        i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
    private static string Code(NEngine.Kernel.Attributes.AttributeFault fault) => fault switch
    {
        NEngine.Kernel.Attributes.AttributeFault.DefaultMissing => "DOGMA_DEFAULT_MISSING",
        NEngine.Kernel.Attributes.AttributeFault.DivideByZero => "DOGMA_DIVIDE_BY_ZERO",
        NEngine.Kernel.Attributes.AttributeFault.AssignmentConflict => "DOGMA_ASSIGNMENT_CONFLICT",
        NEngine.Kernel.Attributes.AttributeFault.NonFinite => "ATTRIBUTE_NONFINITE",
        NEngine.Kernel.Attributes.AttributeFault.BoundRange => "DOGMA_BOUND_RANGE",
        _ => throw new InvalidOperationException(fault.ToString()),
    };

    // Independent byte encoder over the frozen graph, not the new graph or its computed digest.
    internal static string SelectionHash(IReadOnlyList<EveNativeEffectSelection> selections)
    {
        var bytes = new List<byte>(); Text(bytes, "native-selection"); Text(bytes, "native-explicit-graph-v1");
        Int(bytes, selections.Count);
        foreach (var s in selections) { Text(bytes, s.SourceId); Int(bytes, s.EffectId); }
        return Hash(bytes);
    }
    internal static string GraphHash(AdmittedEveNativeQuery query, DogmaGraph graph)
    {
        var b = new List<byte>(); Text(b, "native-graph"); Text(b, "native-explicit-graph-v1");
        var identity = query.Binding;
        Text(b, identity.Format); Text(b, identity.SourceCommit); Int(b, identity.BuildNumber);
        Text(b, identity.OfficialArchiveSha256); Text(b, identity.ManifestSha256);
        Text(b, query.SubsetSha256); Text(b, query.SourceManifestSha256); Text(b, query.InputSha256);
        Text(b, SelectionHash(query.Selections)); Int(b, graph.Definitions.Count);
        foreach (var d in graph.Definitions.Values)
        {
            Int(b, d.Id); b.Add(d.DefaultValue.HasValue ? (byte)1 : (byte)0);
            if (d.DefaultValue.HasValue) Long(b, BitConverter.DoubleToInt64Bits(d.DefaultValue.Value));
            b.Add(d.Stackable ? (byte)1 : (byte)0); Optional(b, d.MinAttributeId); Optional(b, d.MaxAttributeId);
        }
        Int(b, graph.Items.Count);
        foreach (var i in graph.Items)
        {
            Text(b, i.Id); Int(b, i.Attributes.Count);
            foreach (var (id, value) in i.Attributes)
            { Int(b, id); Long(b, BitConverter.DoubleToInt64Bits(value.Value)); }
        }
        Int(b, graph.Modifiers.Count);
        foreach (var m in graph.Modifiers)
        {
            Text(b, m.Id); Text(b, m.SourceId); Int(b, m.SourceAttribute); Text(b, m.TargetId);
            Int(b, m.TargetAttribute); Int(b, m.Operation); b.Add(m.PenaltyEligible ? (byte)1 : (byte)0);
            Int(b, m.EffectId); Text(b, m.PenaltyGroup); b.Add(0);
        }
        return Hash(b);
    }
    private static void Optional(List<byte> b, int? n)
    { b.Add(n.HasValue ? (byte)1 : (byte)0); if (n.HasValue) Int(b, n.Value); }
    private static void Text(List<byte> b, string s)
    { var utf8 = Encoding.UTF8.GetBytes(s); Int(b, utf8.Length); b.AddRange(utf8); }
    private static void Int(List<byte> b, int n)
    { for (var i = 0; i < 4; i++) b.Add((byte)(n >> (i * 8))); }
    private static void Long(List<byte> b, long n)
    { for (var i = 0; i < 8; i++) b.Add((byte)(n >> (i * 8))); }
    private static string Hash(List<byte> bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes.ToArray()));
}
