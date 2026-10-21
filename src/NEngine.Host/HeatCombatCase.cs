using System.Text.Json;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host.CombatReplay;
using NEngine.Host.Fitting;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Turrets;

namespace NEngine.Host;

/// <summary>Schema20 command evidence. Native identities are inputs to independent random streams.</summary>
public sealed class HeatCombatCase
{
    private readonly JsonElement input;
    public string Id { get; }
    public string Group { get; }
    public long[] ObserveAtUs { get; }

    private HeatCombatCase(JsonElement root)
    {
        if (root.GetProperty("schemaVersion").GetInt32() is not (20 or 21)
            || root.GetProperty("partition").GetInt32() != 0
            || root.GetProperty("ruleset").GetString() != "eve-sde-3503375-combat-slice-v1")
            throw new InvalidDataException("Unsupported heat evidence contract.");
        Id = root.GetProperty("id").GetString()!;
        Group = root.GetProperty("group").GetString()!;
        input = root.GetProperty("input").Clone();
        ObserveAtUs = root.GetProperty("observeAtUs").Deserialize<long[]>()!;
        if (ObserveAtUs.Length < 2 || ObserveAtUs[0] != 0
            || ObserveAtUs.Zip(ObserveAtUs.Skip(1)).Any(p => p.First >= p.Second))
            throw new InvalidDataException("Heat observation times must increase from zero.");
    }

