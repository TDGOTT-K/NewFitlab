using NEngine.Kernel.Admission;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Targeting;
using NEngine.Rules.Eve.Combat.Station;
using NEngine.World;
using WorldModel = NEngine.World.World;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayWorld : IPartitionRules, IPartitionSimulation, IVisibility
{
    internal WorldModel World { get; } = new();
    internal Simulation Kernel { get; }
    internal CombatDefinition Definition { get; }
    private readonly Partition partition;
    private readonly Dictionary<string, PartyId> owners = new(StringComparer.Ordinal);
    private readonly Dictionary<string, GlobalId> ships = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> modules = new(StringComparer.Ordinal);
    private readonly HashSet<string> degraded;
    private readonly Dictionary<long, RecordedCommand> submissions = [];
    private readonly List<(RecordedCommand Command, string? Reason)> outcomes = [];
    private readonly List<RecordedCommand> submitted = [];
    private long droneCommandBoundary = -1;
    private int droneCommands;
    private readonly ScenarioSetup setup;
    private readonly ScenarioGrids grids;
    private readonly StationCommandAdmission? stationCommands;
    internal GlobalId Station { get; }
    internal string StationName { get; }

    internal ReplayWorld(ScenarioSetup setup)
    {
        this.setup = setup;
        grids = new(setup.Input.Grids);
        Definition = setup.Combat.Definition;
        Kernel = new(setup.Combat.Simulation);
        var configuredStation = setup.Input.Stations?.SingleOrDefault();
        StationName = configuredStation?.Id ?? "";
        Station = configuredStation is null ? GlobalId.None : World.NewGlobalId();
        partition = World.Add(new(0), this, this, this);
        var nextOwner = 1;
        foreach (var team in setup.Input.Teams.OrderBy(t => t.Id, StringComparer.Ordinal))
            owners.Add(team.Id, new(nextOwner++));
        for (var s = 0; s < Definition.Ships.Length; s++)
        {
            var ship = Definition.Ships[s];
            var global = World.NewGlobalId();
            ships.Add(ship.Id, global);
            partition.Map(global, Definition.Ship(s));
            if (ship.Station is { } stationFit)
                partition.Inventory.Add(global, stationFit.ChargeTypeId, stationFit.InitialQuantity);
            var owner = owners[ship.Team];
            partition.SetControl(global, new(owner, owner, setup.Input.Scripts?.ContainsKey(ship.Team) == true
                ? ControlSource.Script : ControlSource.Manual));
        }
        for (var m = 0; m < Definition.Modules.Length; m++)
            if (!Definition.Modules[m].IsDroneWeapon)
                modules.Add(Definition.Ships[Definition.Modules[m].Ship].Id + "/" + Definition.Modules[m].Id, m);
        degraded = setup.Degraded.Select(d => d.Path).ToHashSet(StringComparer.Ordinal);
        stationCommands = configuredStation is null ? null
            : new StationCommandAdmission(Definition, Kernel.Api<StationApi>(StationFactory.Module), Station);
    }

    internal void Submit(RecordedCommand record)
    {
        submitted.Add(record);
        var command = record.Command;
        if (!owners.TryGetValue(record.Owner, out var owner) || !ships.TryGetValue(command.Ship, out var ship))
        { outcomes.Add((record, "INVALID_TARGET")); return; }
        var target = command.Target is not null && ships.TryGetValue(command.Target, out var t) ? t
            : command.Target == StationName ? Station : GlobalId.None;
        var token = record.CommandSeq;
        submissions.Add(token, record);
        var stationAction = command.Action switch
        {
            "dock" => (int)StationCommand.Dock,
            "undock" => (int)StationCommand.Undock,
            "resupply" => (int)StationCommand.Resupply,
            _ => 0,
        };
        if (stationAction is (int)StationCommand.Undock or (int)StationCommand.Resupply
            && command.Target is null) target = Station;
        var result = partition.Submit(new(owner, ship, stationAction, target,
            A: stationAction == (int)StationCommand.Resupply ? command.Quantity ?? 0 : token + 1, B: token + 1));
        if (result != CommandResult.Queued)
        { outcomes.Add((record, result.ToString().ToUpperInvariant())); submissions.Remove(token); }
    }

    private IReadOnlyList<EventSeed>? TranslateCore(IPartitionContext context, Command command,
        out bool droneGroup)
    {
        droneGroup = false;
        var token = command.B - 1;
        var record = submissions[token];
        submissions.Remove(token);
        var input = record.Command;
        var time = input.TimeUs ?? context.TimeUs + 1;
        if (time <= context.TimeUs || time > context.TimeUs + CombatRuleSet.TickUs)
            return Reject(record, "INVALID_TIME");
        if (ScenarioAuthoredCommands.AuthoredOnly(input.Action))
            return AuthoredCommand(context, command.Subject, record, time);
        if (input.Displacement is not null || input.RadialPulse is not null || input.RadialPulseAfter is not null)
            return Reject(record, "INVALID_ARGS");
        if (input.Action is "dock" or "undock" or "resupply")
        {
            _ = context.TryLocal(command.Subject, out var subject);
            if (Kernel.Api<WarpTravelApi>(EveModules.Id(EveModule.Space)).InTransit(subject))
                return Reject(record, "ENTITY_NOT_IN_SPACE");
            if (stationCommands is null || command.Target != Station)
                return Reject(record, "INVALID_TARGET");
            // Resupply translation schedules a World job: reject before that owning-side effect.
            if (commandSeeds == CombatAdmission.ReplayCommandSeedLimit) return Reject(record, "COMMAND_LIMIT");
            var stationSeeds = stationCommands.Translate(context, command with { B = command.B - 1 }, time);
            return stationSeeds is null ? Reject(record, "UNSUPPORTED_MECHANISM")
                : stationSeeds.Select(seed => seed with { TimeUs = time }).ToArray();
        }
        var key = input.Ship + "/" + input.Module;
        if (input.Module?.StartsWith("drone:", StringComparison.Ordinal) == true)
        {
            droneGroup = true;
            var order = input.Action switch
            {
                "droneLaunch" => DroneOrder.Launch,
                "droneEngage" => DroneOrder.Engage,
                "droneReturnToBay" or "deactivate" => DroneOrder.ReturnToBay,
                "droneReturnAndOrbit" => DroneOrder.ReturnAndOrbit,
                _ => (DroneOrder)0,
            };
            if ((int)order == 0) return Reject(record, "UNSUPPORTED_MECHANISM");
            if ((order == DroneOrder.Engage) != (input.Target is not null)) return Reject(record, "INVALID_ARGS");
            var target = command.Target != GlobalId.None && context.TryLocal(command.Target, out var local)
                ? Definition.ShipOrdinal(local) : -1;
            if (droneCommandBoundary != context.TimeUs)
            { droneCommandBoundary = context.TimeUs; droneCommands = 0; }
            if (droneCommands == CombatAdmission.DroneCommandLimit) return Reject(record, "COMMAND_LIMIT");
            var recalls = new List<EventSeed>();
            for (var d = 0; d < Definition.Drones.Length; d++)
            {
                var drone = Definition.Drones[d];
                if (Definition.Ships[drone.Owner].Id == input.Ship && drone.Parameters.FitPath == input.Module)
                    recalls.Add(new(time, EvePhases.Id(EvePhase.OrdinaryActivation),
                        record.CommandSeq, EveModules.Id(EveModule.Drones), (int)order,
                        Definition.Drone(d), target, -1));
            }
            if (recalls.Count == 0) return Reject(record, "UNSUPPORTED_MECHANISM");
            droneCommands++;
            return recalls;
        }
        if (degraded.Contains(key) && input.Action is "online" or "activate" or "setOverload")
            return Reject(record, "UNSUPPORTED_MECHANISM");
        if (Definition.ReplayProjection && input.Action is "lock" or "unlock" or "approach" or "stop"
            or "orbit" or "keepAtRange" or "alignTo" or "warpTo")
            return ShipCommand(context, command, record);
        return TranslateModuleCommand(context, command, record, time, key);
    }

    private IReadOnlyList<EventSeed>? TranslateModuleCommand(IPartitionContext context, Command command,
        RecordedCommand record, long time, string key)
    {
        var input = record.Command;
        if (!modules.TryGetValue(key, out var m)) return Reject(record, "UNSUPPORTED_MECHANISM");
        var entity = Definition.Module(m);
        var module = Kernel.Api<FittedApi>(EveModules.Id(EveModule.Fitted)).Resolve(entity);
        var thermal = Kernel.Api<ThermalApi>(EveModules.Id(EveModule.Fitted));
        if (input.Action == "setOverload")
        {
            if (input.Enabled is not { } enabled) return Reject(record, "INVALID_ARGS");
            if (!thermal.CanOverload(entity)) return Reject(record, "UNSUPPORTED_MECHANISM");
            if (input.TimeUs is null && !module.Online) return Reject(record, "MODULE_OFFLINE");
            if (input.TimeUs is null && thermal.Burned(entity)) return Reject(record, "MODULE_BURNED_OUT");
            return [new(time, EvePhases.Id(EvePhase.PreDecisionReload), record.CommandSeq,
                EveModules.Id(EveModule.Fitted), 94, entity, enabled ? 1 : 0, -1)];
        }
        if (input.Action == "activate" && input.TimeUs is null && !module.Online)
            return Reject(record, "MODULE_OFFLINE");
        if (input.Action == "activate" && input.TimeUs is null && thermal.Burned(entity))
            return Reject(record, "MODULE_BURNED_OUT");
        var weapon = module.Kind is ModuleKind.Turret or ModuleKind.Missile;
        var jump = module.Kind == ModuleKind.MicroJumpDrive;
        var singleCycle = jump || module.Kind == ModuleKind.Smartbomb;
        var targeted = !singleCycle && module.Kind is not (ModuleKind.LocalRepair or ModuleKind.Injection);
        if (singleCycle && input.Target is not null) return Reject(record, "INVALID_ARGS");
        if (singleCycle && input.Action == "setAutoRepeat") return Reject(record, "UNSUPPORTED_MECHANISM");
        var deferEligibility = input.Action == "activate" && input.TimeUs is not null && targeted;
        if (!deferEligibility && !Kernel.Api<DefenseApi>(EveModules.Id(EveModule.Defense))
            .InSpace(Definition.Ship(module.Ship)))
            return Reject(record, "ENTITY_NOT_IN_SPACE");
        if (input.Action == "reload") return ReloadCommand(record, module, entity, time);
        var destination = module.Kind switch
        {
            ModuleKind.Turret or ModuleKind.Missile => EveModule.Turrets,
            ModuleKind.StasisWeb => EveModule.Web, ModuleKind.TargetPainter => EveModule.Painter,
            ModuleKind.WarpDisruption => EveModule.Warp, ModuleKind.TrackingDisruption => EveModule.Disruption,
            ModuleKind.SensorDamp => EveModule.Damp,
            ModuleKind.Neutralizer => EveModule.Neutralizers, ModuleKind.Nos => EveModule.Nos,
            ModuleKind.Injection => EveModule.Injection, ModuleKind.Ecm => EveModule.Ecm,
            ModuleKind.RemoteCapacitor => EveModule.RemoteCapacitor,
            ModuleKind.LocalRepair or ModuleKind.RemoteRepair => EveModule.Repairs,
            ModuleKind.MicroJumpDrive or ModuleKind.Smartbomb => EveModule.Space,
            _ => (EveModule)(-1),
        };
        var code = 0;
        var target = -1;
        if (input.Action == "setAutoRepeat")
        {
            if (input.Enabled is not { } enabled) return Reject(record, "INVALID_ARGS");
            return [new(time, EvePhases.Id(EvePhase.PreDecisionReload), record.CommandSeq,
                EveModules.Id(destination), 93, entity, enabled ? 1 : 0, -1)];
        }
        if (input.Action == "activate" && command.Target != GlobalId.None
            && context.TryLocal(command.Target, out var local)) target = Definition.ShipOrdinal(local);
        if (input.Target is null && input.Action == "activate" && module.HasTarget) target = module.Target;
        if (input.Action == "activate" && targeted
            && ActivationRejection(m, entity, module, target, deferEligibility) is { } rejection)
            return Reject(record, rejection);
        if (module.Kind is ModuleKind.Turret or ModuleKind.Missile)
            code = input.Action == "activate" && target >= 0 ? 3 : input.Action == "deactivate" ? 5 : 0;
        else if (module.Kind is ModuleKind.StasisWeb or ModuleKind.TargetPainter
            or ModuleKind.WarpDisruption or ModuleKind.TrackingDisruption or ModuleKind.SensorDamp)
            code = input.Action == "deactivate" ? 3 : input.Action == "activate" && target >= 0
                ? module.Kind == ModuleKind.SensorDamp ? 91 : 4 : 0;
        else code = input.Action == "deactivate" ? 90
            : input.Action == "activate" && (!targeted || target >= 0) ? 91 : 0;
        if ((int)destination < 0 || code == 0) return Reject(record, "UNSUPPORTED_MECHANISM");
        // One Rules gate owns fixed-target binding, including mixed timed/untimed commands in a batch.
        // Untimed commands have already received their existing boundary eligibility feedback above.
        if (input.Action == "activate" && targeted && !weapon)
            return [new(time, EvePhases.Id(EvePhase.PreDecisionReload), record.CommandSeq,
                EveModules.Id(EveModule.Fitted), code, entity, target, -1)];
        // Default manual commands use start+1us; explicit within-tick times preserve captured intents.
        var activation = new EventSeed(time, EvePhases.Id(EvePhase.PreDecisionReload), record.CommandSeq,
            EveModules.Id(destination), code, entity, Math.Max(0, target), -1);
        return input.Action == "activate" && targeted
            ? [new(time, EvePhases.Id(EvePhase.PreDecisionReload), record.CommandSeq,
                EveModules.Id(EveModule.Fitted), 1, entity, target, 0), activation] : [activation];
    }

    private string? ActivationRejection(int ordinal, EntityId entity, FittedModule module, int target,
        bool deferEligibility)
    {
        if (target < 0 || target == module.Ship) return "INVALID_TARGET";
        if (!deferEligibility && !(Definition.ReplayProjection
            ? Kernel.Api<TargetingApi>(EveModules.Id(EveModule.Targeting))
                .Contains(Definition.Ship(module.Ship), Definition.Ship(target))
            : Definition.Ships[module.Ship].LockedTargets.Contains(Definition.Ship(target).Index)))
            return "INVALID_TARGET";
        if (!deferEligibility && !Kernel.Api<DefenseApi>(EveModules.Id(EveModule.Defense))
            .InSpace(Definition.Ship(target))) return "INVALID_TARGET";
        // C1-C8 effect owners support one binding. Turrets and launchers support retargeting.
        if (module.HasTarget && module.Target != target
            && module.Kind is not (ModuleKind.Turret or ModuleKind.Missile)) return "UNSUPPORTED_MECHANISM";
        if (!ReceiverSupported(ordinal, target, !deferEligibility)) return "UNSUPPORTED_MECHANISM";
        if (!deferEligibility && module.Kind is (ModuleKind.Turret or ModuleKind.Missile)
            && Kernel.Api<TurretApi>(EveModules.Id(EveModule.Turrets)).Read(entity).ReloadDueUs >= 0)
            return "RELOAD_IN_PROGRESS";
        return null;
    }

    private IReadOnlyList<EventSeed>? ShipCommand(IPartitionContext context, Command command,
        RecordedCommand record)
    {
        var input = record.Command;
        _ = context.TryLocal(command.Subject, out var source);
        if (!Kernel.Api<DefenseApi>(EveModules.Id(EveModule.Defense)).InSpace(source))
            return Reject(record, "ENTITY_NOT_IN_SPACE");
        var target = EntityId.None;
        if (input.Action != "stop" && (!context.TryLocal(command.Target, out target) || target == source
            || !Kernel.Api<DefenseApi>(EveModules.Id(EveModule.Defense)).InSpace(target)))
            return Reject(record, "INVALID_TARGET");
        if (input.Action is "orbit" or "keepAtRange"
            && (input.Range is not { } range || !double.IsFinite(range) || range <= 0))
            return Reject(record, "INVALID_ARGS");
        if (input.Action == "warpTo" && (!double.IsFinite(input.Range ?? 0) || input.Range is < 0
            || input.Range > WarpTravel.MaximumDistance)) return Reject(record, "INVALID_ARGS");
        if (input.Action == "warpTo" && !Kernel.Api<FittedApi>(EveModules.Id(EveModule.Fitted))
            .WarpTravelSupported(source)) return Reject(record, "UNSUPPORTED_MECHANISM");
        if (input.Action == "warpTo")
        {
            if (!Visible(record.Owner).Contains(input.Target!)) return Reject(record, "INVALID_TARGET");
            for (var d = 0; d < Definition.Drones.Length; d++)
                if (Definition.Ship(Definition.Drones[d].Owner) == source
                    && Kernel.Api<DroneApi>(EveModules.Id(EveModule.Drones)).InSpace(Definition.Drone(d)))
                    return Reject(record, "UNSUPPORTED_MECHANISM");
        }
        var locking = input.Action is "lock" or "unlock";
        // Explicit lock times are stateful at execution; untimed commands retain boundary feedback.
        if (locking && input.Action == "lock" && input.TimeUs is null)
        {
            var targeting = Kernel.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
            var rejection = targeting.AcquisitionFailure(source, target);
            if (rejection != EveReason.None) return Reject(record, EveReasonText.Of(rejection)!);
        }
        var code = input.Action switch
        {
            "stop" or "unlock" => 3,
            "lock" => 1,
            "approach" => 2,
            "orbit" => 4,
            "keepAtRange" => 5,
            "alignTo" => 6,
            "warpTo" => 8,
            _ => 0,
        };
        if (code == 0) return Reject(record, "UNSUPPORTED_MECHANISM");
        return [new(input.TimeUs ?? context.TimeUs + 1, EvePhases.Id(EvePhase.PreDecisionReload), record.CommandSeq,
            EveModules.Id(locking ? EveModule.Targeting : EveModule.Space), code, source,
            target == EntityId.None ? 0 : Definition.ShipOrdinal(target),
            input.Action == "warpTo" ? input.Range ?? 0
                : input.Action is "orbit" or "keepAtRange" ? input.Range!.Value : -1)];
    }

    private bool ReceiverSupported(int ordinal, int target, bool checkRuntime)
    {
        var fitted = Kernel.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        var module = fitted.Resolve(Definition.Module(ordinal));
        var space = Kernel.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        CombatShipInput Body(int index)
        {
            var body = setup.Bodies.Single(s => s.Id == Definition.Ships[index].Id);
            var current = space.Read(Definition.Ship(index));
            return body with { Position = current.Position, Velocity = current.Velocity };
        }
        var ship = Body(module.Ship);
        var count = 1;
        for (var m = 0; m < Definition.Modules.Length; m++)
            if (m != ordinal && fitted.Resolve(Definition.Module(m)) is
                { Kind: ModuleKind.TrackingDisruption } other && other.Target == target) count++;
        return CombatReceivers.Supported(ship.Modules.Single(m => m.Id == module.Id),
            ship, Body(target), setup.Fits, count, checkRuntime);
    }

    private IReadOnlyList<EventSeed>? Reject(RecordedCommand command, string reason)
    { outcomes.Add((command, reason)); return null; }

    internal (RecordedCommand[] Commands, (RecordedCommand Command, string? Reason)[] Rejections) DrainCommands()
    {
        var result = (submitted.ToArray(), outcomes.ToArray());
        submitted.Clear(); outcomes.Clear();
        return result;
    }

    public long TimeUs => Kernel.TimeUs;
    internal bool HasStation => stationCommands is not null;
    internal StationRow StationState(EntityId ship) =>
        Kernel.Api<StationApi>(StationFactory.Module).Read(ship);
    public void AdvanceTo(long timeUs) => Kernel.AdvanceTo(timeUs);
    public bool Enqueue(IReadOnlyList<EventSeed> seeds)
    {
        var result = FutureInputAdmission.Compile(Kernel.Definition, TimeUs, seeds);
        return result.Value is not null ? Kernel.Enqueue(result.Value)
            : throw new InvalidDataException("Replay command admission: " + result.Location);
    }
    public object Capture() => Kernel.Capture();
    public void Restore(object snapshot) => Kernel.Restore((NEngine.Kernel.Runtime.WorldSnapshot)snapshot);
    public string StateHash() => Kernel.StateHash();
    internal IReadOnlyList<string> Visible(string owner) => (IReadOnlyList<string>)partition.Observe(owners[owner]);
    internal bool CanSee(string owner, Vec3 position) => CanSee(owners[owner], position);
    private bool CanSee(PartyId owner, Vec3 position)
    {
        if (grids.At(position) is not { } grid) return false;
        var space = Kernel.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        var defense = Kernel.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        for (var s = 0; s < Definition.Ships.Length; s++)
            if (partition.ControlOf(ships[Definition.Ships[s].Id]).Owner == owner
                && defense.InSpace(Definition.Ship(s)) && grids.At(space.Read(Definition.Ship(s)).Position) == grid)
                return true;
        return false;
    }
    public IEnumerable<GlobalId> Visible(IPartitionContext context, PartyId observer)
    {
        var space = Kernel.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        var travel = Kernel.Api<WarpTravelApi>(EveModules.Id(EveModule.Space));
        for (var s = 0; s < Definition.Ships.Length; s++)
            // Destroyed contacts still carry destruction events; only station docking hides a hull here.
            if ((!HasStation || !StationState(Definition.Ship(s)).Docked)
                && (partition.ControlOf(ships[Definition.Ships[s].Id]).Owner == observer
                    || !travel.InTransit(Definition.Ship(s)) && CanSee(observer,
                        space.Read(Definition.Ship(s)).Position)))
                yield return ships[Definition.Ships[s].Id];
    }
    public object Observe(IPartitionContext context, PartyId observer, IReadOnlyList<GlobalId> visible)
        => visible.Select(global =>
        {
            _ = context.TryLocal(global, out var local);
            return Definition.Name(local);
        }).ToArray();
    public void Complete(IPartitionContext context, ServiceJob job) => stationCommands?.Complete(context, job);
    public void Receive(IPartitionContext context, Mail mail) => throw new NotSupportedException();
}
