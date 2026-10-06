using System.Text.Json;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.Reference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.RemoteSensorBoost;

public sealed class RemoteSensorBoostTests
{
    [Theory]
    [InlineData(1963, false, false)] [InlineData(1963, true, false)] [InlineData(1963, true, true)]
    [InlineData(1964, false, false)] [InlineData(1964, true, false)] [InlineData(1964, true, true)]
    public void Natural_unscripted_sources_preserve_every_root_without_receiver_edges(int type, bool active, bool hot)
        => new RemoteSensorBoostFixture(type, active, hot).Check(f =>
        {
            var (reference, plan, _) = RemoteSensorBoostComparisons.Compare(f);
            Assert.Empty(reference.Analysis.Errors); Assert.Empty(reference.Analysis.Warnings);
            RemoteSensorBoostComparisons.NoTargetEdges(f, plan);
            Assert.DoesNotContain(reference.Snapshot!.Graph.Modifiers,
                e => e.SourceId == "module.boost" && e.EffectId == 6427);
            var module = f.Plan.Instances.Single(i => i.Id == "module.boost");
            Assert.Equal(7, module.CategoryId); Assert.Equal(290, module.GroupId);
            Assert.True(module.RequiredSkills.ContainsKey(3433));
            Assert.Equal(active, f.Plan.DeclaredStates.Single(s => s.InstanceId == module.Id).Active);
            Assert.Equal(hot, module.Overheated);
            Assert.Equal(2135, reference.Analysis.SensorBoosts["boost"].TargetResistanceAttributeId);
            Assert.True(reference.Analysis.SensorBoosts["boost"].DisallowAgainstEwImmuneTarget);
        });

    [Theory]
    [InlineData(1963)] [InlineData(1964)]
    public void Generic_empty_expansion_still_requires_adapter(int type)
        => new RemoteSensorBoostFixture(type).Check(f =>
        {
            f.Admit();
            var generic = EveDeclarativeEffectExpansion.Compile(f.Plan, f.Data, "module.boost", 6427);
            Assert.Null(generic.Error); Assert.Empty(generic.Expansion!.Edges);
            Assert.Equal(EveDeclarativeEffectState.RequiresAdapter, generic.Expansion.State);
            var denied = EveNativeGraphAdmission.CompileExpanded(f.Plan, f.Data, [generic.Expansion],
                [new("ship", 9, true)]);
            Assert.Null(denied.Query); Assert.Equal(EveNativeGraphFailure.RequiresAdapter, denied.Error!.Category);
            var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data); f.Actual = actual;
            Assert.Null(actual.Error); RemoteSensorBoostComparisons.NoTargetEdges(f, actual.Plan!);
        });

    [Theory]
    [InlineData(309, -1d)] [InlineData(566, 1001d)] [InlineData(1030, -1d)]
    [InlineData(1028, 1001d)] [InlineData(1029, -1d)] [InlineData(1027, 1001d)]
    [InlineData(73, 0d)]
    public void Source_Validate_has_no_Project_strength_or_positive_cycle_guard(int attribute, double value)
        => new RemoteSensorBoostFixture(active: false).Check(f =>
        {
            // Direct unmodified frozen Validate, separate from subsequent evaluated Project policy.
            var reference = f.Observe(); Assert.Null(reference.Failure);
            var graph = reference.Snapshot!.Graph;
            var module = graph.Items.Single(i => i.Id == "module.boost");
            module.Attributes[attribute] = module.Attributes[attribute] with { Value = value };
            var effect = f.Files.Content.Where(p => Path.GetFileName(p.Key) == "dogmaEffects.jsonl")
                .SelectMany(p => StaticDataFixture.Lines(p.Value))
                .Select(l => JsonDocument.Parse(l).RootElement.Clone())
                .First(r => r.GetProperty("_key").GetInt32() == 6427);
            EveSensorBoost.Validate(graph, module, effect, true);
            f.Edit("typeDogma", f.Type, r => RemoteSensorBoostBoundaryTests.Attribute(r, attribute)["value"] = value);
            f.Admit(); var actual = EveOrdinaryEffectApplication.CompileWithInstallation(f.Plan, f.Data);
            f.Actual = actual; Assert.Null(actual.Error);
            RemoteSensorBoostComparisons.NoTargetEdges(f, actual.Plan!);
        });

    [Fact]
    public void One_bit_difference_is_a_hard_failure()
        => new RemoteSensorBoostFixture().Check(f =>
        {
            var (reference, _, query) = RemoteSensorBoostComparisons.Compare(f);
            var evaluation = query.Evaluate(); var changed = evaluation.Results.ToArray();
            var original = changed[0]; changed[0] = original with
                { Value = BitConverter.Int64BitsToDouble(original.ValueBits!.Value ^ 1) };
            Assert.ThrowsAny<Exception>(() => RemoteSensorBoostComparisons.Evaluation(reference, query,
                new(changed, evaluation.CompletedRootIndices, evaluation.FirstFaultIndex,
                    evaluation.UnsupportedQueryIndex)));
            ReferenceProjection.Edges(reference.Snapshot!, query);
        });
}
