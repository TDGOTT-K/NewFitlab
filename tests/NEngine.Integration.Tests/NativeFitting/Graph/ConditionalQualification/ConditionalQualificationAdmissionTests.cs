using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Integration.Tests.Host.Static;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph.Explanation;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;
using static NEngine.Integration.Tests.NativeFitting.Graph.ConditionalQualification.ConditionalFixture;

namespace NEngine.Integration.Tests.NativeFitting.Graph.ConditionalQualification;

public sealed class ConditionalQualificationAdmissionTests
{
    [Fact]
    public void Cold_admission_owns_roots_spans_and_identity_encodes_all_candidates_in_order()
    {
        using var f = new EffectFixture(Files(), EffectFixture.Request());
        EveNativeQualificationRoot[] roots = [.. Roots(), new("ship", 37), .. Roots("module.gun10", "charge.gun10")];
        EveNativeReloadRootSpan[] spans =
            [new(0, "module.gun2", "charge.gun2"), new(5, "module.gun10", "charge.gun10")];
        var admitted = EveNativeQualificationRootAdmission.AdmitWithReloadSpans(f.Plan, roots, spans).Plan!;
        Assert.Same(f.Plan, admitted.InstancePlan);
        Assert.Equal(Identity(f.Plan, roots, spans), admitted.RootPlanSha256);
        var sha = admitted.RootPlanSha256; roots[4] = new("pilot", 192); spans[0] = spans[1];
        Assert.Equal("ship", admitted.Roots[4].ItemId); Assert.Equal(0, admitted.ReloadSpans[0].SelectorOrdinal);
        Assert.Equal(sha, admitted.RootPlanSha256);
        Assert.NotEqual(sha, EveNativeQualificationRootAdmission.AdmitWithReloadSpans(f.Plan,
            roots, admitted.ReloadSpans).Plan!.RootPlanSha256);
        ExplanationAssertions.ReadOnly(admitted.Roots); ExplanationAssertions.ReadOnly(admitted.ReloadSpans);
        var other = EveFitInstanceAdmission.Compile(InstanceFixture.Bytes(EffectFixture.Request()), f.Data).Plan!;
        Assert.Equal(f.Plan.InputSha256, other.InputSha256);
        Assert.Equal(EveNativeGraphFailure.DataBinding, EveNativeGraphAdmission.CompileExpandedQualified(other,
            f.Data, [], [new("ship", 37)], admitted).Error!.Category);
        var q = Query(f); var noSpans = Query(f, spans: []);
        Assert.Equal(noSpans.GraphSha256, q.GraphSha256);
        Assert.Equal(noSpans.SelectionSha256, q.SelectionSha256); Assert.Equal(noSpans.RuleVersion, q.RuleVersion);
        Assert.NotEqual(noSpans.RootPlanSha256, q.RootPlanSha256);
    }

    [Fact]
    public void Empty_spans_preserve_v1_sha_eager_behavior_and_old_record_shape()
    {
        using var f = new EffectFixture(Files(), EffectFixture.Request());
        var roots = Roots();
        var oldPlan = EveNativeQualificationRootAdmission.Admit(f.Plan, roots).Plan!;
        var newPlan = EveNativeQualificationRootAdmission.AdmitWithReloadSpans(f.Plan, roots, []).Plan!;
        Assert.Equal(oldPlan.RootPlanSha256, newPlan.RootPlanSha256);
        Assert.Empty(newPlan.ReloadSpans);
        var q = Query(f, spans: []);
        var expansions = q.Expansions;
        var old = EveNativeGraphAdmission.CompileExpandedQualified(f.Plan,
            f.Data, expansions, q.Queries, oldPlan).Query!;
        var expected = old.ExplainInitialEvaluation(); var actual = q.ExplainInitialEvaluation();
        ServiceAssertions.Evaluation(expected.Evaluation, actual.Evaluation);
        Assert.Equal(expected.Slots.Select(s => s.ReplaySlot), actual.Slots.Select(s => s.ReplaySlot));
        Assert.Equal(expected.Events.Select(s => s.ReplayEvent), actual.Events.Select(s => s.ReplayEvent));
        Assert.Equal(StateOfOld(q.BeginQualifiedEvaluation()).Program.SlotCount,
            StateOfOld(q.BeginQualifiedEvaluation()).RecomputeCount);
        var read = actual.Evaluation.Qualification!.Reads[0];
        Assert.Null(read.PlanOrdinal); Assert.DoesNotContain("PlanOrdinal", JsonSerializer.Serialize(read));
        var (index, key, slot, status, value, fault, location, source) = read;
        Assert.Equal(read, new EveNativeQualificationRead(index, key, slot, status, value, fault, location, source));
        var capability = new EveNativeQualificationCapability(2, GraphError.UnsupportedCycle, "root");
        var (readIndex, error, path) = capability;
        Assert.Equal(capability, new EveNativeQualificationCapability(readIndex, error, path));
        Assert.DoesNotContain("PlanOrdinal", JsonSerializer.Serialize(capability));
    }

