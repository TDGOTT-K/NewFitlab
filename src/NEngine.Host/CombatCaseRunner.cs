using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Missiles;
using NEngine.Data;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Targeting;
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

namespace NEngine.Host;

/// <summary>Cold projection of existing combat APIs. Does not introduce combat mechanics.</summary>
public static class CombatCaseRunner
{
    public static IReadOnlyDictionary<string, double> Run(CombatCase scenario, StaticData? data = null)
    {
        if (scenario.SchemaVersion == 18) return NavigationCombatCase.Run(scenario, data!);
<<<<<<< HEAD
        if (scenario.SchemaVersion == 19 || scenario.CaptureFamily == "drone-return-orbit-v1")
            return RuntimeDroneCombatCase.Run(scenario, data!);
=======
        if (scenario.SchemaVersion is 19 or 21) return RuntimeDroneCombatCase.Run(scenario, data!);
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
        var eventKinds = CombatEventObservations.Kinds(scenario.SchemaVersion);
        var admitted = CombatAdmission.Compile(scenario.Input.Scenario(data));
        var session = admitted.Value
            ?? throw new InvalidDataException($"{admitted.Error}: {admitted.Location}");
        var definition = session.Definition;
        var simulation = new Simulation(session.Simulation);
        var defense = simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var capacitor = simulation.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        var turrets = simulation.Api<TurretApi>(EveModules.Id(EveModule.Turrets));
        var repairs = simulation.Api<RepairApi>(EveModules.Id(EveModule.Repairs));
        var drones = definition.HasDrones ? simulation.Api<DroneApi>(EveModules.Id(EveModule.Drones)) : null;
        var space = simulation.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        var fitted = simulation.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        var targeting = simulation.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
        var neutralizers = scenario.SchemaVersion == 6
            ? simulation.Api<NeutralizerApi>(EveModules.Id(EveModule.Neutralizers)) : null;
        var nos = scenario.SchemaVersion == 7 ? simulation.Api<NosApi>(EveModules.Id(EveModule.Nos)) : null;
        var injection = scenario.SchemaVersion == 8
            ? simulation.Api<InjectionApi>(EveModules.Id(EveModule.Injection)) : null;
        var ecm = scenario.SchemaVersion == 9 ? simulation.Api<EcmApi>(EveModules.Id(EveModule.Ecm)) : null;
        var damp = scenario.SchemaVersion == 10 ? simulation.Api<DampApi>(EveModules.Id(EveModule.Damp)) : null;
        var disruption = scenario.SchemaVersion == 11
            ? simulation.Api<DisruptionApi>(EveModules.Id(EveModule.Disruption)) : null;
        var web = scenario.SchemaVersion == 13 ? simulation.Api<WebApi>(EveModules.Id(EveModule.Web)) : null;
        var painter = scenario.SchemaVersion == 14
            ? simulation.Api<PainterApi>(EveModules.Id(EveModule.Painter)) : null;
        var warp = scenario.SchemaVersion == 12 ? simulation.Api<WarpApi>(EveModules.Id(EveModule.Warp)) : null;
        var remoteCapacitor = scenario.SchemaVersion == 16
            ? simulation.Api<RemoteCapacitorApi>(EveModules.Id(EveModule.RemoteCapacitor)) : null;
        var result = new SortedDictionary<string, double>(StringComparer.Ordinal);
        var eventCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var shotCounts = new Dictionary<int, long>();
        foreach (var time in scenario.ObserveAtUs)
        {
            simulation.AdvanceTo(time);
            foreach (var e in simulation.DrainEvents())
            {
                var kind = ((EveEvent)e.Code).ToString();
                eventCounts[kind] = eventCounts.GetValueOrDefault(kind) + 1;
                if (scenario.SchemaVersion == 2 && e.Code == (int)EveEvent.TurretResolved)
                    CombatShotObservations.Project(definition, fitted, e, shotCounts, result);
            }
            var prefix = time.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/";
            CombatEventObservations.Project(eventKinds, prefix, eventCounts, result);
            for (var i = 0; i < definition.Ships.Length; i++)
            {
                var ship = definition.Ship(i);
                var hp = defense.Hitpoints(ship, time);
                var path = prefix + "ships/" + definition.Ships[i].Id + "/";
                result[path + "shield"] = hp.Shield;
                result[path + "armor"] = hp.Armor;
                result[path + "hull"] = hp.Hull;
                result[path + "capacitor"] = capacitor.Amount(ship, time);
                if (remoteCapacitor is not null)
                {
                    result[path + "capacitorCapacity"] = definition.Ships[i].Capacitor.Capacity;
                    for (var t = 0; t < definition.Ships.Length; t++)
                        result[path + "locks/" + definition.Ships[t].Id] =
                            targeting.Contains(ship, definition.Ship(t)) ? 1 : 0;
                }
                if (painter is not null)
                {
                    result[path + "painter/fittedSignature"] = definition.Ships[i].SignatureRadius;
                    result[path + "painter/signature"] = fitted.Signature(ship);
                    result[path + "painter/nativeSignature"] = fitted.Signature(ship);
                }
                if (web is not null)
                {
                    result[path + "web/fittedMaxSpeed"] = definition.Ships[i].FittedMaxSpeed;
                    result[path + "web/maxSpeed"] = fitted.MaxSpeed(ship);
                    result[path + "web/nativeMaxSpeed"] = fitted.MaxSpeed(ship);
                }
                if (warp is not null) result[path + "warp/status"] = fitted.WarpStatus(ship);
                if (scenario.SchemaVersion is 5 or 9 or 10)
                {
                    result[path + "destroyed"] = defense.InSpace(ship) ? 0 : 1;
                    for (var t = 0; t < definition.Ships.Length; t++)
                        result[path + "locks/" + definition.Ships[t].Id] =
                            targeting.Contains(ship, definition.Ship(t)) ? 1 : 0;
                    if (ecm is not null)
                    {
                        result[path + "ecm/sources"] = ecm.Sources(ship);
                        result[path + "ecm/sourceLockAllowed"] =
                            targeting.Failure(ship, definition.Ship(1 - i)) == EveReason.None ? 1 : 0;
                    }
                }
                if (damp is not null)
                {
                    result[path + "lockRange"] = fitted.LockRange(ship);
                    result[path + "scanResolution"] = fitted.ScanResolution(ship);
                    result[path + "dampMultiplier"] = definition.Ships[i].DampMultiplier;
                    result[path + "lockDurationSeconds"] = fitted.LockDurationSeconds(ship, definition.Ship(1 - i));
                    result[path + "lockAllowed"] =
                        space.Distance(ship, definition.Ship(1 - i)) <= fitted.LockRange(ship) ? 1 : 0;
                }
            }
            for (var i = 0; i < definition.Drones.Length; i++)
            {
                var drone = definition.Drone(i);
                var hp = defense.Hitpoints(drone, time);
                var path = prefix + "ships/" + definition.Drones[i].Id + "/";
                result[path + "shield"] = hp.Shield;
                result[path + "armor"] = hp.Armor;
                result[path + "hull"] = hp.Hull;
                result[path + "capacitor"] = capacitor.Amount(drone, time);
                result[path + "drone/status"] = (int)drones!.Read(drone).Status;
                result[path + "drone/x"] = space.Read(drone).Position.X;
                result[path + "drone/vx"] = space.Read(drone).Velocity.X;
            }
            for (var i = 0; i < definition.Modules.Length; i++)
            {
                var module = definition.Modules[i];
                var source = module.IsDroneWeapon ? definition.Drone(module.Drone) : definition.Ship(module.Ship);
                var path = prefix + "modules/" + definition.Name(source) + "/"
                    + module.Id + "/";
                var entity = definition.Module(i);
                if (module.IsDroneWeapon)
                {
                    var row = drones!.Read(definition.Drone(module.Drone));
                    result[path + "activations"] = row.Activations;
                    result[path + "readyAtUs"] = row.ReadyAtUs;
                    result[path + "ammo"] = 0;
                }
                else if (module.Kind is ModuleKind.Turret or ModuleKind.Missile)
                {
                    var row = turrets.Read(entity);
                    result[path + "activations"] = row.Activations;
                    result[path + "ammo"] = row.Ammo;
                    result[path + "readyAtUs"] = row.ReadyAtUs;
                    if (scenario.SchemaVersion == 17)
                    {
                        result[path + "active"] = row.Active ? 1 : 0;
                        result[path + "chargeTypeId"] = module.ReloadChargeTypeId;
                        result[path + "reserve"] = row.Reserve;
                        result[path + "reserved"] = row.Reserved;
                        result[path + "reloadDueUs"] = row.ReloadDueUs;
                        result[path + "reloadStartedAtUs"] = row.ReloadDueUs < 0
                            ? -1 : row.ReloadDueUs - module.ReloadDurationUs;
                        result[path + "consumed"] = row.Consumed;
                        result[path + "capacity"] = module.ReloadCapacity;
                        result[path + "reloadDurationUs"] = module.ReloadDurationUs;
                        result[path + "lastShotAtUs"] = row.Activations == 0 ? -1 : row.ReadyAtUs - module.CycleUs;
                    }
                    if (disruption is not null)
                    {
                        result[path + "active"] = row.Active ? 1 : 0;
                        result[path + "retryAtUs"] = row.RetryAtUs;
                        var turret = prefix + "ships/" + definition.Name(source) + "/turrets/" + module.Id + "/";
                        result[turret + "tracking"] = fitted.Tracking(entity);
                        result[turret + "optimal"] = fitted.Optimal(entity);
                        result[turret + "falloff"] = fitted.Falloff(entity);
                    }
                    if (scenario.SchemaVersion == 5)
                    {
                        result[path + "active"] = row.Active ? 1 : 0;
                        for (var t = 0; t < definition.Ships.Length; t++)
                            result[path + "target/" + definition.Ships[t].Id] = row.Active && row.Target == t ? 1 : 0;
                    }
                    if (module.Kind == ModuleKind.Missile)
                        CombatMissileObservations.Project(simulation, entity, module.Missile!, path, result);
                }
                else if (module.Kind == ModuleKind.WarpDisruption)
                {
                    var row = warp!.Read(entity);
                    result[path + "active"] = row.Active ? 1 : 0;
                    result[path + "activations"] = row.Activations;
                    result[path + "readyAtUs"] = row.ReadyAtUs;
                    result[path + "retryAtUs"] = row.RetryAtUs;
                    result[path + "warp/activeEffects"] = row.EffectActive ? 1 : 0;
                    result[path + "warp/expiresAtUs"] = row.ExpiresAtUs;
                    result[path + "warp/strength"] = row.Activations == 0 ? 0 : module.Warp!.Strength;
                }
                else if (module.Kind == ModuleKind.TrackingDisruption)
                    CombatDisruptionObservations.Project(definition, disruption!, entity, path, result);
                else if (module.Kind == ModuleKind.StasisWeb)
                    CombatWebObservations.Project(module, web!.Read(entity), path, result);
                else if (module.Kind == ModuleKind.TargetPainter)
                    CombatPainterObservations.Project(module, painter!.Read(entity), path, result);
                else if (module.Kind == ModuleKind.SensorDamp)
                {
                    var row = damp!.Read(entity);
                    result[path + "activations"] = row.Activations;
                    result[path + "readyAtUs"] = row.ReadyAtUs;
                    result[path + "active"] = row.Active ? 1 : 0;
                    result[path + "retryAtUs"] = row.RetryAtUs;
                    foreach (var channel in new[] { "LockRange", "ScanResolution" })
                    {
                        var key = path + "damp/" + channel + "/";
                        var percent = channel == "LockRange" ? module.Damp!.RangePercent : module.Damp!.ScanPercent;
                        result[key + "sourcePercent"] = percent;
                        result[key + "startedAtUs"] = row.StartedAtUs;
                        result[key + "expiresAtUs"] = row.ExpiresAtUs;
                        result[key + "active"] = row.EffectActive ? 1 : 0;
                        result[key + "percent"] = row.Activations == 0 ? 0 : percent;
                    }
                }
                else if (module.Kind == ModuleKind.Ecm)
                {
                    var row = ecm!.Read(entity);
                    result[path + "activations"] = row.Activations;
                    result[path + "readyAtUs"] = row.ReadyAtUs;
                    result[path + "active"] = row.Active ? 1 : 0;
                    result[path + "retryAtUs"] = row.RetryAtUs;
                    result[path + "ecm/timeUs"] = row.AttemptAtUs;
                    result[path + "ecm/chance"] = row.Chance;
                    result[path + "ecm/sample"] = row.Sample;
                    result[path + "ecm/applied"] = row.Applied ? 1 : 0;
                    result[path + "ecm/jamStrength"] = row.JamStrength;
                    result[path + "ecm/sensorStrength"] = row.SensorStrength;
                    result[path + "ecm/rangeMultiplier"] = row.RangeMultiplier;
                    result[path + "ecm/expiresAtUs"] = row.ExpiresAtUs;
                    result[path + "ecm/active"] = row.EffectActive ? 1 : 0;
                }
                else if (module.Kind == ModuleKind.Neutralizer)
                {
                    var row = neutralizers!.Read(entity);
                    result[path + "activations"] = row.Activations;
                    result[path + "readyAtUs"] = row.ReadyAtUs;
                    result[path + "active"] = row.Active ? 1 : 0;
                    result[path + "retryAtUs"] = row.RetryAtUs;
                    result[path + "energy/timeUs"] = row.ResolvedAtUs;
                    result[path + "energy/requested"] = row.Requested;
                    result[path + "energy/applied"] = row.Applied;
                    result[path + "energy/sourceBefore"] = row.SourceAmount;
                    result[path + "energy/sourceAfter"] = row.SourceAmount;
                    result[path + "energy/targetBefore"] = row.TargetBefore;
                    result[path + "energy/targetAfter"] = row.TargetAfter;
                    result[path + "energy/rangeMultiplier"] = row.RangeMultiplier;
                }
                else if (module.Kind == ModuleKind.Nos)
                {
                    var row = nos!.Read(entity);
                    result[path + "activations"] = row.Activations;
                    result[path + "readyAtUs"] = row.ReadyAtUs;
                    result[path + "active"] = row.Active ? 1 : 0;
                    result[path + "retryAtUs"] = row.RetryAtUs;
                    result[path + "energy/timeUs"] = row.ResolvedAtUs;
                    result[path + "energy/requested"] = row.Requested;
                    result[path + "energy/applied"] = row.Applied;
                    result[path + "energy/sourceBefore"] = row.SourceBefore;
                    result[path + "energy/sourceAfter"] = row.SourceAfter;
                    result[path + "energy/targetBefore"] = row.TargetBefore;
                    result[path + "energy/targetAfter"] = row.TargetAfter;
                    result[path + "energy/rangeMultiplier"] = row.RangeMultiplier;
                    result[path + "energy/conditionSatisfied"] = row.ConditionSatisfied ? 1 : 0;
                }
                else if (module.Kind == ModuleKind.RemoteCapacitor)
                    CombatRemoteCapacitorObservations.Project(definition, fitted, space, module,
                        remoteCapacitor!.Read(entity), path, result);
                else if (module.Kind == ModuleKind.Injection)
                {
                    var row = injection!.Read(entity);
                    result[path + "activations"] = row.Activations;
                    result[path + "readyAtUs"] = row.ReadyAtUs;
                    result[path + "active"] = row.Active ? 1 : 0;
                    result[path + "retryAtUs"] = -1;
                    result[path + "ammo"] = row.Ammo;
                    result[path + "reserve"] = row.Reserve;
                    result[path + "consumed"] = row.Consumed;
                    result[path + "energy/timeUs"] = row.ResolvedAtUs;
                    result[path + "energy/requested"] = row.Requested;
                    result[path + "energy/applied"] = row.Applied;
                    result[path + "energy/sourceBefore"] = row.Before;
                    result[path + "energy/sourceAfter"] = row.After;
                    result[path + "energy/targetBefore"] = row.Before;
                    result[path + "energy/targetAfter"] = row.After;
                }
                else
                {
                    var row = repairs.Read(entity);
                    result[path + "activations"] = row.Activations;
                    result[path + "readyAtUs"] = row.ReadyAtUs;
                    result[path + "pendingDueUs"] = row.PendingDueUs;
                    if (module.Kind == ModuleKind.RemoteRepair)
                    {
                        result[path + "active"] = row.Active ? 1 : 0;
                        result[path + "retryAtUs"] = row.RetryAtUs;
                        result[path + "repair/amount"] = fitted.Attribute(
                            definition.Ship(module.Ship), module.RepairAmountSlot);
                        result[path + "repair/cycleUs"] = module.CycleUs;
                        result[path + "repair/capacitorCost"] = module.CapacitorCost;
                        result[path + "repair/range"] = module.Range;
                        result[path + "repair/falloff"] = module.Falloff;
                    }
                }
            }
        }
        return result;
    }
}
