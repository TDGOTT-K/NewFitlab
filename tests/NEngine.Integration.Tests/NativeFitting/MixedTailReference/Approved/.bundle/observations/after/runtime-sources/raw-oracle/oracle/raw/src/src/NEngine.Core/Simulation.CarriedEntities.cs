namespace NEngine.Core;

public sealed partial class Simulation
{
    private void DepartCarriedEntities(ShipState carrier,SpatialTripState trip){
        if(trip.CarrierTransit is not {} snapshot)return;
        foreach(var id in snapshot.CarriedEntityIds)CarriedEntities.Move(World.Ships.Single(s=>s.Id==id),carrier,World.TimeUs,true);
        foreach(var id in snapshot.AbandonedEntityIds){
            var unit=World.Ships.Single(s=>s.Id==id);
            ClearNavigation(unit,"CARRIER_DEPARTED");
            foreach(var target in unit.Locks.Keys.Order(StringComparer.Ordinal).ToArray())ReleaseLock(unit,target,"CARRIER_DEPARTED");
            foreach(var ability in unit.Abilities){ability.Active=false;ability.Retry=null;ResetSpool(unit,ability,"CARRIER_DEPARTED");}
            if(unit.Drone is not null){
                StopDroneTask(unit,"CARRIER_DEPARTED");
                var change=DroneSystem.CarrierDeparted(unit,World.TimeUs);
                Emit(CombatEventKind.DroneStateChanged,carrier.Id,unit.Id,reason:change.Reason,drone:change);
            }else{
                var change=FighterSystem.CarrierDeparted(unit,World.TimeUs);
                Emit(CombatEventKind.FighterStateChanged,carrier.Id,unit.Id,reason:change.Reason,fighter:change);
            }
        }
    }
    private void EndCarriedTransit(ShipState carrier,SpatialTripState trip){
        if(trip.CarrierTransit is not {} snapshot)return;
        foreach(var id in snapshot.CarriedEntityIds)CarriedEntities.Move(World.Ships.Single(s=>s.Id==id),carrier,World.TimeUs,false);
    }
}
