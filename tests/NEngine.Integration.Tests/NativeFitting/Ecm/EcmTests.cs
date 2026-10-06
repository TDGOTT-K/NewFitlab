using NEngine.Admission.NativeFitting;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.Ecm;

public sealed class EcmTests
{
    public static TheoryData<int, bool> NaturalCases
    {
        get
        {
            var cases = new TheoryData<int, bool>();
            foreach (var type in new[] { 1948, 1955, 1956, 1958, 2563, 2571, 2575, 2559, 1957, 2567 })
                foreach (var active in new[] { false, true }) cases.Add(type, active);
            return cases;
        }
    }

    [Theory, MemberData(nameof(NaturalCases))]
    public void Original_racial_T2_and_multispectral_sources_preserve_complete_graph(int type, bool active)
        => new EcmFixture(type, active).Check(f =>
        {
            var (_, plan, _) = EcmComparisons.Compare(f);
            EcmComparisons.NoTargetEdges(f, plan);
        });

    [Theory]
    [InlineData(1)] [InlineData(3)] [InlineData(5)]
    public void Natural_skills_keep_frozen_arithmetic_once(int level)
        => new EcmFixture().Check(f =>
        {
            f.Request["skills"]!["3427"] = level;
            var (_, plan, _) = EcmComparisons.Compare(f);
            EcmComparisons.NoTargetEdges(f, plan);
        });

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Overheat_keeps_ordered_original_skill_and_heat_edges(bool hot)
        => new EcmFixture(hot: hot).Check(f =>
        {
            var (_, plan, _) = EcmComparisons.Compare(f);
            EcmComparisons.NoTargetEdges(f, plan);
        });

    [Fact]
    public void Original_Griffin_hull_composes_with_source_skills()
        => new EcmFixture(ship: 584).Check(f =>
        {
            var (_, plan, _) = EcmComparisons.Compare(f);
            EcmComparisons.NoTargetEdges(f, plan);
        });
}