    [Fact]
    public void Invalid_spans_are_typed_cold_rejections_without_changing_original_root_validation()
    {
        using var f = new EffectFixture(Files(), EffectFixture.Request());
        var valid = new EveNativeReloadRootSpan(0, "module.gun2", "charge.gun2");
        EveNativeQualificationRoot[] roots = [.. Roots(), .. Roots("module.gun10", "charge.gun10")];
        void Rejected(EveNativeReloadRootSpan[]? spans, EveNativeQualificationRoot[]? candidates,
            EveNativeQualificationRootFailure category)
        {
            var r = EveNativeQualificationRootAdmission.AdmitWithReloadSpans(f.Plan, candidates!, spans!);
            Assert.Null(r.Plan); Assert.Equal(category, r.Error!.Category);
        }
        Rejected(null, roots, EveNativeQualificationRootFailure.ReloadSpans);
        Rejected([null!], roots, EveNativeQualificationRootFailure.ReloadSpan);
        foreach (var ordinal in new[] { -1, 5, int.MaxValue })
            Rejected([valid with { SelectorOrdinal = ordinal }], roots, EveNativeQualificationRootFailure.ReloadSpan);
        Rejected([valid with { ModuleId = " " }], roots, EveNativeQualificationRootFailure.ReloadSpan);
        Rejected([valid with { ChargeId = "missing" }], roots, EveNativeQualificationRootFailure.ReloadPair);
        Rejected([valid with { ChargeId = "charge.gun10" }], roots, EveNativeQualificationRootFailure.ReloadPair);
        Rejected([valid with { ModuleId = "ship" }], roots, EveNativeQualificationRootFailure.ReloadPair);
        Rejected([valid with { ChargeId = "module.gun2" }], roots, EveNativeQualificationRootFailure.ReloadPair);
        Rejected([valid, valid], roots, EveNativeQualificationRootFailure.ReloadSpan);
        Rejected([new(4, "module.gun10", "charge.gun10"), valid], roots,
            EveNativeQualificationRootFailure.ReloadSpan);
        Rejected([valid, valid with { SelectorOrdinal = 2 }], roots, EveNativeQualificationRootFailure.ReloadSpan);
        for (var i = 0; i < 4; i++)
        {
            var bad = roots.ToArray(); bad[i] = new("ship", 37);
            Rejected([valid], bad, EveNativeQualificationRootFailure.ReloadSpan);
        }
        Rejected([valid], null, EveNativeQualificationRootFailure.Roots);
        Rejected([valid], [null!], EveNativeQualificationRootFailure.Root);
        Rejected([valid], [new("missing", 56)], EveNativeQualificationRootFailure.UnknownItem);
        Rejected([valid], [new("ship", 99999)], EveNativeQualificationRootFailure.UnknownAttribute);
        Assert.Equal(EveNativeQualificationRootFailure.Instances, EveNativeQualificationRootAdmission
            .AdmitWithReloadSpans(null!, roots, [valid]).Error!.Category);
    }

    [Fact]
    public void Pairing_uses_categories_and_both_other_links_instead_of_id_prefixes_or_same_item()
    {
        using var f = new EffectFixture(Files(), EffectFixture.Request());
        var module = f.Plan.Instances.Single(i => i.Id == "module.gun2");
        var charge = f.Plan.Instances.Single(i => i.Id == "charge.gun2");
        using var document = JsonDocument.Parse(InstanceFixture.Bytes(EffectFixture.Request()));
        var input = typeof(EveFitInstancePlan).Assembly.GetType("NEngine.Admission.NativeFitting.EveFitInput")!
            .GetMethod("Read", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [document.RootElement, 3503375])!;
        EveFitInstance Copy(EveFitInstance i, string id, string? other) => (EveFitInstance)typeof(EveFitInstance)
            .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).Single().Invoke(
                [id, i.TypeId, i.GroupId, i.CategoryId, i.LocationId, other, i.Online, i.Overheated,
                    i.Attributes.ToDictionary(p => p.Key, p => p.Value),
                    i.RequiredSkills.ToDictionary(p => p.Key, p => p.Value), i.TypeSource]);
        EveFitInstancePlan Plan(string? chargeOther) => (EveFitInstancePlan)typeof(EveFitInstancePlan)
            .GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).Single().Invoke(
                [f.Plan.InputSha256, f.Data, input,
                    new List<EveFitInstance> { Copy(module, "alpha", "beta"), Copy(charge, "beta", chargeOther) },
                    new List<EveFitDeclaredState>(), new List<EveFitInstanceDiagnostic>()]);
        var valid = Plan("alpha");
        Assert.True(EveNativeQualificationRootAdmission.AdmitWithReloadSpans(valid, Roots("alpha", "beta"),
            [new(0, "alpha", "beta")]).Succeeded);
        var broken = Plan("wrong");
        Assert.Equal(EveNativeQualificationRootFailure.ReloadPair, EveNativeQualificationRootAdmission
            .AdmitWithReloadSpans(broken, Roots("alpha", "beta"), [new(0, "alpha", "beta")]).Error!.Category);
    }

    private static NEngine.Kernel.Attributes.AttributeState StateOfOld(EveNativeQualificationSession session)
        => (NEngine.Kernel.Attributes.AttributeState)typeof(EveNativeQualificationSession)
            .GetField("state", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session)!;

    private static string Identity(EveFitInstancePlan plan, EveNativeQualificationRoot[] roots,
        EveNativeReloadRootSpan[] spans)
    {
        var bytes = new List<byte>();
        Text("native-qualification-reload-roots"); Text("native-qualification-reload-roots-v1");
        var b = plan.Binding; Text(b.Format); Text(b.SourceCommit); Int(b.BuildNumber);
        Text(b.OfficialArchiveSha256); Text(b.ManifestSha256); Text(plan.SubsetSha256);
        Text(plan.SourceManifestSha256); Text(plan.InputSha256); Int(roots.Length);
        foreach (var root in roots) { Text(root.ItemId); Int(root.AttributeId); }
        Int(spans.Length);
        foreach (var span in spans) { Int(span.SelectorOrdinal); Text(span.ModuleId); Text(span.ChargeId); }
        return Convert.ToHexStringLower(SHA256.HashData(bytes.ToArray()));
        void Int(int n) { for (var i = 0; i < 4; i++) bytes.Add((byte)(n >> (8 * i))); }
        void Text(string s) { var value = Encoding.UTF8.GetBytes(s); Int(value.Length); bytes.AddRange(value); }
    }
}