    public static HeatCombatCase Read(string file)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(file));
        var result = new HeatCombatCase(document.RootElement);
        if (result.Id != Path.GetFileNameWithoutExtension(file))
            throw new InvalidDataException("Heat evidence identity differs.");
        return result;
    }

    public IReadOnlyDictionary<string, double> Run(StaticData data, bool restore = false)
    {
        var session = Compile(data);
        var definition = session.Definition;
        var simulation = new Simulation(session.Simulation);
        var seeds = Commands(definition);
        var admitted = FutureInputAdmission.Compile(session.Simulation, 0, seeds);
        if (admitted.Value is null || !simulation.Enqueue(admitted.Value))
            throw new InvalidDataException("Heat command admission failed: " + admitted.Location);
        var fitted = simulation.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        var thermal = simulation.Api<ThermalApi>(EveModules.Id(EveModule.Fitted));
        var turret = simulation.Api<TurretApi>(EveModules.Id(EveModule.Turrets));
        var control = simulation.Api<CycleControlApi>(EveModules.Id(EveModule.Turrets));
        var defense = simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var capacitor = simulation.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        var result = new SortedDictionary<string, double>(StringComparer.Ordinal);
        var nominal = new Dictionary<long, double>();
        var shotOrdinals = new Dictionary<int, int>();
        var rolls = new Dictionary<(int, int), int>();
        var eventStats = new Dictionary<string, double>();
        foreach (var time in ObserveAtUs)
        {
            simulation.AdvanceTo(time);
            foreach (var e in simulation.DrainEvents())
            {
                if (e.Code == (int)EveEvent.WeaponSampled) nominal[e.CauseSequence] = e.Value;
                if (e.Code == (int)EveEvent.TurretResolved)
                {
                    var m = definition.ModuleOf(e.Subject);
                    var ordinal = shotOrdinals.GetValueOrDefault(e.Subject.Index) + 1;
                    shotOrdinals[e.Subject.Index] = ordinal;
                    var path = "shots/" + definition.Ships[m.Ship].Id + "/" + m.Id + "/" + ordinal + "/";
                    eventStats[path + "damage"] = e.Value;
                    eventStats[path + "hit"] = e.Reason == (int)EveReason.Miss ? 0 : 1;
                    eventStats[path + "multiplier"] = e.Value / nominal[e.CauseSequence];
                }
                if (e.Code is (int)EveEvent.ThermalRoll or (int)EveEvent.ThermalChance)
                {
                    var m = definition.ModuleOf(e.Subject);
                    var member = definition.Ships[m.Ship].Fitted!.Thermal!.Members[e.Reason];
                    var identity = input.GetProperty("ships").EnumerateArray()
                        .Single(s => s.GetProperty("id").GetString() == definition.Ships[m.Ship].Id);
                    var recipient = Identity(data, identity, member.Path);
                    var key = (e.Subject.Index, e.Reason);
                    var ordinal = rolls.GetValueOrDefault(key);
                    if (e.Code == (int)EveEvent.ThermalRoll) rolls[key] = ++ordinal;
                    var path = "thermal/" + definition.Ships[m.Ship].Id + "/" + m.Id + "/"
                        + recipient + "/" + ordinal + "/";
                    eventStats[path + (e.Code == (int)EveEvent.ThermalRoll ? "sample" : "probability")] = e.Value;
                }
                if (e.Code is (int)EveEvent.CommandAccepted or (int)EveEvent.CommandRejected)
                {
                    var m = definition.ModuleOf(e.Subject);
                    var command = input.GetProperty("heatCommands").EnumerateArray().Single(c =>
                        c.GetProperty("timeUs").GetInt64() == e.TimeUs
                        && c.GetProperty("module").GetString() == m.Id
                        && c.GetProperty("ship").GetString() == definition.Ships[m.Ship].Id);
                    var path = "commands/heat/" + definition.Ships[m.Ship].Id + "/" + m.Id + "/"
                        + e.TimeUs + "/" + command.GetProperty("kind").GetString() + "/code";
                    if (e.Code == (int)EveEvent.CommandRejected && e.Reason != (int)EveReason.ModuleBurnedOut)
                        throw new InvalidDataException("Unexpected heat rejection: "
                            + EveReasonText.Of((EveReason)e.Reason));
                    eventStats[path] = e.Code == (int)EveEvent.CommandAccepted ? 0 : -104;
                }
            }
            var prefix = time + "/";
            foreach (var (key, value) in eventStats) result[prefix + key] = value;
            for (var s = 0; s < definition.Ships.Length; s++)
            {
                var entity = definition.Ship(s);
                var path = prefix + "ships/" + definition.Ships[s].Id + "/";
                var hp = defense.Hitpoints(entity, time);
                result[path + "shield"] = hp.Shield; result[path + "armor"] = hp.Armor;
                result[path + "hull"] = hp.Hull; result[path + "destroyed"] = hp.Hull == 0 ? 1 : 0;
                result[path + "capacitor"] = capacitor.Amount(entity, time);
                if (thermal.Supported(entity))
                    for (var r = 0; r < 3; r++)
                        result[path + "heat/" + new[] { "high", "mid", "low" }[r]] = thermal.Rack(entity, r).At(time);
            }
            if (input.TryGetProperty("sourceHeat", out _))
                SourceHeatProjection.Observe(simulation, definition, data, input, time, result);
            else
            for (var m = 0; m < definition.Modules.Length; m++)
            {
                var entity = definition.Module(m);
                var module = fitted.Resolve(entity);
                var path = prefix + "modules/" + definition.Ships[module.Ship].Id + "/" + module.Id + "/";
                var row = turret.Read(entity);
                var ship = definition.Ship(module.Ship);
                var heat = thermal.Read(ship, module.ThermalMember);
                var member = definition.Ships[module.Ship].Fitted!.Thermal!.Members[module.ThermalMember];
                result[path + "active"] = control.Read(entity).DesiredActive ? 1 : 0;
                result[path + "activations"] = row.Activations;
                result[path + "readyAtUs"] = row.ReadyAtUs; result[path + "ammo"] = row.Ammo;
                result[path + "live/available"] = heat.BurnedAtUs < 0 ? 1 : 0;
                result[path + "live/damage"] = module.Damage; result[path + "live/cycleUs"] = module.CycleUs;
                // The native unavailable ability retains its admitted range, not an active fitted capability.
                result[path + "live/range"] = heat.BurnedAtUs >= 0
                    ? definition.ModuleOf(entity).Range : fitted.Optimal(entity);
                result[path + "live/capacitorCost"] = module.CapacitorCost;
                var enrolled = input.GetProperty("ships").EnumerateArray()
                    .Single(s => s.GetProperty("id").GetString() == definition.Ships[module.Ship].Id)
                    .GetProperty("participant").GetProperty("moduleOverloadExperiment");
                if (enrolled.ValueKind == JsonValueKind.Array
                    && enrolled.EnumerateArray().Any(m => m.GetString() == module.Id))
                {
                    result[path + "overload/requested"] = heat.Requested ? 1 : 0;
                    result[path + "overload/applied"] = heat.Applied ? 1 : 0;
                }
                result[path + "thermal/capacity"] = member.Capacity;
                result[path + "thermal/hitpoints"] = heat.Hitpoints;
                result[path + "thermal/burned"] = heat.BurnedAtUs >= 0 ? 1 : 0;
                result[path + "thermal/burnedAtUs"] = heat.BurnedAtUs;
            }
            if (!restore || time == ObserveAtUs[^1]) continue;
            var snapshot = simulation.Capture();
            var hash = simulation.StateHash();
            simulation.AdvanceTo(ObserveAtUs[^1]);
            simulation.DrainEvents();
            simulation.Restore(snapshot);
            if (simulation.StateHash() != hash) throw new InvalidDataException("Thermal snapshot differs.");
        }
        return result;
    }

    public CombatSession Compile(StaticData data)
    {
        var ships = input.GetProperty("ships").EnumerateArray().ToArray();
        var publicShips = ships.Select(s =>
        {
            var fit = Eft.Parse(data, s.GetProperty("heatEft").GetString()!, SkillProfile.AllFive).Fit!;
            var id = s.GetProperty("id").GetString()!;
            return new ScenarioShip(id, s.GetProperty("team").GetString()!, id,
                new(FitEvalContract.Version, fit.HullTypeId,
                fit.Modules.Select(m => new FitModuleRequest(m.Rack, m.Index, m.TypeId, ModuleState.Online,
                    m.ChargeTypeId)).ToArray(), [], fit.Implants, fit.Boosters, fit.Skills));
        }).ToArray();
        var scenario = new ScenarioInput(input.GetProperty("seed").GetUInt64(),
            checked((int)(ObserveAtUs[^1] / 1_000_000)),
            publicShips.Select(s => s.Team).Distinct().Select(t => new ScenarioTeam(t, t, "#fff")).ToArray(),
            publicShips);
        var state = new ScenarioBuilder(scenario).State;
        state = state with { Ships = state.Ships.Select(s => s with
        {
            Position = ships.Single(i => i.GetProperty("id").GetString() == s.Id)
                .GetProperty("position").Deserialize<Vec3>(CombatCase.JsonOptions),
            Locks = input.GetProperty("locks").GetProperty(s.Id).Deserialize<string[]>()!,
            Fractions = Fractions(ships.Single(i => i.GetProperty("id").GetString() == s.Id)),
            Supplies = ships.Single(i => i.GetProperty("id").GetString() == s.Id)
                .GetProperty("modules").EnumerateArray().Where(m =>
                    publicShips.Single(p => p.Id == s.Id).Fit.Modules.Any(mm => mm.ChargeTypeId is not null
                        && Identity(data, ships.Single(i => i.GetProperty("id").GetString() == s.Id),
                            mm.Rack.ToString().ToLowerInvariant() + ":" + mm.Index)
                        == m.GetProperty("id").GetString())).ToDictionary(m =>
                    publicShips.Single(p => p.Id == s.Id).Fit.Modules.Select(mm => mm.Rack.ToString()
                        .ToLowerInvariant() + ":" + mm.Index)
                        .Single(path => Identity(data, ships.Single(i => i.GetProperty("id").GetString() == s.Id),
                            path) == m.GetProperty("id").GetString()),
                    m => new ScenarioSupply(m.GetProperty("ammo").GetInt32(), 0)),
        }).ToArray() };
        var setup = ScenarioAdmission.Compile(data, new(data), scenario, state, null);
        var bodies = setup.Bodies.Select(b =>
        {
            var source = ships.Single(s => s.GetProperty("id").GetString() == b.Id);
            var identities = setup.Fits[b.Id].Items.Where(i => i.Kind == ItemKind.Module)
                .ToDictionary(i => i.Path!, i => Identity(data, source, i.Path!));
            var participant = source.GetProperty("participant");
            var hp = new Dictionary<string, double>();
            if (participant.GetProperty("moduleThermalDamageExperiment") is { ValueKind: JsonValueKind.Object } plan)
                foreach (var p in plan.GetProperty("initialModuleHitpoints").EnumerateObject())
                    hp.Add(identities.Single(i => i.Value == p.Name).Key, p.Value.GetDouble());
            return b with { ThermalIdentities = identities, InitialModuleHitpoints = hp,
                Modules = b.Modules.Select(m => m with { Id = identities[m.Id] }).ToArray() };
        }).ToArray();
        var admitted = CombatAdmission.Compile(new(input.GetProperty("seed").GetUInt64(), bodies),
            replayProjection: true);
        return admitted.Value ?? throw new InvalidDataException(admitted.Location + ": " + admitted.Error);
    }

    internal static string Identity(StaticData data, JsonElement ship, string path)
    {
        var fit = Eft.Parse(data, ship.GetProperty("heatEft").GetString()!, SkillProfile.AllFive).Fit!;
        var module = fit.Modules.Single(m => FitInput.Path(m) == path);
        return ship.GetProperty("participant").GetProperty("fit").GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("typeId").GetInt32() == module.TypeId
                && i.GetProperty("slotIndex").GetInt32() == module.Index).GetProperty("id").GetString()!;
    }

    public EventSeed[] Commands(CombatDefinition definition) => input.GetProperty("heatCommands").EnumerateArray()
        .Select((c, order) =>
        {
            var ship = c.GetProperty("ship").GetString();
            var id = c.GetProperty("module").GetString();
            var index = Enumerable.Range(0, definition.Modules.Length).Single(m => definition.Modules[m].Id == id
                && definition.Ships[definition.Modules[m].Ship].Id == ship);
            var action = c.GetProperty("kind").GetString();
            var module = definition.Modules[index];
            var weapon = module.Kind is ModuleKind.Turret or ModuleKind.Missile;
            var targeted = module.Kind is not (ModuleKind.LocalRepair or ModuleKind.Injection);
            var token = action == "overload" ? c.GetProperty("overheated").GetBoolean() ? 1 : 0
                : action == "activate" && targeted ? Enumerable.Range(0, definition.Ships.Length)
                    .Single(s => definition.Ships[s].Id == c.GetProperty("target").GetString()) : 0;
            return new EventSeed(c.GetProperty("timeUs").GetInt64(), EvePhases.Id(EvePhase.PreDecisionReload),
                order, EveModules.Id(action == "overload" || action == "activate" && targeted && !weapon
                    ? EveModule.Fitted : SourceHeatProjection.Owner(module.Kind)),
                action == "overload" ? 94 : SourceHeatProjection.Code(module.Kind, action == "activate"),
                definition.Module(index), token, -1);
        }).ToArray();

    private static InitialFractions Fractions(JsonElement ship)
    {
        var participant = ship.GetProperty("participant");
        double Read(string name) => participant.GetProperty(name + "Fraction").GetDouble();
        return new(Read("shield"), Read("armor"), Read("hull"), Read("capacitor"));
    }
}
