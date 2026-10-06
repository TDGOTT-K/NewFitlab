using NEngine.Admission.NativeFitting;
using NEngine.Core;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.TargetedEwar;

public sealed class TargetedEwarTests
{
    [Theory]
    [InlineData(526, false, false)] [InlineData(526, true, false)] [InlineData(526, true, true)]
    [InlineData(527, false, false)] [InlineData(527, true, false)] [InlineData(527, true, true)]
    [InlineData(12709, false, false)] [InlineData(12709, true, false)] [InlineData(12709, true, true)]
    [InlineData(19806, false, false)] [InlineData(19806, true, false)] [InlineData(19806, true, true)]
    [InlineData(41040, false, false)] [InlineData(41040, true, false)] [InlineData(41040, true, true)]
    public void Natural_sources_preserve_all_public_roots_without_target_edges(int type, bool active, bool hot)
        => new TargetedEwarFixture(type, active, hot).Check(f =>
        {
            var (reference, plan, _) = TargetedEwarComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); Assert.Empty(reference.Analysis.Warnings);
            TargetedEwarComparisons.NoTargetEdges(f, plan);
            Assert.DoesNotContain(reference.Snapshot!.Graph.Modifiers,
                e => e.SourceId == "module.ewar" && e.EffectId == f.Effect);
            var module = f.Plan.Instances.Single(i => i.Id == "module.ewar");
            Assert.Equal(7, module.CategoryId);
            Assert.Equal(type == 41040 ? 1672 : f.Effect == 6425 ? 379 : 65, module.GroupId);
            Assert.True(module.RequiredSkills.ContainsKey(f.Skill));
            Assert.Equal(active, f.Plan.DeclaredStates.Single(s => s.InstanceId == module.Id).Active);
            Assert.Equal(hot, module.Overheated);
        });

    [Theory]
    [InlineData(526)] [InlineData(12709)] [InlineData(41040)]
    public void Generic_empty_still_requires_adapter_and_cannot_create_receiver_edges(int type)
        => new TargetedEwarFixture(type).Check(f =>
        {
            f.Admit();
            var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "module.ewar", f.Effect);
            Assert.Null(generic.Error); Assert.Empty(generic.Expansion!.Edges);
            Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, generic.Expansion.State);
            var denied = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, [generic.Expansion],
                [new("ship", 9, true)]);
            Assert.Null(denied.Query); Assert.Equal(EveNativeGraphFailure.RequiresAdapter, denied.Error!.Category);
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Error); TargetedEwarComparisons.NoTargetEdges(f, actual.Plan!);
        });

    [Theory]
    [InlineData(526, 0d)] [InlineData(526, 5d)] [InlineData(526, -101d)]
    [InlineData(12709, 0d)] [InlineData(12709, -5d)]
    [InlineData(41040, 0d)] [InlineData(41040, 5d)] [InlineData(41040, -101d)]
    public void Source_Validate_accepts_finite_strength_without_inventing_Project_range(int type, double strength)
        => new TargetedEwarFixture(type, active: false).Check(f =>
        {
            // This is the public source-validation boundary, separate from full fitting's later Project.
            var reference = f.Observe(); Assert.Null(reference.Failure);
            var graph = reference.Snapshot!.Graph;
            var module = graph.Items.Single(i => i.Id == "module.ewar");
            module.Attributes[f.Strength] = module.Attributes[f.Strength] with { Value = strength };
            var effect = f.Files.Content.Where(p => System.IO.Path.GetFileName(p.Key) == "dogmaEffects.jsonl")
                .SelectMany(p => EveStaticData.StaticDataFixture.Lines(p.Value))
                .Select(l => System.Text.Json.JsonDocument.Parse(l).RootElement.Clone())
                .First(r => r.GetProperty("_key").GetInt32() == f.Effect);
            EveEwar.Validate(graph, module, effect, true);
            f.Edit("typeDogma", type, r => TargetedEwarBoundaryTests.Attribute(r, f.Strength)["value"] = strength);
            f.Admit();
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Error); TargetedEwarComparisons.NoTargetEdges(f, actual.Plan!);
            // Frozen evaluation applies the source-declared minimum bound before Project.
            if (strength == -101d)
            {
                var (bounded, plan, _) = TargetedEwarComparisons.Compare(f);
                Assert.Empty(bounded.Analysis.Errors); Assert.Empty(bounded.Analysis.Warnings);
                TargetedEwarComparisons.NoTargetEdges(f, plan);
                Assert.Equal(2266, bounded.Definitions[f.Strength].MinAttributeId);
                EveStaticData.StaticDataFixture.Bits(bounded.BaseTraces!["module.ewar/" + f.Strength].Value,
                    bounded.Analysis.Ewar["ewar"].StrengthPercent);
            }
            else
            {
                // Other finite source-valid controls violate the distinct later Project value policy.
                var error = Assert.Throws<EngineException>(() => f.Observe());
                Assert.Equal("EVE_EWAR_VALUE", error.Code);
                Assert.Equal("Invalid fitted targeted-effect parameters.", error.Message);
                Assert.Null(error.Details); Assert.Null(error.Issues);
            }
        });

    [Fact]
    public void One_bit_difference_is_a_hard_failure()
        => new TargetedEwarFixture().Check(f =>
        {
            var (reference, _, query) = TargetedEwarComparisons.Compare(f);
            var evaluation = query.Evaluate(); var changed = evaluation.Results.ToArray();
            var original = changed[0]; changed[0] = original with
                { Value = BitConverter.Int64BitsToDouble(original.ValueBits!.Value ^ 1) };
            Assert.ThrowsAny<Exception>(() => TargetedEwarComparisons.Evaluation(reference, query,
                new(changed, evaluation.CompletedRootIndices, evaluation.FirstFaultIndex,
                    evaluation.UnsupportedQueryIndex)));
            ReferenceProjection.Edges(reference.Snapshot!, query);
        });
}
