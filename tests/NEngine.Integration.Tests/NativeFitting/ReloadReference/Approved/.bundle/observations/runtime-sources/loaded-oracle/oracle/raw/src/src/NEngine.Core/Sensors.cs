namespace NEngine.Core;

/// <summary>Explicit experiment visibility, independent of lock range and EVE detection claims.</summary>
public sealed record SensorPolicy(string Mode="full-space-experiment",double? RangeMeters=null)
{
    public string RuleVersion { get; init; }=SensorSystem.RuleVersion;
}
public sealed record BombContact(string Id,string? SourceId,string Team,Vec3 Position,Vec3 Direction,double Speed,double Hitpoints,long DetonateAtUs);

public static class SensorSystem
{
    public const string RuleVersion="team-sensors-experiment-v1";
    public static void Validate(SensorPolicy policy){
        if(policy is null||policy.RuleVersion!=RuleVersion||policy.Mode is not ("full-space-experiment" or "team-range-experiment")
            ||policy.Mode=="full-space-experiment"&&policy.RangeMeters is not null
            ||policy.Mode=="team-range-experiment"&&(policy.RangeMeters is not double range||!double.IsFinite(range)||range<0||range>1e9))
            throw new EngineException("SENSOR_POLICY","Declare full-space sensors or a finite 0..1e9 meter team range; no EVE sensor model is inferred.");
    }
    public static bool Emitter(WorldState world,ShipState ship){
        if(ship.Observatory is not null)return false;
        if(!DroneSystem.InSpace(ship))return false;
        if(ship.Drone is {} drone){
            var owner=world.Ships.Single(s=>s.Id==drone.Settings.OwnerId);
            return drone.Status!="abandoned"&&DroneSystem.InSpace(owner)&&(owner.Position-ship.Position).Length()<=owner.DroneBay!.ControlRangeMeters;
        }
        if(ship.Fighter is {} fighter){
            var owner=world.Ships.Single(s=>s.Id==fighter.Settings.OwnerId);
            return fighter.Status!="abandoned"&&DroneSystem.InSpace(owner)&&(owner.Position-ship.Position).Length()<=owner.FighterBay!.ControlRangeMeters;
        }
        return true;
    }
    public static bool Detects(WorldState world,string team,Vec3 position)=>world.Sensors.Mode=="full-space-experiment"
        ||world.Ships.Any(s=>s.Team==team&&Emitter(world,s)&&(s.Position-position).Length()<=world.Sensors.RangeMeters!.Value);
    public static bool Visible(WorldState world,string team,ShipState target)=>target.Team==team
        ||target.SpatialPresence=="local"&&NativeObservatories.Present(target)&&!NativeJumpCloaking.Protected(target,world.TimeUs)&&!NativeCloaking.Hidden(target)&&!DroneSystem.HiddenInBay(target)
            &&(target.Observatory is not null||Detects(world,team,target.Position));
    public static Observation Observe(WorldState world,string team){
        var ships=world.Ships.ToDictionary(s=>s.Id,StringComparer.Ordinal);
        var known=world.Ships.Where(s=>Visible(world,team,s)).Select(s=>s.Id).ToHashSet(StringComparer.Ordinal);
        var owned=world.Ships.Where(s=>s.Team==team).Select(s=>Wire.Clone((s.Fighter is {} f?s with{Fighter=f with{Settings=f.Settings with{TackleReceiver=null}}}:s) with{CrystalLedger=null})).ToArray();
        // Own effective values are observable; exact geometry of a hidden contributor is not.
        foreach(var s in owned)
            if(s.Capabilities is {} view)s.Capabilities=view with{Contributions=view.Contributions.Select(c=>known.Contains(c.SourceId)?c:c with{RangeApplication=null}).ToArray()};
        string? Known(string id)=>known.Contains(id)?id:null;
        var detectedBombs=world.Bombs.Where(b=>b.Status=="inFlight"&&Detects(world,team,b.Position)).Select(b=>b.Id).ToHashSet(StringComparer.Ordinal);
        return new(world.TimeUs,world.Revision,team,owned,
            world.Ships.Where(s=>s.Team!=team&&known.Contains(s.Id)).Select(s=>new Contact(s.Id,s.Team,s.Position,s.Velocity,s.Hitpoints,s.Destroyed,s.EntityKind)).ToArray(),
            world.Repairs.Where(r=>r.Status=="pending"&&ships[r.SourceId].Team==team).Select(Wire.Clone).ToArray(),
            world.Bombs.Where(b=>b.Status=="inFlight"&&Detects(world,team,b.Position)).OrderBy(b=>b.Id,StringComparer.Ordinal)
                .Select(b=>new BombContact(b.Id,Known(b.SourceId),ships[b.SourceId].Team,b.Position,b.Direction,b.Speed,b.Hitpoints,b.DetonateAtUs)).ToArray()){
            NativeBurstProjectors=NativeBurstProjector.Observe(world,team),BreacherAttachments=NativeBreacherPod.Observe(world,team).ToArray(),
            CarriedEntityWarpPolicy=world.CarriedEntityWarpPolicy,
            WarpCarrierTransits=world.SpatialTrips.Where(t=>t.Status=="inTransit"&&t.CarrierTransit is not null&&ships[t.Plan.ShipId].Team==team)
                .ToDictionary(t=>t.Plan.Id,t=>Wire.Clone(t.CarrierTransit!),StringComparer.Ordinal),
            SharedFuel=ScriptSharedFuelViews.Observe(world,team),
            TransportDoomsdays=ScriptTransportDoomsdayViews.Observe(world,team),TransportWarpGates=ScriptTransportDoomsdayViews.ObserveGates(world,team),
            BeamDoomsdays=NEngine.Core.BeamDoomsdays.Observe(world,team),Doomsdays=NEngine.Core.Doomsdays.Observe(world,team),NaniteRepairs=NaniteRepairSystem.Observe(world,team),StasisProbeLaunchers=StasisProbes.Observe(world,team),WarpProbeLaunchers=WarpProbes.Observe(world,team),ProbeLaunchers=ProbeRuntime.Observe(world,team),Hacking=NEngine.Core.Hacking.Observe(world,team),DirectionalScans=DirectionalScanning.Observe(world,team),MiningSurveys=MiningSurvey.Observe(world,team),CollectionSites=CollectionSites.Observe(world,team),Collectors=CollectionRuntime.Observe(world,team),MiningModules=MiningModules.Observe(world,team),SalvageModules=SalvageModules.Observe(world,team),CollectionResourceHolds=CollectionStorage.Observe(world,team),CollectionHolds=CollectionCargo.Observe(world,team),CollectionTransfers=world.CollectionTransfers.Where(t=>ships[t.SourceId].Team==team).TakeLast(128).Select(Wire.Clone).ToArray(),CycleModes=ScriptCycleModes.Observe(world,team),
            OmittedCollectionTransfers=Math.Max(0,world.CollectionTransfers.Count(t=>ships[t.SourceId].Team==team)-128),
            LifecycleFeedback=ScriptLifecycles.Observe(world,team),Feedback=ScriptFeedback.Observe(world,team),ExecutionFeedback=ScriptExecutions.Observe(world,team),CrystalInventories=CrystalSwitching.Observe(world,team),
            RemoteRepairEnvironment=world.RemoteRepairEnvironment is {} repairEnvironment?repairEnvironment with{}:null,
            VisibleInterdictionEmitters=InterdictionEmitters.Observe(world,team),
            VisibleInterdictionFields=world.InterdictionFields.Where(f=>f.Status=="active"&&Detects(world,team,f.Plan.Center)).Select(f=>Wire.Clone(f.Plan)).ToArray(),
            ShipJumps=world.ShipJumps.Where(j=>ships[j.SourceId].Team==team).Select(j=>Wire.Clone(j with{GroupResult=GroupMicroJump.Observe(j.GroupResult,known,world.Bombs.Where(b=>b.Status=="inFlight"&&Detects(world,team,b.Position)).Select(b=>b.Id).ToHashSet(StringComparer.Ordinal),world.ProbeEntities.Where(p=>p.Life.ReturnedAtUs is null&&ships[p.OwnerId].Team==team).Select(p=>p.Life.Id).ToHashSet(StringComparer.Ordinal),world.WarpProbes.Where(p=>WarpProbes.AliveAt(p,world.TimeUs,world.EventSequence+1)&&ships[p.OwnerId].Team==team).Select(p=>p.Id).ToHashSet(StringComparer.Ordinal),world.StasisProbes.Where(p=>StasisProbes.AliveAt(p,world.TimeUs,world.EventSequence+1)&&ships[p.OwnerId].Team==team).Select(p=>p.Id).ToHashSet(StringComparer.Ordinal))})).ToArray(),
            FighterJumps=world.FighterJumps.Where(j=>ships[j.SquadronId].Team==team).Select(Wire.Clone).ToArray(),WarpPreparation=WarpEntry.Observe(world,team),WarpInterceptionPolicy=world.WarpEntry?.InterceptionPolicy,WarpDestinations=world.WarpEntry?.Destinations.Select(Wire.Clone).ToArray()??[],LocalWarpDestinations=world.WarpEntry?.LocalDestinations.Select(Wire.Clone).ToArray()??[],
            Sensors=world.Sensors with{},WeaponHeat=WeaponOverload.View(world,team),WarpTransits=WarpTravel.Observe(world,team),WarpRequests=world.WarpRequests.Where(r=>ships[r.ShipId].Team==team).Select(Wire.Clone).ToArray(),
            Missiles=ProjectileObservation.Describe(world).Where(m=>Detects(world,team,m.Position))
                .Select(m=>m with{SourceId=Known(m.SourceId!),TargetId=m.TargetKind=="bomb"?detectedBombs.Contains(m.TargetId!)?m.TargetId:null:Known(m.TargetId!)}).ToArray(),
            RandomContext=StrategyRandom.Context(world.Seed,team,world.TimeUs),ChargeOptions=ChargeSwitching.Options(world,team),ScriptOptions=ScriptSwitching.Options(world,team),
            PendingScriptChanges=world.ScriptChanges.Where(c=>c.Status=="pending"&&ships[c.ShipId].Team==team).Select(Wire.Clone).ToArray(),
            PendingChargeChanges=world.ChargeChanges.Where(c=>c.Status=="pending"&&ships[c.ShipId].Team==team).Select(Wire.Clone).ToArray()};
    }
    public static void Validate(WorldState world,WorldState initial){
        Validate(world.Sensors);
        if(world.Sensors!=initial.Sensors)throw new EngineException("CHECKPOINT_SENSORS","Saved sensor policy differs from the scenario.");
        foreach(var ship in world.Ships){
            if(ship.Locks.Keys.Any(id=>world.Ships.FirstOrDefault(s=>s.Id==id) is {} target&&!Visible(world,ship.Team,target))
                ||ship.Navigation is {Status:"active"} nav&&world.Ships.FirstOrDefault(s=>s.Id==nav.Request.TargetId) is {} targetShip&&!Visible(world,ship.Team,targetShip))
                throw new EngineException("CHECKPOINT_SENSORS","Active lock or guidance cannot track an undetected target.");
        }
    }
}
