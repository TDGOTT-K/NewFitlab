using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Kernel.Attributes;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.Graph.Qualification.QualificationConsumptionTests;

namespace NEngine.Integration.Tests.NativeFitting.Graph.Qualification;

public sealed class QualificationCompatibilityTests
{
    [Fact]
    public void Root_identity_has_independent_explicit_encoding_and_binds_data_and_order()
    {
        using var f = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        EveNativeQualificationRoot[] roots = [new("ship", 37), new("pilot", 192), new("ship", 37)];
        var plan = EveNativeQualificationRootAdmission.Admit(f.Plan, roots).Plan!;
        var bytes = new List<byte>();
        Text("native-qualification-roots"); Text("native-qualification-roots-v1");
        var b = f.Plan.Binding;
        Text(b.Format); Text(b.SourceCommit); Int(b.BuildNumber);
        Text(b.OfficialArchiveSha256); Text(b.ManifestSha256);
        Text(f.Plan.SubsetSha256); Text(f.Plan.SourceManifestSha256); Text(f.Plan.InputSha256);
        Int(roots.Length);
        foreach (var root in roots) { Text(root.ItemId); Int(root.AttributeId); }
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes.ToArray())), plan.RootPlanSha256);
        Assert.NotEqual(plan.RootPlanSha256, EveNativeQualificationRootAdmission.Admit(f.Plan,
            [roots[1], roots[0], roots[2]]).Plan!.RootPlanSha256);
        var changed = NativeGraphFixture.Files(source: 3);
        using var other = new EffectFixture(changed, EffectFixture.Request());
        Assert.NotEqual(f.Plan.SubsetSha256, other.Plan.SubsetSha256);
        Assert.NotEqual(plan.RootPlanSha256,
            EveNativeQualificationRootAdmission.Admit(other.Plan, roots).Plan!.RootPlanSha256);
        Assert.Equal(Query(f, roots).GraphSha256, Query(f, []).GraphSha256);
        void Int(int n) { for (var i = 0; i < 4; i++) bytes.Add((byte)(n >> (8 * i))); }
        void Text(string value) { var utf8 = Encoding.UTF8.GetBytes(value); Int(utf8.Length); bytes.AddRange(utf8); }
    }

    [Fact]
    public void Original_internal_query_and_explanation_constructors_are_real_and_callable()
    {
        using var f = new EffectFixture(NativeGraphFixture.Files(), EffectFixture.Request());
        var original = NativeGraphFixture.Query(f);
        object Field(string name) => typeof(AdmittedEveNativeQuery)
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(original)!;
        var preparations = Field("preparations");
        var compiled = Assert.IsType<CompiledAttributeGraph>(Field("compiled"));
        var graph = new AttributeGraph(f.Plan.Definitions.Select(d => new AttributeDefinition(
            d.Record.Id, d.DefaultValue, d.Stackable, d.MinAttributeId, d.MaxAttributeId)).ToArray(),
            f.Plan.Instances.Select(i => new AttributeItem(i.Id,
                i.Attributes.ToDictionary(p => p.Key, p => p.Value.Value))).ToArray(), []);
        var constructor = Constructor(typeof(AdmittedEveNativeQuery), typeof(EveFitInstancePlan),
            typeof(IReadOnlyList<EveNativeEffectSelection>), typeof(IReadOnlyList<StaticAttributeQuery>),
            typeof(IReadOnlyList<EveDeclarativeEffectPlan>), typeof(IReadOnlyList<EveDeclarativeSemanticBinding>),
            preparations.GetType(), typeof(CompiledAttributeGraph), typeof(int[]), typeof(int), typeof(string),
            typeof(AttributeGraph), typeof(List<EveNativeEdgeSource>));
        var query = Assert.IsType<AdmittedEveNativeQuery>(constructor.Invoke([f.Plan, original.Selections,
            original.Queries, original.Expansions, original.SemanticBindings, preparations, compiled,
            Field("rootIndices"), -1, original.SelectionSha256, graph, new List<EveNativeEdgeSource>()]));
        Assert.Equal(original.GraphSha256, query.GraphSha256);
        ServiceAssertions.Evaluation(original.Evaluate(), query.Evaluate());
        var explanation = query.ExplainInitialEvaluation();
        var copy = Assert.IsType<EveNativeQueryExplanation>(Constructor(typeof(EveNativeQueryExplanation),
            typeof(AdmittedEveNativeQuery), typeof(EveNativeQueryEvaluation),
            typeof(IReadOnlyList<EveNativeExplanationEvent>), typeof(IReadOnlyList<EveNativeExplanationSlot>),
            typeof(IReadOnlyList<EveNativeExplanationRead>)).Invoke([query, explanation.Evaluation,
                explanation.Events, explanation.Slots, explanation.Reads]));
        Assert.Same(explanation.Evaluation, copy.Evaluation); Assert.Same(explanation.Reads, copy.Reads);
        var slot = explanation.Slots[0];
        var slotCopy = Assert.IsType<EveNativeExplanationSlot>(Constructor(typeof(EveNativeExplanationSlot),
            typeof(AttributeReplaySlot), typeof(AttributeKey), typeof(EveFitInstance), typeof(EveAttributeMetadata),
            typeof(EveUnitMetadata), typeof(EveFitInstanceValue), typeof(string), typeof(EveStaticRecord))
            .Invoke([slot.ReplaySlot, slot.Key, slot.Item, slot.Definition, slot.Unit,
                slot.ExplicitValue, slot.Origin, slot.BaseSource]));
        Assert.Same(slot.BaseSource, slotCopy.BaseSource); Assert.Equal(slot.ReplaySlot, slotCopy.ReplaySlot);
        var action = explanation.Events[0];
        var eventCopy = Assert.IsType<EveNativeExplanationEvent>(Constructor(typeof(EveNativeExplanationEvent),
            typeof(AttributeReplayEvent), typeof(AttributeKey), typeof(AttributeKey?), typeof(EveNativeEdgeSource))
            .Invoke([action.ReplayEvent, action.Key, action.RelatedKey, action.Modifier]));
        Assert.Equal(action.ReplayEvent, eventCopy.ReplayEvent); Assert.Same(action.Modifier, eventCopy.Modifier);
        var read = explanation.Reads[0];
        var readCopy = Assert.IsType<EveNativeExplanationRead>(Constructor(typeof(EveNativeExplanationRead),
            typeof(int), typeof(int), typeof(int), typeof(AttributeKey), typeof(EveNativeQueryValue))
            .Invoke([read.RequestIndex, read.RootOrdinal, read.Slot, read.Key, read.Result]));
        Assert.Same(read.Result, readCopy.Result); Assert.Equal(read.RootOrdinal, readCopy.RootOrdinal);
    }

    private static ConstructorInfo Constructor(Type type, params Type[] parameters)
    {
        var result = type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            null, parameters, null);
        Assert.NotNull(result);
        Assert.All(result.GetParameters(), parameter => Assert.False(parameter.IsOptional));
        return result;
    }
}
