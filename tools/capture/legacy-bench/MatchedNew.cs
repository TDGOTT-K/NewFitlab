using System.Diagnostics;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Turrets;

internal static class MatchedNew
{
    internal static MatchedResult Run(BenchInput input)
    {
        var setup = Stopwatch.StartNew();
        var ships = input.Scenario.Ships.Select(s => (s with { Capacitor = s.CapacitorCapacity / 2 }).Project())
            .ToArray();
        var admitted = CombatAdmission.Compile(new CombatScenario(input.Scenario.Seed, ships));
        var session = DelayedTurret.Wrap(admitted.Value ?? throw new InvalidDataException(admitted.Location),
            input.FirstActivationUs);
        var simulation = new Simulation(session.Simulation);
        var definition = session.Definition;
        var defense = simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var capacitor = simulation.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        var targeting = simulation.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        var turrets = simulation.Api<TurretApi>(EveModules.Id(EveModule.Turrets));
        var metrics = new MatchedMetrics(ships.Length);
        // Resolve external identities/module indices outside observations, on both engines.
        var targets = new EntityId[ships.Length];
        var modules = new EntityId[ships.Length][];
        for (var i = 0; i < ships.Length; i++)
        {
            targets[i] = definition.Ship(definition.Ships[i].LockedTargets[0]);
            modules[i] = Enumerable.Range(0, definition.Modules.Length)
                .Where(m => definition.Modules[m].Ship == i).Select(definition.Module).ToArray();
        }
        setup.Stop();
        metrics.Measure(simulation.AdvanceTo, (time, offset) =>
        {
            for (var i = 0; i < ships.Length; i++)
            {
                var entity = definition.Ship(i);
                var hp = defense.Hitpoints(entity, time);
                long activations = 0;
                var ammo = 0;
                foreach (var module in modules[i])
                {
                    var row = turrets.Read(module);
                    activations += row.Activations;
                    ammo += row.Ammo;
                }
                metrics.Observations[offset + i] = new(time, definition.Ships[i].Id, hp.Shield, hp.Armor, hp.Hull,
                    capacitor.Amount(entity, time), targeting.Contains(entity, targets[i]), activations, ammo);
            }
        });
        var shots = new List<BenchShot>();
        var batches = 0;
        double damage = 0;
        foreach (var e in simulation.DrainEvents())
        {
            if (e.Code == (int)EveEvent.TurretResolved)
                shots.Add(new(e.TimeUs, definition.Name(e.Source), definition.Name(e.Subject), e.Value));
            if (e.Code == (int)EveEvent.LayeredDamageResolved) { batches++; damage += e.Value; }
        }
        return metrics.Finish(setup.Elapsed.TotalMilliseconds, shots.ToArray(), batches, damage, 0);
    }
}
