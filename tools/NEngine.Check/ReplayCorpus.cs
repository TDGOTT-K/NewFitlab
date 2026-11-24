using System.Text;
using System.Text.Json;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;

namespace NEngine.Check;

// Offline conversion only: the public input contains real fits and setup, never fixture scalars.
internal static class ReplayCorpus
{
    internal static async Task<int> Run(StaticData data, string root, string output)
    {
        Directory.CreateDirectory(output);
        if (Directory.EnumerateFiles(output, "*.nfreplay.jsonl.gz").Any())
            throw new InvalidDataException("Replay output already contains replays; choose a fresh destination.");
        using var sources = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "tools/capture/combat/scenarios.json")));
        ValidateAccounting(root);
        var byId = sources.RootElement.EnumerateArray().ToDictionary(s => s.GetProperty("id").GetString()!);
        var covered = new HashSet<string>();
        var excluded = new HashSet<string>();
        foreach (var fixture in Directory.GetFiles(Path.Combine(root, "cases/combat"), "*.json")
            .Where(p => !p.EndsWith("combat-station-resupply.json", StringComparison.Ordinal))
            .Where(p => !SeparateCases.ContainsKey(Path.GetFileNameWithoutExtension(p)))
            .Select(CombatCase.Read).OrderBy(c => c.Id))
        {
            if (Exclusions.TryGetValue(fixture.Id, out var reason))
            {
                excluded.Add(fixture.Id);
                Console.WriteLine("excluded " + fixture.Id + ": " + reason);
                continue;
            }
            using var raw = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
                "cases/ref/legacy/combat-raw/" + fixture.Id + ".json")));
            var input = Convert(data, fixture, byId[fixture.Id], raw.RootElement);
            var session = CombatReplaySession.Open(data, input);
            while (session.Tick < input.DurationSeconds)
                session.Step("step" + session.Tick, session.Revision, input.DurationSeconds, 30000);
            var path = Path.Combine(output, fixture.Id + ".nfreplay.jsonl.gz");
            session.Export(path);
            var result = ReplayVerifier.Verify(data, path);
            await session.CloseAsync();
            if (!result.Valid) throw new InvalidDataException(fixture.Id + ": " + result);
            covered.Add(fixture.Id);
            Console.WriteLine("faithful " + fixture.Id + ": open -> step -> verify");
        }
        if (!excluded.SetEquals(Exclusions.Keys) || !covered.SetEquals(Faithful) || covered.Overlaps(excluded))
            throw new InvalidDataException("Corpus accounting differs from the finite exclusion list");
        Console.WriteLine($"R1 corpus: {covered.Count} faithful, {excluded.Count} excluded; smoke counts=0");
        return 0;
    }

    // Approved original C1-C8 scope: schema numbers never grant or remove corpus credit.
    internal static IReadOnlyList<string> Faithful { get; } =
    [
        "combat-firing-range", "combat-exchange", "combat-repair-contest",
        "combat-turret-near", "combat-turret-far", "combat-turret-transversal",
        "combat-drone-lifecycle", "combat-destruction-retarget", "combat-neutralizer", "combat-nos",
        "combat-injection", "combat-ecm", "combat-sensor-damp", "combat-tracking-disruption",
        "combat-warp-disruption", "combat-stasis-web", "combat-target-painter",
    ];

    // The collector derives exactly these fourteen burnout configurations from authored source rows.
    private static IReadOnlyList<string> ThermalSources { get; } =
    [
        "combat-heat-source-missile", "combat-heat-source-local-armor", "combat-heat-source-local-shield",
        "combat-heat-source-remote-armor", "combat-heat-source-remote-shield", "combat-heat-source-neut",
        "combat-heat-source-nos", "combat-heat-source-transfer", "combat-heat-source-ecm",
        "combat-heat-source-damp", "combat-heat-source-disrupt", "combat-heat-source-warp",
        "combat-heat-source-web", "combat-heat-source-painter",
    ];

    // Unlike fixture-less DerivedCases, every generated source configuration requires its own fixture.
    internal static IReadOnlyDictionary<string, string> GeneratedSourceCases { get; } =
        ThermalSources.ToDictionary(id => id + "-burnout", id => id, StringComparer.Ordinal);

    internal static IReadOnlyDictionary<string, string> UnsupportedSources { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["combat-heat-source-injector"] =
                "Source input only: unchanged native overload enrollment is unsupported (#725); no pass credit.",
        };

    // Individually accounted beyond R1; none increases its 17 faithful / 13 excluded totals.
    internal static IReadOnlyDictionary<string, string> SeparateCases { get; } = SeparateCaseAccounting();

    private static IReadOnlyDictionary<string, string> SeparateCaseAccounting()
    {
        const string thermal = "Offline native numerical comparison and Simulation snapshot/event replay:"
            + " SourceThermalTests; no faithful public durability/random identity coverage claimed.";
        var cases = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["combat-ammo-reload"] = "C9, not original C1-C8; ReloadCombatTests covers finite ammunition reload.",
            ["combat-station-resupply"] = "C9 #340 owner-rule fixture, not a captured C1-C8 source.",
            ["combat-navigation-orbit"] =
                "Separate public replay: NavigationEvidenceTests."
                + "Public_commands_match_captured_stationary_target_motion.",
            ["combat-navigation-keep-outside"] =
                "Separate public replay: NavigationEvidenceTests."
                + "Public_commands_match_captured_stationary_target_motion.",
            ["combat-navigation-orbit-moving"] =
                "Offline only: initial coasting thrust for both ships is not expressible by public setup.place.",
            ["combat-navigation-keep-inside-moving"] =
                "Offline only: initial coasting thrust for both ships is not expressible by public setup.place.",
            ["combat-drone-runtime-orders"] = "Separate public replay and frozen comparisons: RuntimeDroneTests.",
            ["combat-drone-runtime-rejections"] = "Separate public replay and frozen comparisons: RuntimeDroneTests.",
            ["combat-drone-runtime-count"] = "Separate public replay and frozen comparisons: RuntimeDroneTests.",
            ["combat-drone-runtime-bandwidth"] = "Separate public replay and frozen comparisons: RuntimeDroneTests.",
            ["combat-drone-runtime-target-loss"] = "Separate public replay and frozen comparisons: RuntimeDroneTests.",
            ["combat-drone-carrier-deployed"] = "Separate carrier-loss capture and public replay: CarrierLossTests.",
            ["combat-drone-carrier-returning"] = "Separate returning carrier-loss capture/replay: CarrierLossTests.",
            ["combat-drone-carrier-acquiring"] = "Separate pending-lock carrier-loss capture/replay: CarrierLossTests.",
            ["combat-drone-orbit-journey"] = "Separate native trajectory and public replay: RuntimeDroneTests.",
            ["combat-drone-orbit-bay"] = "Separate native bay/orbit end-state control: RuntimeDroneTests.",
            ["combat-drone-orbit-replacement"] =
                "Separate native replacement/target-loss and replay: RuntimeDroneTests.",
            ["combat-drone-orbit-owner-loss"] =
                "Separate offline native orbit owner-loss: DroneOrbitTests; native turret identity is not public slot.",
            ["combat-heat-runtime-toggle"] =
                "Offline native comparison and snapshot/event replay: ThermalCombatTests."
                + " Native random identity eft-4 is not public high:0; no faithful public replay claimed.",
            ["combat-heat-self-burnout"] =
                "Offline native comparison and snapshot/event replay: ThermalCombatTests."
                + " Public setup cannot express initial gun1 durability 0.1 HP or native random identity gun1.",
            ["combat-heat-neighbour-burnout"] =
                "Offline native comparison and snapshot/event replay: ThermalCombatTests."
                + " Public setup cannot express initial gun2 durability 0.1 HP or native gun1/gun2 random identities.",
            [WarpCases.Id] =
                "Separate native comparison: WarpCases; faithful public open/step/export/verify: WarpTravelTests."
                + " Original local endpoint with explicit one-second command/observation origin shift.",
            ["combat-cycle-end"] =
                "Separate command-source fixture: CycleControlTests compares paid armor delivery."
                + " Native immediate active flag/absent auto-repeat controls remain reference gaps; no pass credit.",
            ["combat-parallel-locks"] =
                "Separate command-source fixture: ParallelLockTests compares public acquisition and verifies replay;"
                + " no extra check or R1 pass credit.",
            ["combat-fitted-micro-jump"] =
                "Separate frozen comparison, fitted script activation and public replay: FittedMicroJumpTests.",
            ["combat-heat-passive-absolute"] = thermal + " Preserve absolute resource anchors after actual burnout.",
            ["combat-heat-passive-clamp"] = thermal + " Clamp only to reduced capacity after actual burnout.",
        };
        foreach (var source in ThermalSources) cases.Add(source, thermal);
        foreach (var generated in GeneratedSourceCases.Keys)
            cases.Add(generated, thermal + " Derived by --source-burnout; actual burnout and rejection evidence.");
        return cases;
    }

    // These capture experiments are prerequisites/evidence, not five more ne-check cases or R1 passes.
    internal static IReadOnlyDictionary<string, string> SupportingAudits { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["warp-audit-local-endpoint"] = "Supports the single counted native local-endpoint case.",
            ["warp-audit-cancel"] = "Native cancellation evidence; public preparation control is tested separately.",
            ["warp-audit-low-capacitor"] = "Native low-capacitor payment/travel evidence, not presumed rejection.",
            ["warp-audit-admission"] = "Native missing/short route evidence; no persistent-intent equivalence claim.",
            ["warp-audit-disruption-entry"] =
                "Native immediate-stop evidence; public cycle-end disruption semantics are tested separately.",
        };

    // Counted by a dedicated adapter rather than a cases/combat fixture; bind it to its actual source.
    internal static IReadOnlyDictionary<string, string> DerivedCases { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal) { [WarpCases.Id] = "warp-audit-local-endpoint" };

    // C3 fixtures are generated by missile_cases.py, not the legacy scenarios.json capture source.
    // Station resupply is the separately approved owner-rule fixture without a capture source.
    private static IReadOnlyList<string> FixtureOnlyIds { get; } =
    [
        "combat-missile-acceleration", "combat-missile-contact-at-expiry", "combat-missile-expiry-before-contact",
        "combat-missile-large-fast", "combat-missile-large-slow", "combat-missile-light-expiry",
        "combat-missile-quantized-down", "combat-missile-quantized-up",
        "combat-missile-small-fast", "combat-missile-small-slow", "combat-station-resupply",
        "combat-cycle-end", "combat-parallel-locks", "combat-fitted-micro-jump",
    ];

    // These two pre-existing source-fixtures use filename identity, without an embedded id/schema.
    private static IReadOnlyList<string> FilenameSourceIds { get; } = ["combat-cycle-end", "combat-parallel-locks"];

    internal static string[] FixtureIds(string root) =>
        Directory.GetFiles(Path.Combine(root, "cases/combat"), "*.json", SearchOption.AllDirectories)
        .Select(path =>
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var filename = Path.GetFileNameWithoutExtension(path);
            var id = !document.RootElement.TryGetProperty("id", out _) && FilenameSourceIds.Contains(filename)
                ? filename : SourceId(document.RootElement, path);
            if (id != filename)
                throw new InvalidDataException("Combat fixture identity differs from filename: " + path);
            return id;
        }).ToArray();

    internal static string[] SourceIds(string root) =>
        Directory.GetFiles(Path.Combine(root, "tools/capture/combat"), "*.json", SearchOption.AllDirectories)
        .SelectMany(path =>
        {
            using var source = JsonDocument.Parse(File.ReadAllText(path));
            return source.RootElement.ValueKind == JsonValueKind.Array
                ? source.RootElement.EnumerateArray().Select(s => SourceId(s, path)).ToArray()
                : [SourceId(source.RootElement, path)];
        }).ToArray();

    private static string SourceId(JsonElement source, string path)
    {
        if (source.ValueKind != JsonValueKind.Object || !source.TryGetProperty("id", out var id)
            || id.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(id.GetString()))
            throw new InvalidDataException("Missing combat identity: " + path);
        return id.GetString()!;
    }

    internal static void ValidateAccounting(string root) => ValidateAccounting(SourceIds(root), FixtureIds(root));

    internal static void ValidateAccounting(IEnumerable<string> sourceIds, IEnumerable<string> fixtureIds)
    {
        var classified = Faithful.Concat(Exclusions.Keys).Concat(SeparateCases.Keys).ToArray();
        var all = classified.Concat(SupportingAudits.Keys).Concat(UnsupportedSources.Keys).ToArray();
        Exact("classifications", all, all);
        Exact("capture sources", sourceIds, classified.Except(FixtureOnlyIds).Except(DerivedCases.Keys)
            .Except(GeneratedSourceCases.Keys).Concat(SupportingAudits.Keys).Concat(UnsupportedSources.Keys));
        Exact("fixtures", fixtureIds, classified.Except(DerivedCases.Keys));
        if (DerivedCases.Any(c => !SeparateCases.ContainsKey(c.Key) || !SupportingAudits.ContainsKey(c.Value)))
            throw new InvalidDataException("Derived combat case has no classified supporting source.");
        if (GeneratedSourceCases.Any(c => !SeparateCases.ContainsKey(c.Key)
            || !ThermalSources.Contains(c.Value) || DerivedCases.ContainsKey(c.Key)))
            throw new InvalidDataException("Generated combat fixture has no classified authored source.");

        static void Exact(string kind, IEnumerable<string> actual, IEnumerable<string> expected)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in actual)
                if (!ids.Add(id)) throw new InvalidDataException("Duplicate " + kind + " ID: " + id);
            var missing = expected.Except(ids).Order().ToArray();
            var unclassified = ids.Except(expected).Order().ToArray();
            if (missing.Length != 0 || unclassified.Length != 0)
                throw new InvalidDataException($"Corpus {kind}: unclassified [{string.Join(", ", unclassified)}]; "
                    + $"missing [{string.Join(", ", missing)}]");
        }
    }

    internal static IReadOnlyDictionary<string, string> Exclusions { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["combat-missile-acceleration"] = "Synthetic mass=1000000, agility=3, flight=4s; no hull/fit identity.",
            ["combat-missile-contact-at-expiry"] = "Synthetic 2s flight, 1000m/s missile and 1600m contact boundary.",
            ["combat-missile-expiry-before-contact"] = "Synthetic 2s flight, 1000m/s missile, 1601m expiry boundary.",
            ["combat-missile-large-fast"] = "Synthetic 1000m target signature and zero shield/armor/cap capacities.",
            ["combat-missile-large-slow"] = "Synthetic 1000m target signature and zero shield/armor/cap capacities.",
            ["combat-missile-light-expiry"] = "No fit; lockRange=1000000, zero capacities, damage=100, cycle=60s.",
            ["combat-missile-quantized-down"] = "Synthetic 2.25s flight/mass/agility and motion-thrust scalars.",
            ["combat-missile-quantized-up"] = "Synthetic 2.25s flight/mass/agility and motion-thrust scalars.",
            ["combat-missile-small-fast"] = "Synthetic 25m target signature and zero shield/armor/cap capacities.",
            ["combat-missile-small-slow"] = "Synthetic 25m target signature and zero shield/armor/cap capacities.",
            ["combat-remote-armor"] = "Beta has an active repair targeting unlocked; setup requires a lock.",
            ["combat-remote-shield"] = "Beta has an active repair targeting unlocked; setup requires a lock.",
            ["combat-remote-capacitor"] = "Beta has an active transmitter targeting zeta with no initial lock.",
        };

    internal static string ModulePath(StaticData data, string root, string id, string ship, string module)
    {
        using var sources = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "tools/capture/combat/scenarios.json")));
        var source = sources.RootElement.EnumerateArray().Single(s => s.GetProperty("id").GetString() == id);
        var pilot = source.GetProperty("pilots").EnumerateArray().Single(p => p.GetProperty("id").GetString() == ship);
        var fit = Eft.Parse(data, pilot.GetProperty("eft").GetString()!, SkillProfile.AllFive).Fit!;
        using var raw = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "cases/ref/legacy/combat-raw/" + id + ".json")));
        var items = raw.RootElement.GetProperty("request").GetProperty("participants").EnumerateArray()
            .Single(p => p.GetProperty("id").GetString() == ship).GetProperty("fit").GetProperty("items");
        var index = items.EnumerateArray().Select((m, i) => (m, i))
            .Single(p => p.m.GetProperty("id").GetString() == module).i;
        return FitInput.Path(fit.Modules[index]);
    }

    internal static ScenarioInput Convert(StaticData data, CombatCase fixture, JsonElement source,
        JsonElement raw)
    {
        var ships = new List<ScenarioShip>();
        var commands = new List<ScenarioCommand>();
        var paths = new Dictionary<string, string>();
        var setup = new StringBuilder();
        foreach (var ship in fixture.Input.Ships.Where(s => s.Drone is null))
        {
            var pilot = source.GetProperty("pilots").EnumerateArray()
                .Single(p => p.GetProperty("id").GetString() == ship.Id);
            var parsed = Eft.Parse(data, pilot.GetProperty("eft").GetString()!, SkillProfile.AllFive);
            var fit = parsed.Fit ?? throw new InvalidDataException(string.Join(";", parsed.Errors));
            var captured = raw.GetProperty("request").GetProperty("participants").EnumerateArray()
                .Single(p => p.GetProperty("id").GetString() == ship.Id).GetProperty("fit");
            var items = captured.GetProperty("items");
            var modules = fit.Modules.Select((m, i) =>
            {
                var item = items[i];
                if (m.TypeId != item.GetProperty("typeId").GetInt32())
                    throw new InvalidDataException(fixture.Id + ": module identity mismatch");
                var path = FitInput.Path(m);
                var alias = item.GetProperty("id").GetString()!;
                paths.Add(ship.Id + "/" + alias, path);
                var state = !item.GetProperty("online").GetBoolean() ? ModuleState.Offline
                    : item.GetProperty("overheated").GetBoolean() ? ModuleState.Overload
                    : item.GetProperty("active").GetBoolean() ? ModuleState.Active : ModuleState.Online;
                var runtime = ship.Modules.SingleOrDefault(m => m.Id == alias || m.FitPath == path);
                if (runtime is not null) state = runtime.Active ? ModuleState.Active : ModuleState.Online;
                setup.Append($"setup.setModuleState({Json(ship.Id)},{Json(path)},{Json(State(state))});");
                return new FitModuleRequest(m.Rack, m.Index, m.TypeId, state, m.ChargeTypeId);
            }).ToArray();
            ships.Add(new(ship.Id, ship.Team, ship.Id, new(FitEvalContract.Version, fit.HullTypeId, modules,
                fit.Drones.Select(d => new FitDroneRequest(d.Index, d.TypeId, d.Count)).ToArray(),
                fit.Implants, fit.Boosters, fit.Skills)));
            setup.Append($"setup.place({Json(ship.Id)},{Json(Vector(ship.Position))},{Json(Vector(ship.Velocity))});");
            setup.Append($"setup.setFractions({Json(ship.Id)},{Json(Fractions(ship))});");
            foreach (var target in ship.LockedTargets)
                setup.Append($"setup.lock({Json(ship.Id)},{Json(target)});");
            var supplies = new Dictionary<string, ScenarioSupply>();
            foreach (var module in ship.Modules)
            {
                var path = module.FitPath ?? paths[ship.Id + "/" + module.Id];
                if (module.AmmoPerActivation > 0) supplies.Add(path, new(module.Ammo, module.ReloadReserve));
                if (module.Target is not null)
                    setup.Append($"setup.setModuleTarget({Json(ship.Id)},{Json(path)},{Json(module.Target)});");
                if (module.StopAtUs is { } stop) Add(stop, ship, new(ship.Id, "deactivate", path));
                if (fixture.Input.DampStopAtUs is { } damp && module.Kind == Rules.Eve.Combat.ModuleKind.SensorDamp)
                    Add(damp, ship, new(ship.Id, "deactivate", path));
            }
            setup.Append($"setup.setSupplies({Json(ship.Id)},{Json(supplies)});");
            foreach (var d in fit.Drones)
            {
                var path = "drone:" + d.Index;
                var deployed = fixture.Input.Ships.Where(s => s.Drone?.Owner == ship.Id
                    && s.Drone.FitPath == path && s.Drone.InitialStatus != "in_bay").ToArray();
                setup.Append($"setup.setDroneState({Json(ship.Id)},{Json(path)},{deployed.Length});");
                if (deployed.Length == 0) continue;
                if (deployed[0].Drone!.Target is { } target)
                    setup.Append($"setup.setDroneTarget({Json(ship.Id)},{Json(path)},{Json(target)});");
                if (deployed[0].Drone!.InitialStatus is null)
                    Add(deployed[0].Drone!.RecallAtUs, ship, new(ship.Id, "deactivate", path));
            }
        }
        foreach (var command in fixture.Input.Commands ?? [])
            Add(command.TimeUs, fixture.Input.Ships.Single(s => s.Id == command.Ship),
                new(command.Ship, "activate", paths[command.Ship + "/" + command.Module], command.Target));
        foreach (var command in fixture.Input.DroneCommands ?? [])
            Add(command.TimeUs, fixture.Input.Ships.Single(s => s.Id == command.Ship),
                new(command.Ship, command.Kind switch { "launch" => "droneLaunch", "engage" => "droneEngage",
                    _ => "droneReturnToBay" }, command.Group, command.Target));
        var duration = Math.Max(1, checked((int)(fixture.ObserveAtUs[^1] / CombatRuleSet.TickUs)));
        return new(fixture.Input.Seed, duration,
            ships.Select(s => s.Team).Distinct().Select(t => new ScenarioTeam(t, t, "#fff")).ToArray(),
            ships, commands, Setup: setup.ToString());

        void Add(long time, CombatCaseShip ship, ReplayCommand command)
        {
            if (time % CombatRuleSet.TickUs != 0) throw new InvalidDataException("Non-tick corpus command");
            commands.Add(new(checked((int)(time / CombatRuleSet.TickUs)), ship.Team, command with { TimeUs = time }));
        }
    }

    internal static InitialFractions Fractions(CombatCaseShip ship) => new(
        ship.Shield.Hitpoints / ship.Shield.Capacity, ship.Armor.Hitpoints / ship.Armor.Capacity,
        ship.Hull.Hitpoints / ship.Hull.Capacity, ship.Capacitor / ship.CapacitorCapacity);
    internal static string State(ModuleState state) => state.ToString().ToLowerInvariant();
    private static string Json(object? value) => JsonSerializer.Serialize(value, FitEvalContract.Json);
    private static double[] Vector(Rules.Eve.Combat.Vec3 value) => [value.X, value.Y, value.Z];
}
