using System.Text.Json;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class CombatReplayCorpusTests
{
    private static string Root => System.IO.Path.GetFullPath("../../../../..", AppContext.BaseDirectory);

    [Fact]
    public void Every_C1_C8_workload_runs_through_public_open_and_step_using_fit_ingress()
    {
        using var sources = JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(Root,
            "tools/capture/combat/scenarios.json")));
        var cases = sources.RootElement.EnumerateArray().Where(s =>
            !s.TryGetProperty("schemaVersion", out var version) || version.GetInt32() <= 16);
        var ids = new HashSet<string>();
        foreach (var source in cases)
        {
            var id = source.GetProperty("id").GetString()!;
            var fixture = CombatCase.Read(System.IO.Path.Combine(Root, "cases/combat/" + id + ".json"));
            using var raw = JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(Root,
                "cases/ref/legacy/combat-raw/" + id + ".json")));
            var pilots = source.GetProperty("pilots").EnumerateArray().ToDictionary(
                p => p.GetProperty("id").GetString()!, p => p);
            var ships = new List<ScenarioShip>();
            var commands = new List<ScenarioCommand>();
            var paths = new Dictionary<string, string>();
            var setup = new System.Text.StringBuilder();
            foreach (var ship in fixture.Input.Ships.Where(s => s.Drone is null))
            {
                var fit = CombatReplaySessionTests.Fit(pilots[ship.Id].GetProperty("eft").GetString()!);
                var captured = raw.RootElement.GetProperty("request").GetProperty("participants").EnumerateArray()
                    .First(p => p.GetProperty("id").GetString() == ship.Id).GetProperty("fit").GetProperty("items");
                var aliases = fit.Modules.Select((m, i) => (Path: Path(m),
                    Id: captured[i].GetProperty("id").GetString()!)).ToDictionary(p => p.Path, p => p.Id);
                foreach (var (path, alias) in aliases) paths[ship.Id + "/" + alias] = path;
                var modules = fit.Modules.Select(m => m with
                {
                    State = ship.Modules.Any(c => c.Active && (c.FitPath == Path(m)
                        || c.Id == aliases[Path(m)])) ? ModuleState.Active : m.State,
                }).ToArray();
                var drones = fit.Drones.Select(d => d with
                {
                    Active = fixture.Input.Ships.Count(s => s.Drone?.Owner == ship.Id
                        && s.Drone.FitPath == "drone:" + d.Index),
                }).ToArray();
                fit = fit with { Modules = modules, Drones = drones };
                var supplies = new Dictionary<string, ScenarioSupply>();
                foreach (var module in ship.Modules)
                {
                    var path = module.FitPath ?? modules.Select(Path).FirstOrDefault(
                        p => aliases[p] == module.Id);
                    if (path is null) continue;
                    if (module.AmmoPerActivation > 0) supplies[path] = new(module.Ammo, module.ReloadReserve);
                    if (module.Target is not null)
                    {
                        commands.Add(new(1, ship.Team, new(ship.Id, "activate", path, module.Target)));
                        if (ship.LockedTargets.Contains(module.Target))
                            setup.Append($"setup.setModuleTarget({Json(ship.Id)},{Json(path)},{Json(module.Target)});");
                    }
                    if (module.StopAtUs is { } stop)
                        commands.Add(new((int)(stop / 1_000_000) + 1, ship.Team, new(ship.Id, "deactivate", path)));
                    if (fixture.Input.DampStopAtUs is { } dampStop && module.Kind == ModuleKind.SensorDamp)
                        commands.Add(new((int)(dampStop / 1_000_000) + 1, ship.Team,
                            new(ship.Id, "deactivate", path)));
                }
                ships.Add(new(ship.Id, ship.Team, ship.Id, fit));
                setup.Append($"setup.place({Json(ship.Id)},{Json(Vector(ship.Position))},"
                    + $"{Json(Vector(ship.Velocity))});");
                setup.Append($"setup.setFractions({Json(ship.Id)},{Json(new InitialFractions(
                    ship.Shield.Hitpoints / ship.Shield.Capacity, ship.Armor.Hitpoints / ship.Armor.Capacity,
                    ship.Hull.Hitpoints / ship.Hull.Capacity, ship.Capacitor / ship.CapacitorCapacity))});");
                setup.Append($"setup.setSupplies({Json(ship.Id)},{Json(supplies)});");
                foreach (var target in ship.LockedTargets)
                    setup.Append($"setup.lock({Json(ship.Id)},{Json(target)});");
                foreach (var d in drones.Where(d => d.Active > 0))
                {
                    var target = fixture.Input.Ships.First(s => s.Drone?.Owner == ship.Id
                        && s.Drone.FitPath == "drone:" + d.Index).Modules.Single().Target!;
                    setup.Append($"setup.setDroneTarget({Json(ship.Id)},'drone:{d.Index}',{Json(target)});");
                }
            }
            var duration = Math.Max(1, (int)(fixture.ObserveAtUs.Last() / 1_000_000));
            foreach (var c in fixture.Input.Commands ?? [])
                commands.Add(new((int)(c.TimeUs / 1_000_000) + 1,
                    ships.Single(s => s.Id == c.Ship).Team,
                    new(c.Ship, "activate", paths[c.Ship + "/" + c.Module], c.Target)));
            commands.RemoveAll(c => c.Tick > duration);
            var teams = ships.Select(s => s.Team).Distinct().Select(t => new ScenarioTeam(t, t, "#fff")).ToArray();
            var input = new ScenarioInput(fixture.Input.Seed, duration, teams, ships, commands,
                Setup: setup.ToString());
            CombatReplaySession session;
            try { session = CombatReplaySession.Open(Shared.Data, input); }
            catch (ScenarioFault e) { throw new InvalidDataException(id + ": " + e.Message + " "
                + System.Text.Encoding.UTF8.GetString(ReplayJson.Bytes(e.Details)), e); }
            while (session.Tick < duration) session.Step("step" + session.Tick, session.Revision, duration, 30000);
            Assert.Equal(duration + 1, session.Frames(0, duration).Frames.Count);
            Assert.All(session.Frames(0, duration).Frames, f => Assert.Equal(f.Tick * 1_000_000L, f.TimeUs));
            VerifyExport(session);
            ids.Add(id);
        }
        // C3 contains scalar analytic/synthetic inputs, not EFT overrides. Use its geometry and duration
        // with real charge fits at the public boundary; the existing case runner retains exact scalar checks.
        foreach (var file in Directory.GetFiles(System.IO.Path.Combine(Root, "cases/combat"), "combat-missile-*.json"))
        {
            var fixture = CombatCase.Read(file);
            var light = fixture.Id.Contains("light", StringComparison.Ordinal);
            var fit = Fit(light ? "[Kestrel, C3]\n\n\nLight Missile Launcher I, Scourge Light Missile\n"
                : "[Raven, C3]\n\n\nTorpedo Launcher I, Scourge Torpedo\n", true);
            var ships = fixture.Input.Ships.Select((s, i) => new ScenarioShip(s.Id, s.Team, s.Id,
                i == 0 ? fit : Fit("[Rifter, C3 target]\n"))).ToArray();
            var duration = (int)(fixture.ObserveAtUs.Last() / 1_000_000);
            var input = new ScenarioInput(fixture.Input.Seed, duration,
                ships.Select(s => new ScenarioTeam(s.Team, s.Team, "#fff")).ToArray(), ships,
                Setup: string.Concat(fixture.Input.Ships.Select(s =>
                    $"setup.place({Json(s.Id)},{Json(Vector(s.Position))},{Json(Vector(s.Velocity))});"))
                    + $"setup.lock({Json(ships[0].Id)},{Json(ships[1].Id)});"
                    + $"setup.setModuleTarget({Json(ships[0].Id)},'high:0',{Json(ships[1].Id)});");
            var session = CombatReplaySession.Open(Shared.Data, input);
            session.Step("all", 0, duration, 30000);
            Assert.Equal(duration, session.Tick);
            Assert.Contains(session.InitialFrame.Events,
                e => e.Kind == (light ? "activationFailed" : "missileLaunched"));
            if (!light) Assert.Contains(session.InitialFrame.Events, e => e.Kind == "spawned");
            VerifyExport(session);
            ids.Add(fixture.Id);
        }
        Assert.Equal(Directory.GetFiles(System.IO.Path.Combine(Root, "cases/combat"))
            .Where(p => !p.EndsWith("combat-station-resupply.json", StringComparison.Ordinal))
            .Select(CombatCase.Read).Where(c => c.SchemaVersion <= 16).Select(c => c.Id).Order(), ids.Order());
    }

    private static string Path(FitModuleRequest m) => m.Rack.ToString().ToLowerInvariant() + ":" + m.Index;
    private static FitEvalRequest Fit(string eft, bool active = false) => CombatReplaySessionTests.Fit(eft, active);
    private static string Json(object value) => JsonSerializer.Serialize(value, FitEvalContract.Json);
    private static double[] Vector(Vec3 value) => [value.X, value.Y, value.Z];

    private static void VerifyExport(CombatReplaySession session)
    {
        using var file = new ReplayTestFile();
        session.Export(file.Path);
        var result = ReplayTestFile.Cli(file.Path);
        Assert.True(result.ExitCode == 0, result.Output);
    }

}
