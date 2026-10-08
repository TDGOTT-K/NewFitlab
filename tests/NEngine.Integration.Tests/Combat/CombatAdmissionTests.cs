using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Integration.Tests.Combat;

[Collection("Combat")]
public sealed class CombatAdmissionTests
{
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-1)]
    [InlineData(101)]
    public void Invalid_capacitor_is_rejected_before_world_creation(double amount)
    {
        var input = CombatTestScenarios.Duel();
        var result = CombatAdmission.Compile(input with
        {
            Ships = [input.Ships[0] with { Capacitor = amount }, input.Ships[1]],
        });
        Assert.False(result.Accepted);
        Assert.Equal(CombatAdmissionError.Value, result.Error);
        Assert.Null(result.Value);
    }

    [Theory]
    [InlineData(255, 0)]
    [InlineData(1, 255)]
    public void Unsupported_enum_values_never_become_silent_modules(int kind, int layer)
    {
        var module = new CombatModuleInput("repair", (ModuleKind)kind, true, null, 0, 1_000_000, 0, 0,
            default, RepairAmount: 1, RepairLayer: (RepairLayer)layer);
        var result = CombatAdmission.Compile(new(17, [CombatTestScenarios.Ship("zeta", 1000, [module])]));
        Assert.False(result.Accepted);
        Assert.Equal(CombatAdmissionError.Value, result.Error);
    }

    [Theory]
    [InlineData(1, 1, 1, 1)]
    [InlineData(1, 3, 7, 13)]
    [InlineData(double.MaxValue, double.MaxValue, 0, double.MaxValue)]
    [InlineData(double.Epsilon, double.Epsilon, 0, 0)]
    [InlineData(-0.0, 0, 1, 0)]
    public void Relative_weights_match_frozen_normalization_bits(double em, double ex, double ki, double th)
    {
        var input = CombatTestScenarios.Duel();
        var result = CombatAdmission.Compile(input with
        {
            Ships = [input.Ships[0] with
            {
                Modules = [CombatTestScenarios.Gun() with { Profile = new(em, ex, ki, th) }],
            }, input.Ships[1]],
        });
        Assert.True(result.Accepted);
        var actual = result.Value!.Definition.Modules[0].Profile;
        var expected = new NEngine.Core.Dogma.DamageProfile(em, ex, ki, th).Normalize();
        Assert.Equal(Bits(expected.Em), Bits(actual.Em));
        Assert.Equal(Bits(expected.Explosive), Bits(actual.Explosive));
        Assert.Equal(Bits(expected.Kinetic), Bits(actual.Kinetic));
        Assert.Equal(Bits(expected.Thermal), Bits(actual.Thermal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Invalid_weights_are_rejected(double weight)
    {
        var input = CombatTestScenarios.Duel();
        var result = CombatAdmission.Compile(input with
        {
            Ships = [input.Ships[0] with
            {
                Modules = [CombatTestScenarios.Gun() with { Profile = new(weight, 0, 0, 0) }],
            }, input.Ships[1]],
        });
        Assert.False(result.Accepted);
        Assert.Equal(CombatAdmissionError.Value, result.Error);
    }

    [Fact]
    public void Admission_owns_input_collections_and_publishes_only_readonly_spans()
    {
        var guns = new[] { CombatTestScenarios.Gun() };
        var locks = new[] { "zeta" };
        var ships = new[]
        {
            CombatTestScenarios.Ship("alpha", 10000, guns) with { LockedTargets = locks },
            CombatTestScenarios.Ship("zeta", 10000, []),
        };
        var admitted = CombatAdmission.Compile(new(17, ships)).Value!;
        var before = new Simulation(admitted.Simulation);
        var checkpoint = before.Capture();
        guns[0] = guns[0] with { Damage = 0 };
        locks[0] = "alpha";
        ships[0] = ships[0] with { Capacitor = double.NaN };
        var after = new Simulation(admitted.Simulation);
        after.Restore(checkpoint);
        before.AdvanceTo(2_000_000);
        after.AdvanceTo(2_000_000);
        Assert.Equal(before.StateHash(), after.StateHash());
        Assert.Equal(before.DrainEvents(), after.DrainEvents());
        Assert.Equal(100, admitted.Definition.Modules[0].Damage);
        Assert.Equal(1, admitted.Definition.Ships[0].LockedTargets[0]);
        Assert.Equal(typeof(ReadOnlySpan<FittedModule>), typeof(CombatDefinition).GetProperty("Modules")!.PropertyType);
        Assert.Equal(typeof(ReadOnlySpan<ShipDefinition>), typeof(CombatDefinition).GetProperty("Ships")!.PropertyType);
        Assert.Equal(typeof(ReadOnlySpan<int>), typeof(ShipDefinition).GetProperty("LockedTargets")!.PropertyType);
    }

    private static long Bits(double value) => BitConverter.DoubleToInt64Bits(value);
}
