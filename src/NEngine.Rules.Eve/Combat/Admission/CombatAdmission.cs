using NEngine.Dogma.Fit;
using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Missiles;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Neutralizers;
using NEngine.Rules.Eve.Combat.Nos;
using NEngine.Rules.Eve.Combat.Injection;
using NEngine.Rules.Eve.Combat.Ecm;
using NEngine.Rules.Eve.Combat.Damp;
using NEngine.Rules.Eve.Combat.Disruption;
using NEngine.Rules.Eve.Combat.Web;
using NEngine.Rules.Eve.Combat.Painter;
using NEngine.Rules.Eve.Combat.Warp;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.RemoteCapacitor;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat.Admission;

/// <summary>Admitted combat run: the shared definition plus the compiled kernel input.</summary>
public sealed record CombatSession(CombatDefinition Definition, AdmittedSimulation Simulation);

/// <summary>
/// The single trust boundary for combat input. Every check lives here; modules assume admitted data.
/// Entity numbering keeps sorted body slots stable for replay, while hull and drone ordinals are admitted
/// separately. Modules are appended in body-slot order; each module's Ship field is its hull ordinal, and
/// a drone weapon additionally carries its dense drone ordinal.
/// </summary>
public static partial class CombatAdmission
{
    public const string TurretSampleDomain = "turret-hit-quality-v1";
    public const int DroneCommandLimit = 128;
    public static CombatAdmissionResult Compile(CombatScenario input, bool replayProjection = false,
        bool scriptControls = false)
        => Compile(input, replayProjection, scriptControls, null);

