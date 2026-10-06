using System.Text.Json;
using NEngine.Core.Data;
using NEngine.Integration.Tests.EveStaticData;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.BurstJammers;

public sealed class BurstJammerTests
{
    internal static readonly int[] Types = [580, 2117, 5361, 5363, 5365, 20581,
        40690, 40691, 40692, 40693, 40694];

    public static IEnumerable<object[]> Natural()
    {
        foreach (var type in Types)
        {
            yield return [type, true, false, true]; yield return [type, true, true, true];
            yield return [type, false, false, true]; yield return [type, false, false, false];
        }
    }

    [Theory, MemberData(nameof(Natural))]
    public void Natural_both_public_entries_match_all_roots_bits_AST_and_sources(
        int type, bool active, bool hot, bool online)
        => new BurstJammerFixture(type, active, hot, online: online).Check(f =>
        {
            var compared = BurstJammerComparisons.Compare(f);
            BurstJammerComparisons.NoTargetEdges(f, compared.Plan, active);
            Assert.Empty(compared.Reference.Analysis.Ecm);
            if (!active) Assert.Empty(compared.Reference.Analysis.Capacitor!.Consumers);
            Assert.DoesNotContain(compared.Plan.Expansions, e => e.EffectId == 6714);
        });

    [Fact]
    public void Published_family_matches_the_frozen_eleven_real_types()
    {
        var store = new SdeStore(BurstJammerFixture.FullStorePath);
        Assert.Equal(Types.Order(), store.Records("types")
            .Where(r => r.GetProperty("groupID").GetInt32() == 80 && r.GetProperty("published").GetBoolean())
            .Select(r => r.GetProperty("_key").GetInt32()).Order());
    }

    [Theory]
    [InlineData(1)] [InlineData(5)]
    public void Real_direct_skill_levels_preserve_source_cycle_and_all_bits(int level)
        => new BurstJammerFixture().Check(f =>
        {
            f.Request["skills"]!["3427"] = level;
            var compared = BurstJammerComparisons.Compare(f);
            BurstJammerComparisons.NoTargetEdges(f, compared.Plan);
        });

    [Theory]
    [InlineData(640)] [InlineData(22436)]
    public void Real_source_hull_roles_preserve_all_graph_bits(int hull)
        => new BurstJammerFixture(ship: hull).Check(f =>
        {
            // Original StaticBurstJammerTests training inputs, not inferred hull multipliers.
            f.SkillLevel(19759, 5);
            if (hull == 22436) f.SkillLevel(28656, 5);
            var compared = BurstJammerComparisons.Compare(f);
            BurstJammerComparisons.NoTargetEdges(f, compared.Plan);
        });

    [Fact]
    public void Full_graph_comparison_detects_a_real_one_bit_control()
        => new BurstJammerFixture().Check(f =>
        {
            var compared = BurstJammerComparisons.Compare(f);
            var key = compared.Query.Queries[0];
            var trace = compared.Reference.BaseTraces![key.ItemId + "/" + key.AttributeId];
            var bits = BitConverter.DoubleToUInt64Bits(trace.Value);
            StaticDataFixture.Bits(trace.Value, BitConverter.UInt64BitsToDouble(bits));
            Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => StaticDataFixture.Bits(trace.Value,
                BitConverter.UInt64BitsToDouble(bits ^ 1)));
            var evaluation = compared.Query.EvaluateInitialValues();
            var changed = evaluation.Results.ToArray();
            changed[0] = changed[0] with
                { Value = BitConverter.Int64BitsToDouble(changed[0].ValueBits!.Value ^ 1) };
            Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => BurstJammerComparisons.Evaluation(compared.Reference,
                compared.Query, new(changed, evaluation.CompletedRootIndices, evaluation.FirstFaultIndex,
                    evaluation.UnsupportedQueryIndex)));
        });
}
