using NEngine.Admission.NativeFitting;
using NEngine.Core.Data;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Scanners;

public sealed class ScannerTests
{
    public static IEnumerable<object[]> NaturalStates()
    {
        foreach (var type in new[] { 442, 443, 1855, 2038, 6131, 6135, 6527 })
            foreach (var state in new[] { 0, 1, 2 }) yield return [type, state];
    }

    [Theory]
    [MemberData(nameof(NaturalStates))]
    public void Every_natural_scanner_state_preserves_both_public_entries_and_all_roots(int type, int state)
        => new ScannerFixture(type, active: state == 2, online: state != 0).Check(f =>
        {
            var (reference, plan, _) = ScannerComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); Assert.Empty(reference.Analysis.Warnings);
            ScannerComparisons.NoScannerEdges(f, plan, state == 2
                ? EveOrdinaryEffectState.OutsideStaticProjection : EveOrdinaryEffectState.InactiveState);
            var module = f.Plan.Instances.Single(i => i.Id == "module.scanner");
            Assert.Equal(7, module.CategoryId); Assert.Equal(f.Effect == 46 ? 48 : 47, module.GroupId);
            Assert.True(module.RequiredSkills.ContainsKey(3426)); Assert.Equal(state != 0, module.Online);
            Assert.Equal(state == 2, f.Plan.DeclaredStates.Single(s => s.InstanceId == module.Id).Active);
            Assert.DoesNotContain(reference.Snapshot!.Graph.Modifiers,
                e => e.SourceId == module.Id && e.EffectId == f.Effect);
            if (state != 2) Assert.Empty(reference.Analysis.Capacitor!.Consumers);
        });

    [Fact]
    public void Fixed_seven_types_cover_the_frozen_published_scanner_family()
    {
        var store = new SdeStore(ScannerFixture.FullStorePath);
        var types = store.Records("types").Where(t => t.GetProperty("groupID").GetInt32() is 47 or 48
            && t.TryGetProperty("published", out var flag) && flag.GetBoolean())
            .Select(t => t.GetProperty("_key").GetInt32()).Order();
        Assert.Equal(new[] { 442, 443, 1855, 2038, 6131, 6135, 6527 }.Order(), types);
    }

    [Theory]
    [InlineData(442)] [InlineData(443)]
    public void Generic_empty_scanner_declaration_cannot_create_scanned_results(int type)
        => new ScannerFixture(type).Check(f =>
        {
            f.Admit(); var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data,
                "module.scanner", f.Effect);
            Assert.Null(generic.Error); Assert.Empty(generic.Expansion!.Edges);
            Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, generic.Expansion.State);
            var denied = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, [generic.Expansion],
                [new("ship", 9, true)]);
            Assert.Null(denied.Query); Assert.Equal(EveNativeGraphFailure.RequiresAdapter, denied.Error!.Category);
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Error); ScannerComparisons.NoScannerEdges(f, actual.Plan!);
        });

    [Fact]
    public void One_altered_bit_or_missing_graph_edge_is_a_hard_failure()
        => new ScannerFixture().Check(f =>
        {
            var (reference, plan, query) = ScannerComparisons.Compare(f);
            var evaluation = query.Evaluate(); var changed = evaluation.Results.ToArray();
            var original = changed[0]; changed[0] = original with
                { Value = BitConverter.Int64BitsToDouble(original.ValueBits!.Value ^ 1) };
            Assert.ThrowsAny<Exception>(() => ScannerComparisons.Evaluation(reference, query,
                new(changed, evaluation.CompletedRootIndices, evaluation.FirstFaultIndex,
                    evaluation.UnsupportedQueryIndex)));
            var expansion = plan.Expansions.First(e => e.Edges.Count > 0);
            var admitted = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data,
                plan.Expansions.Where(e => !ReferenceEquals(e, expansion)).ToArray(), query.Queries);
            Assert.Null(admitted.Error);
            Assert.ThrowsAny<Exception>(() => ReferenceProjection.Edges(reference.Snapshot!, admitted.Query!));
        });
}
