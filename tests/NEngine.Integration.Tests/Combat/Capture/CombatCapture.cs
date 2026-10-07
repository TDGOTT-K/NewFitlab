using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.Combat.Fixtures;
using NEngine.Integration.Tests.Combat.Capture.Native;

namespace NEngine.Integration.Tests.Combat.Capture;

/// <summary>
/// Dedicated capture tool (compiled separately by capture-combat.ps1 against the DetMath-patched oracle).
/// For each fixed case it assembles a real-EVE duel from the pinned SDE subset, records the new engine's
/// admitted input, runs the frozen Simulation, and records the required projection at every whole second.
/// Tests never run this; they compare a fresh new-engine run against the committed records.
/// </summary>
internal static class CombatCapture
{
#if COMBAT_CAPTURE_TOOL
    public static int Main(string[] args)
    {
        var source = new NativeFixtureSource(args[0]);
        var destination = Path.GetFullPath(args[1]);
        source.Tables("eve-static-3503375");
        source.Attributes("dogma-bounds-3503375");
        source.Attributes("online-limit-3503375");
        var work = Path.Combine(destination, ".combat-work", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        var store = NativeFixtureStore.Create(source, work);
        EveFitRequest Fit(string name) =>
            Wire.Parse<EveFitRequest>(Encoding.UTF8.GetString(source.Read("examples/eve/" + name + ".json")));
        foreach (var c in CombatFixtureCases.All)
        {
            var world = World(store, Fit, c);
            var input = CombatCaptureInput.From(world);
            var simulation = new Simulation(world, new Dictionary<string, IController>());
            var boundaries = new List<CapturedBoundary>();
            for (var t = 0L; t <= c.HorizonSeconds * 1_000_000L; t += 1_000_000)
            {
                simulation.RunUntil(t);
                var count = CombatCaptureProjection.Events(simulation).Count;
                boundaries.Add(CombatCaptureProjection.At(world, simulation, t, count));
            }
            Wire.Write(Path.Combine(destination, c.Id + ".combat.json"), new
            {
                fixture = c.Id, c.Scope, sourceCommit = NativeFixtureSource.Commit, oracle = "patched",
                input, boundaries, events = CombatCaptureProjection.Events(simulation),
            });
            Console.WriteLine(c.Id + ": " + simulation.Events.Count.ToString(CultureInfo.InvariantCulture)
                + " frozen events.");
        }
        Directory.Delete(work, true);
        return 0;
    }
#endif

    /// <summary>Real-EVE assembly; locks are scenario-given as completed and every module starts active.</summary>
    internal static WorldState World(SdeStore store, Func<string, EveFitRequest> fit, CombatFixtureCase c)
    {
        EveBattleParticipant Pilot(string id, CombatFixturePilot p)
        {
            var f = fit(p.Fit);
            return new()
            {
                Id = id, Team = id, Fit = f, Position = new(p.X, 0, 0), Velocity = Vec3.Zero,
                LockDurationSeconds = 1, ShieldFraction = p.Shield, ArmorFraction = p.Armor, HullFraction = p.Hull,
                CapacitorFraction = p.Capacitor,
                Supplies = f.Items.Where(i => i.Online && i.ChargeTypeId is not null)
                    .ToDictionary(i => i.Id, _ => new EveWeaponSupply(p.Loaded, p.Reserve, true)),
            };
        }
        var request = new EveBattleRequest
        {
            Id = c.Id, Seed = 17, HorizonSeconds = c.HorizonSeconds,
            Participants = [Pilot("alpha", c.Alpha), Pilot("zeta", c.Zeta)],
        };
        var world = WorldFactory.Create(EveBattleAssembler.Create(store, request).Scenario);
        foreach (var ship in world.Ships)
        {
            var other = world.Ships.Single(s => s.Id != ship.Id);
            ship.Locks[other.Id] = 0;
            ship.LockProgress[other.Id] = 1;
            ship.CompletedLocks.Add(other.Id);
            foreach (var a in ship.Abilities)
            {
                a.Active = true;
                a.TargetId = a.Repair is not null ? ship.Id : other.Id;
            }
        }
        return world;
    }
}
