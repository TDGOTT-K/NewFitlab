using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CombatFitEvaluationTests
{
    private static FittedShip Ship(string id, string eft, ModuleState state = ModuleState.Online)
    {
        var raw = Eft.Parse(Shared.Data, eft, SkillProfile.AllFive).Fit!;
        return new(id, "team", raw, new(id, Vec3.Zero, Vec3.Zero, new(), [], [],
            raw.Modules.Select(m => new FittedInitialModule(FitInput.Path(m), state)).ToArray(),
            raw.Drones.Select(d => new FittedInitialDrone("drone:" + d.Index, 0)).ToArray()));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Shared_fit_roles_and_bodies_match_independently_compiled_fits(bool drones)
    {
        var eft = "[Vexor, shared]\n\n\n150mm Railgun II, Antimatter Charge S\n"
            + "150mm Railgun II, Antimatter Charge S\n150mm Railgun II, Antimatter Charge S\n"
            + (drones ? "Hobgoblin II x5\n" : "");
        var setup = CombatAdmission.CompileFitted(Shared.Data,
            new(17, 30, [Ship("a", eft), Ship("b", eft)], false, new HashSet<int>()));
        Assert.True(setup.Accepted, setup.Failure?.ToString());
        var value = setup.Value!;
        Assert.NotSame(value.Fits["a"], value.Fits["b"]);
        var independent = value.Bodies.Select(s => s.Drone is not null || drones ? s
            : s with { Motion = new(s.SessionFit!, Vec3.Zero) }).ToArray();
        var shared = independent.Select(s => s.Drone is not null ? s : s with
        {
            SessionFit = value.Fits["a"],
            Motion = drones ? null : new(value.Fits["a"], Vec3.Zero),
            DroneFit = drones ? value.Fits["a"] : null,
        }).ToArray();
        var separate = CombatAdmission.Compile(new(17, independent), replayProjection: true);
        var aliased = CombatAdmission.Compile(new(17, shared), replayProjection: true);
        Assert.True(separate.Accepted, separate.Location);
        Assert.True(aliased.Accepted, aliased.Location);
        Assert.Equal(drones ? 10 : 0, aliased.Value!.Definition.Drones.Length);
        var first = new Simulation(separate.Value!.Simulation);
        var second = new Simulation(aliased.Value.Simulation);
        first.AdvanceTo(1_000_000);
        second.AdvanceTo(1_000_000);
        Assert.Equal(first.StateHash(), second.StateHash());
        Assert.Equal(first.DrainEvents(), second.DrainEvents());
    }

    [Fact]
    public void Equipped_baseline_and_each_admission_keep_their_own_current_state()
    {
        const string eft = "[Rifter, hardener]\n\nMultispectrum Shield Hardener II\n";
        FittedScenario Input(ModuleState state) =>
            new(17, 30, [Ship("a", eft, state)], false, new HashSet<int>());
        var online = CombatAdmission.CompileFitted(Shared.Data, Input(ModuleState.Online));
        var active = CombatAdmission.CompileFitted(Shared.Data, Input(ModuleState.Active));
        var onlineAgain = CombatAdmission.CompileFitted(Shared.Data, Input(ModuleState.Online));
        Assert.True(online.Accepted, online.Failure?.ToString());
        Assert.True(active.Accepted, active.Failure?.ToString());
        Assert.True(onlineAgain.Accepted, onlineAgain.Failure?.ToString());
        Assert.Equal(online.Value!.Baselines["a"][271], active.Value!.Baselines["a"][271]);
        Assert.NotEqual(online.Value.Bodies[0].Shield.Resonances.Em, active.Value.Bodies[0].Shield.Resonances.Em);
        Assert.Equal(online.Value.Bodies[0].Shield, onlineAgain.Value!.Bodies[0].Shield);
        Assert.Equal(ModuleState.Online, online.Value.Fits["a"].Items.Single(i => i.Path == "med:0").State);
    }
}