    private static CombatAdmissionResult Compile(CombatScenario input, bool replayProjection,
        bool scriptControls, IReadOnlyDictionary<CompiledFit, FitResult>? evaluated,
        DisplacementRequest[]? displacements = null, int pulseCommandsPerTick = 0,
        DelayedRadialPulseRequest[]? delayedPulses = null)
    {
        var bodiesInput = new CombatShipInput[input.Ships.Count];
        for (var i = 0; i < bodiesInput.Length; i++) bodiesInput[i] = input.Ships[i];
        var prepared = false;
        foreach (var body in bodiesInput) prepared |= body.SessionFit is not null;
        if (scriptControls && (!prepared || !replayProjection)) return Reject(CombatAdmissionError.Value, "scripts");
        if (prepared && !replayProjection) return Reject(CombatAdmissionError.Value, "sessionFit");
        var results = evaluated ?? EvaluateFits(input);
        if (prepared)
        {
            var fittedError = PreparedFits(input, bodiesInput, results);
            if (fittedError != CombatAdmissionError.None) return Reject(fittedError, "sessionFit");
        }
        if (!prepared)
        {
        var stationError = StationFits(input, bodiesInput, results);
        if (stationError != CombatAdmissionError.None) return Reject(stationError, "station");
        var reloadError = ReloadFits(input, bodiesInput, results);
        if (reloadError != CombatAdmissionError.None) return Reject(reloadError, "reload");
        var remoteError = RemoteCapacitors(input, bodiesInput, results, out _);
        if (remoteError != CombatAdmissionError.None) return Reject(remoteError, "remoteCapacitor");
        var repairError = RemoteRepairs(input, bodiesInput, results);
        if (repairError != CombatAdmissionError.None) return Reject(repairError, "remoteRepairs");
        var painterError = PainterModules(input, bodiesInput, results, out _);
        if (painterError != CombatAdmissionError.None) return Reject(painterError, "targetPainter");
        var neutralizerError = Neutralizers(input, bodiesInput, results, out _);
        if (neutralizerError != CombatAdmissionError.None) return Reject(neutralizerError, "neutralizers");
        var nosError = NosModules(input, bodiesInput, results, out _);
        if (nosError != CombatAdmissionError.None) return Reject(nosError, "nos");
        var injectionError = Injection(input, bodiesInput, results, out _);
        if (injectionError != CombatAdmissionError.None) return Reject(injectionError, "injection");
        var ecmError = EcmModules(input, bodiesInput, results, out _);
        if (ecmError != CombatAdmissionError.None) return Reject(ecmError, "ecm");
        var dampError = DampModules(input, bodiesInput, results, out _);
        if (dampError != CombatAdmissionError.None) return Reject(dampError, "damp");
        var disruptionError = TrackingDisruption(input, bodiesInput, results, out _);
        if (disruptionError != CombatAdmissionError.None) return Reject(disruptionError, "trackingDisruption");
        var webError = WebModules(input, bodiesInput, results, out _);
        if (webError != CombatAdmissionError.None) return Reject(webError, "stasisWeb");
        var warpError = WarpDisruption(input, bodiesInput, results, out _);
        if (warpError != CombatAdmissionError.None) return Reject(warpError, "warpDisruption");
        }
        var neutralizers = Has(bodiesInput, ModuleKind.Neutralizer);
        var nos = Has(bodiesInput, ModuleKind.Nos);
        var injection = Has(bodiesInput, ModuleKind.Injection);
        var ecm = Has(bodiesInput, ModuleKind.Ecm);
        var damp = Has(bodiesInput, ModuleKind.SensorDamp);
        var disruption = Has(bodiesInput, ModuleKind.TrackingDisruption);
        var warp = Has(bodiesInput, ModuleKind.WarpDisruption);
        var web = Has(bodiesInput, ModuleKind.StasisWeb);
        var painter = Has(bodiesInput, ModuleKind.TargetPainter);
        var remoteCapacitor = Has(bodiesInput, ModuleKind.RemoteCapacitor);
        Array.Sort(bodiesInput, (a, b) => string.CompareOrdinal(a.Id, b.Id));
        var identities = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < bodiesInput.Length; i++)
            if (string.IsNullOrEmpty(bodiesInput[i].Id) || !identities.TryAdd(bodiesInput[i].Id, i))
                return Reject(CombatAdmissionError.Identity, $"ships[{bodiesInput[i].Id}]");
        var hullCount = 0;
        for (var i = 0; i < bodiesInput.Length; i++) if (bodiesInput[i].Drone is null) hullCount++;
        var ships = new CombatShipInput[hullCount];
        var dronesInput = new CombatShipInput[bodiesInput.Length - hullCount];
        hullCount = 0;
        var droneCount = 0;
        for (var i = 0; i < bodiesInput.Length; i++)
            if (bodiesInput[i].Drone is null) ships[hullCount++] = bodiesInput[i];
            else dronesInput[droneCount++] = bodiesInput[i];
        var shipIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < ships.Length; i++) shipIndex.Add(ships[i].Id, i);
        var shipDefinitions = new ShipDefinition[ships.Length];
        var bodies = new ShipDefinition[bodiesInput.Length];
        var shipEntities = new int[ships.Length];
        var droneEntities = new int[dronesInput.Length];
        var modules = new List<FittedModule>();
        var hull = 0;
        var drone = 0;
        for (var body = 0; body < bodiesInput.Length; body++)
        {
            var inputShip = bodiesInput[body];
            var ordinal = inputShip.Drone is null ? hull
                : shipIndex.TryGetValue(inputShip.Drone.Owner, out var owner) ? owner : -1;
            var droneOrdinal = inputShip.Drone is null ? -1 : drone;
            var error = Ship(inputShip, ordinal, body, identities, shipIndex, input.Seed, modules, results,
                out var definition,
                out var location, droneOrdinal, input.Station);
            if (error != CombatAdmissionError.None) return Reject(error, location);
            bodies[body] = definition!;
            if (inputShip.Drone is null)
            {
                shipDefinitions[hull] = definition!;
                shipEntities[hull++] = body;
            }
            else droneEntities[drone++] = body;
        }
        var projectiles = 0L;
        foreach (var module in modules)
            if (module.Missile is { } missile)
                projectiles += 1 + ((long)Math.Ceiling(missile.FlightSeconds) * 1_000_000 - 1) / module.CycleUs + 1;
        if (projectiles > 100_000) return Reject(CombatAdmissionError.Capacity, "missiles");
        var droneError = Drones(dronesInput, ships, shipDefinitions, shipIndex, modules, results,
            out var drones, out var droneLocation);
        if (droneError != CombatAdmissionError.None) return Reject(droneError, droneLocation);
        EventSeed[] seeds = [];
        var commandError = prepared ? SessionSamples(input.Seed, shipDefinitions, modules)
            : Commands(input, shipDefinitions, shipIndex, modules, out seeds);
        if (commandError != CombatAdmissionError.None) return Reject(commandError, "commands");
        var droneOrdersError = DroneOrders(input, drones, droneEntities, shipDefinitions,
            shipIndex, modules, results, ref seeds);
        if (droneOrdersError != CombatAdmissionError.None) return Reject(droneOrdersError, "droneCommands");
        var compiledModules = new FittedModule[modules.Count];
        modules.CopyTo(compiledModules);
        var delayedPulseCount = delayedPulses?.Length ?? 0;
        var fittedPulseCount = 0;
        foreach (var module in compiledModules)
            if (module.Kind == ModuleKind.Smartbomb) fittedPulseCount++;
        var combat = new CombatDefinition(input.Seed, shipDefinitions, bodies, shipEntities, droneEntities,
            compiledModules, (int)projectiles, drones,
            prepared || input.Commands is not null || input.DroneCommands is not null,
            input.ReloadCommands is not null,
            input.Station is not null, replayProjection, scriptControls, displacements,
            (pulseCommandsPerTick + fittedPulseCount) * Math.Max(0, hull - 1) + delayedPulseCount * hull,
            delayedPulses);
        var factories = new List<IModuleFactory>
        {
            new CapacitorFactory(combat), new DefenseFactory(combat), new SpaceFactory(combat),
            new TargetingFactory(combat), new TurretFactory(combat), new RepairFactory(combat),
            new FittedFactory(combat),
        };
        var stationModules = input.Station is not null;
        // Kernel module identities form a dense prefix; later families require the earlier factories.
        // Propagate requirements backwards, then append each owner once in published ID order.
        var remoteCapacitorModules = remoteCapacitor || stationModules;
        var painterModules = painter || remoteCapacitorModules;
        var webModules = web || painterModules;
        var warpModules = warp || webModules;
        var disruptionModules = disruption || warpModules;
        var dampModules = damp || disruptionModules;
        var ecmModules = ecm || dampModules;
        var injectionModules = injection || ecmModules;
        var nosModules = nos || injectionModules;
        var neutralizerModules = neutralizers || nosModules;
        var droneModules = combat.HasDrones || neutralizerModules;
        var missileModules = projectiles != 0 || droneModules;
        if (missileModules)
            factories.Add(new MissileFactory(combat));
        if (droneModules)
            factories.Add(new DroneFactory(combat));
        if (neutralizerModules)
            factories.Add(new NeutralizerFactory(combat));
        if (nosModules)
            factories.Add(new NosFactory(combat));
        if (injectionModules)
            factories.Add(new InjectionFactory(combat));
        if (ecmModules)
            factories.Add(new EcmFactory(combat));
        if (dampModules)
            factories.Add(new DampFactory(combat));
        if (disruptionModules)
            factories.Add(new DisruptionFactory(combat));
        if (warpModules)
            factories.Add(new WarpFactory(combat));
        if (webModules)
            factories.Add(new WebFactory(combat));
        if (painterModules)
            factories.Add(new PainterFactory(combat));
        if (remoteCapacitorModules)
            factories.Add(new RemoteCapacitorFactory(combat));
        if (stationModules)
            factories.Add(new StationFactory(combat));
        if (replayProjection)
            for (var i = 0; i < factories.Count; i++)
                if (factories[i].Id == EveModules.Id(EveModule.Turrets)
                    || factories[i].Id == EveModules.Id(EveModule.Repairs)
                    || factories[i].Id.Value >= EveModules.Id(EveModule.Neutralizers).Value
                        && factories[i].Id.Value <= EveModules.Id(EveModule.RemoteCapacitor).Value)
                    factories[i] = new Cycles.CycleControlFactory(combat, factories[i]);
        // Each module has at most two pending queue events (activation plus reload or completion), plus one
        // damage batch per boundary; every boundary handles at most a few events per module.
        var capacity = combat.EntityCount + (int)projectiles;
        var events = (replayProjection ? 3 : 2) * combat.Modules.Length + (int)projectiles + 8 + seeds.Length
            + (replayProjection ? ships.Length * 8 : 0);
        // Runtime orders add lock deadlines and invalidated guidance clocks. Fixed-drone scenarios retain
        // their original allocator layout, which is part of the bitwise snapshot contract.
        foreach (var admittedDrone in drones)
            if (admittedDrone.Parameters.RuntimeOrders) events += 2;
        var commandWork = replayProjection ? ReplayCapacity(combat, ref events) : 0;
        // One completion per delayed request, including cases where all delays cross the same boundary.
        var delayedCompletions = combat.Displacements.Length + delayedPulseCount;
        events += delayedCompletions;
        commandWork += delayedCompletions;
        var kernel = SimulationAdmission.Compile(new(capacity, combat.EntityCount, EvePhases.Count, events,
            BoundaryBudget: 64 * (capacity + 4 + commandWork) + combat.PulseHitCapacity,
            factories, seeds, EvePhases.Policies(),
            MaxBufferedEvents: 1 << 20));
        return kernel.Accepted
            ? new(new CombatSession(combat, kernel.Value!), CombatAdmissionError.None, "")
            : Reject(CombatAdmissionError.Capacity, kernel.Location);
    }

    private static CombatAdmissionResult Reject(CombatAdmissionError error, string location) =>
        new(null, error, location);
}
