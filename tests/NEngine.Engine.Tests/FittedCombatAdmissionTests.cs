using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class FittedCombatAdmissionTests
{
    private static FittedShip Ship(string id, string eft, string? path = null, string? target = null)
    {
        var raw = Eft.Parse(Shared.Data, eft, SkillProfile.AllFive).Fit!;
        return new(id, "team", raw, new(id, Vec3.Zero, Vec3.Zero, new(), [],
            target is null ? [] : [target], raw.Modules.Select(m =>
                new FittedInitialModule(FitInput.Path(m), ModuleState.Active,
                    FitInput.Path(m) == path ? target : null)).ToArray(),
            raw.Drones.Select(d => new FittedInitialDrone("drone:" + d.Index, d.Active)).ToArray()));
    }

    private static FittedScenario Webs() => new(17, 30,
        [Ship("a", "[Rifter, web]\n\nStasis Webifier II\n", "med:0", "c"),
         Ship("b", "[Rifter, web]\n\nStasis Webifier II\n", "med:0", "c"),
         Ship("c", "[Rifter, target]\n")], false, new HashSet<int>());

    [Fact]
    public void Typed_admission_derives_multi_source_parameters_without_a_Host_preparation_step()
    {
        var input = Webs();
        var result = CombatAdmission.CompileFitted(Shared.Data, input);
        Assert.True(result.Accepted, result.Failure?.ToString());
        var value = result.Value!;
        Assert.Equal(3, value.Combat.Definition.Ships.Length);
        Assert.Equal(2, value.Combat.Definition.Modules.Length);
        var attributes = value.Fits["a"].Evaluate().Items["med:0"];
        var source = value.Bodies[0].Modules[0];
        Assert.Equal((long)(attributes[73] * 1000), source.CycleUs);
        Assert.Equal(attributes[54], source.Range);
        Assert.Equal(attributes[6], source.CapacitorCost);
        Assert.Equal(attributes[20], source.WebPercent);
        Assert.Empty(value.Degraded);
        Assert.Equal(ModuleState.Online, input.Ships[0].Fit.Modules[0].State);
        Assert.Equal(ModuleState.Active, value.RequestedFits[0].Modules[0].State);
    }

    [Theory]
    [InlineData("locks", "a/locks")]
    [InlineData("modules", "a/modules")]
    [InlineData("target", "a/med:0/target")]
    [InlineData("fractions", "a/fractions")]
    [InlineData("supplies", "a/supplies/med:0")]
    public void Typed_state_checks_cannot_be_omitted_by_a_non_Host_caller(string change, string path)
    {
        var input = Webs();
        var ship = input.Ships[0];
        var state = ship.State;
        state = change switch
        {
            "locks" => state with { Locks = ["c", "c"] },
            "modules" => state with { Modules = [] },
            "target" => state with { Locks = [] },
            "fractions" => state with { Fractions = new(Hull: 0) },
            _ => state with { Supplies = [new("med:0", new(1, 0))] },
        };
        var result = CombatAdmission.CompileFitted(Shared.Data,
            input with { Ships = [ship with { State = state }, input.Ships[1], input.Ships[2]] });
        Assert.False(result.Accepted);
        Assert.Equal(FittedAdmissionError.InvalidInput, result.Failure!.Error);
        Assert.Equal(path, result.Failure.Path);
    }

    [Fact]
    public void Receiver_and_rule_set_policy_are_owned_by_typed_admission_including_offline_degradation()
    {
        var input = Webs() with { DisabledEffects = new HashSet<int> { 6426 } };
        var rejected = CombatAdmission.CompileFitted(Shared.Data, input);
        Assert.Equal(FittedAdmissionError.UnsupportedMechanism, rejected.Failure!.Error);
        Assert.Equal("a/med:0", rejected.Failure.Path);
        var degraded = CombatAdmission.CompileFitted(Shared.Data, input with { AllowOfflineUnsupported = true });
        Assert.True(degraded.Accepted, degraded.Failure?.ToString());
        Assert.Equal(2, degraded.Value!.Degraded.Count);
        Assert.Equal(ModuleState.Offline, degraded.Value.InitialStates[0].Modules[0].State);
        var damp = Ship("a", "[Maulus, damp]\n\nRemote Sensor Dampener II\n", "med:0", "c");
        var target = input.Ships[2];
        target = target with { State = target.State with { Position = new(300000, 0, 0) } };
        var receiver = CombatAdmission.CompileFitted(Shared.Data, Webs() with { Ships = [damp, target] });
        Assert.Equal(FittedAdmissionError.UnsupportedMechanism, receiver.Failure!.Error);
        Assert.Contains("receiver/range", Assert.Single(receiver.Failure.Diagnostics!).Reason);
    }

    [Fact]
    public void Missing_charge_and_magazine_limits_are_checked_at_the_typed_boundary()
    {
        var loaded = Ship("a", "[Raven, torpedo]\n\n\nDread Guristas Torpedo Launcher, Scourge Torpedo\n");
        var input = new FittedScenario(17, 30, [loaded], false, new HashSet<int>());
        var admitted = CombatAdmission.CompileFitted(Shared.Data, input);
        Assert.True(admitted.Accepted, admitted.Failure?.ToString());
        Assert.Equal(46, Assert.Single(admitted.Value!.Bodies[0].Modules).Ammo);
        var excess = loaded with { State = loaded.State with { Supplies = [new("high:0", new(47, 0))] } };
        Assert.Equal("a/supplies/high:0", CombatAdmission.CompileFitted(Shared.Data,
            input with { Ships = [excess] }).Failure!.Path);
        var empty = Ship("a", "[Raven, torpedo]\n\n\nDread Guristas Torpedo Launcher\n");
        Assert.Equal("a/high:0/charge", CombatAdmission.CompileFitted(Shared.Data,
            input with { Ships = [empty] }).Failure!.Path);
    }

    [Fact]
    public void Excluded_equipment_cannot_become_a_prepared_runtime_source()
    {
        var input = Webs();
        var ship = input.Ships[0];
        var invalid = ship.Fit.Modules[0] with { Index = 99 };
        ship = ship with { Fit = ship.Fit with { Modules = [invalid] }, State = ship.State with
            { Modules = [new("med:99", ModuleState.Active, "c")] } };
        var result = CombatAdmission.CompileFitted(Shared.Data,
            input with { Ships = [ship, input.Ships[1], input.Ships[2]] });
        Assert.Equal(FittedAdmissionError.InvalidFit, result.Failure!.Error);
        Assert.Contains(result.Failure.Issues!, i => i.Severity == IssueSeverity.Error);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Session_fit_is_not_a_blanket_admission_bypass_or_dependent_on_first_ship(bool reverse)
    {
        var typed = CombatAdmission.CompileFitted(Shared.Data, Webs()).Value!;
        var source = typed.Bodies[0];
        var target = typed.Bodies[2];
        CombatScenario Pair(CombatShipInput other) => new(17, reverse ? [other, source] : [source, other]);
        Assert.False(CombatAdmission.Compile(Pair(target with { SessionFit = null }), replayProjection: true).Accepted);
        Assert.True(CombatAdmission.Compile(Pair(target), replayProjection: true).Accepted);
        source = source with { Modules = [source.Modules[0] with { FitPath = "med:99" }] };
        Assert.False(CombatAdmission.Compile(Pair(target), replayProjection: true).Accepted);
    }

    [Theory]
    [InlineData("eft-4", "high:0")]
    [InlineData("high:0", null)]
    public void Prepared_nos_receiver_uses_fitted_binding_and_retains_restrictions(string id, string? path)
    {
        var input = new FittedScenario(17, 30,
            [Ship("a", "[Rifter, nos]\nSmall Energy Nosferatu II\n", "high:0", "b"),
             Ship("b", "[Rifter, target]\n")], false, new HashSet<int>());
        var typed = CombatAdmission.CompileFitted(Shared.Data, input);
        Assert.True(typed.Accepted, typed.Failure?.ToString());
        var value = typed.Value!;
        var source = value.Bodies[0];
        var target = value.Bodies[1];
        var module = Assert.Single(source.Modules) with { Id = id, FitPath = path };
        source = source with { Modules = [module] };
        var admitted = CombatAdmission.Compile(new(17, [source, target]), replayProjection: true);
        Assert.True(admitted.Accepted, admitted.Location);
        Assert.Equal(1, admitted.Value!.Definition.Modules.Length);
        Assert.Equal(id, admitted.Value.Definition.Modules[0].Id);

        var restricted = FitCompiler.Compile(Shared.Data, Ship("a", "[Cruor, nos]\nSmall Energy Nosferatu II\n").Fit);
        Assert.NotEqual(0, restricted.Evaluate().Items["high:0"][1945]);
        var fits = new Dictionary<string, CompiledFit>(value.Fits) { ["a"] = restricted };
        Assert.False(CombatReceivers.Supported(module, source, target, fits, 0));
    }
}
