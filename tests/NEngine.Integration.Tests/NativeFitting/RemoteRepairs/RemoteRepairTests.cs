using System.Text.Json;
using System.Text.Json.Nodes;
using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.RemoteRepairs;

public sealed class RemoteRepairTests
{
    [Theory]
    [InlineData(3586, false, false)] [InlineData(3586, true, false)] [InlineData(3586, true, true)]
    [InlineData(11355, false, false)] [InlineData(11355, true, false)] [InlineData(11355, true, true)]
    [InlineData(27932, false, false)] [InlineData(27932, true, false)] [InlineData(27932, true, true)]
    public void Natural_conventional_remote_repairs_preserve_every_root_without_HP_edges(
        int type, bool active, bool hot)
        => new RemoteRepairFixture(type, active, hot).Check(f =>
        {
            var (reference, plan, _) = RemoteRepairComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); Assert.Empty(reference.Analysis.Warnings);
            RemoteRepairComparisons.NoRepairEdges(f, plan);
            Assert.DoesNotContain(reference.Snapshot!.Graph.Modifiers,
                e => e.SourceId == "module.rep" && e.EffectId == f.Effect);
            var module = f.Plan.Instances.Single(i => i.Id == "module.rep");
            Assert.Equal(7, module.CategoryId);
            Assert.Equal(f.Effect == 6186 ? 41 : f.Effect == 6188 ? 325 : 585, module.GroupId);
            Assert.Equal(active, f.Plan.DeclaredStates.Single(s => s.InstanceId == module.Id).Active);
            Assert.Equal(hot, module.Overheated);
            var repair = reference.Analysis.Repairs["rep"];
            Assert.Equal("remote", repair.Payload.Targeting); Assert.Equal("completion", repair.Payload.AmountSampling);
            Assert.Equal(f.Effect == 6186 ? "shield" : f.Effect == 6188 ? "armor" : "hull", repair.Payload.Layer);
            Assert.NotNull(repair.RemoteRange);
        });

    [Theory]
    [InlineData(3586)] [InlineData(11355)] [InlineData(27932)]
    public void Generic_empty_declaration_still_cannot_fabricate_repair_runtime(int type)
        => new RemoteRepairFixture(type).Check(f =>
        {
            f.Admit(); var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "module.rep", f.Effect);
            Assert.Null(generic.Error); Assert.Empty(generic.Expansion!.Edges);
            Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, generic.Expansion.State);
            var denied = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, [generic.Expansion],
                [new("ship", 9, true)]);
            Assert.Null(denied.Query); Assert.Equal(EveNativeGraphFailure.RequiresAdapter, denied.Error!.Category);
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Error); RemoteRepairComparisons.NoRepairEdges(f, actual.Plan!);
        });

    [Theory]
    [InlineData(3586, 2796)] [InlineData(3586, 2797)]
    [InlineData(11355, 2796)] [InlineData(11355, 2797)]
    [InlineData(27932, 2796)] [InlineData(27932, 2797)]
    public void Source_Validate_does_not_invent_the_later_Project_spool_guard(int type, int attribute)
        => new RemoteRepairFixture(type, active: false).Check(f =>
        {
            var reference = f.Observe(); Assert.Null(reference.Failure);
            var graph = reference.Snapshot!.Graph; var module = graph.Items.Single(i => i.Id == "module.rep");
            module.Attributes[attribute] = module.Attributes[f.Amount] with { Value = 1d };
            var effect = f.Files.Content.Where(p => Path.GetFileName(p.Key) == "dogmaEffects.jsonl")
                .SelectMany(p => StaticDataFixture.Lines(p.Value))
                .Select(l => JsonDocument.Parse(l).RootElement.Clone())
                .First(r => r.GetProperty("_key").GetInt32() == f.Effect);
            EveRepairs.Validate(graph, module, effect, true);
            var evaluator = new DogmaEvaluator(graph);
            StaticDataFixture.Bits(1d, evaluator.Evaluate(module.Id, attribute).Value);
            var error = Assert.Throws<EngineException>(() => EveRepairs.Project(evaluator, module,
                new EveFitItem { Id = "rep", TypeId = type, Active = false }, f.Effect));
            Assert.Equal("EVE_REPAIR_SPOOL_UNSUPPORTED", error.Code);
            Assert.Equal("Nonzero repair spool parameters require their own lifecycle adapter.", error.Message);
            Assert.Null(error.Details); Assert.Null(error.Issues);
            f.Edit("typeDogma", type, r =>
            {
                var attrs = r["dogmaAttributes"]!.AsArray();
                var old = attrs.SingleOrDefault(a => a!["attributeID"]!.GetValue<int>() == attribute);
                if (old is not null) attrs.Remove(old);
                attrs.Add(new JsonObject { ["attributeID"] = attribute, ["value"] = 1d });
            });
            f.Admit(); var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
            f.Actual = actual; Assert.Null(actual.Error); RemoteRepairComparisons.NoRepairEdges(f, actual.Plan!);
        });

    [Fact]
    public void One_altered_bit_or_missing_graph_edge_is_a_hard_failure()
        => new RemoteRepairFixture().Check(f =>
        {
            var (reference, plan, query) = RemoteRepairComparisons.Compare(f);
            var evaluation = query.Evaluate(); var changed = evaluation.Results.ToArray();
            var original = changed[0]; changed[0] = original with
                { Value = BitConverter.Int64BitsToDouble(original.ValueBits!.Value ^ 1) };
            Assert.ThrowsAny<Exception>(() => RemoteRepairComparisons.Evaluation(reference, query,
                new(changed, evaluation.CompletedRootIndices, evaluation.FirstFaultIndex,
                    evaluation.UnsupportedQueryIndex)));
            var expansion = plan.Expansions.First(e => e.Edges.Count > 0);
            var admitted = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data,
                plan.Expansions.Where(e => !ReferenceEquals(e, expansion)).ToArray(), query.Queries);
            Assert.Null(admitted.Error);
            Assert.ThrowsAny<Exception>(() => ReferenceProjection.Edges(reference.Snapshot!, admitted.Query!));
        });
}
