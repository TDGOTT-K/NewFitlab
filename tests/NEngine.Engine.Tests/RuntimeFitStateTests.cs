using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class RuntimeFitStateTests
{
    [Theory]
    [InlineData(ModuleState.Offline), InlineData(ModuleState.Online)]
    [InlineData(ModuleState.Active), InlineData(ModuleState.Overload)]
    public void Runtime_guards_match_static_states_and_settle_back_after_switching(ModuleState requested)
    {
        var original = Eft.Parse(Shared.Data,
            "[Rifter, guards]\nDamage Control II\n\n1MN Afterburner II\nMedium Shield Extender II\n"
            + "\n200mm AutoCannon II, EMP S\n", SkillProfile.AllFive).Fit!;
        FitInput State(ModuleState state) => original with { Modules = original.Modules.Select(m =>
            m with { State = FitModuleStates.Accepts(Shared.Data, Shared.Data.Type(m.TypeId), state)
                ? state : ModuleState.Online }).ToArray() };
        var runtime = FitCompiler.Compile(Shared.Data, State(ModuleState.Online), null, runtimeStates: true);
        var attributes = new AttributeState(runtime.Program!);
        runtime.InitializeGuards(attributes);
        foreach (var state in new[] { requested, ModuleState.Online })
        {
            var expected = FitCompiler.Compile(Shared.Data, State(state)).Evaluate();
            foreach (var item in runtime.Items.Where(i => i.Kind == ItemKind.Module))
            {
                var actualState = State(state).Modules.Single(m => FitInput.Path(m) == item.Path).State;
                for (var stage = 0; stage < 3; stage++)
                    if (item.Index * 3 + stage < runtime.Program!.GuardCount)
                        attributes.SetGuard(item.Index * 3 + stage, (int)actualState > stage);
            }
            attributes.Settle();
            foreach (var (path, values) in expected.Items)
                foreach (var (attribute, value) in values)
                    Assert.Equal(BitConverter.DoubleToInt64Bits(value), BitConverter.DoubleToInt64Bits(
                        attributes.Get(runtime.Slots[new(runtime.Items.Single(i => i.Path == path).Index,
                            attribute)])));
        }
    }
}
