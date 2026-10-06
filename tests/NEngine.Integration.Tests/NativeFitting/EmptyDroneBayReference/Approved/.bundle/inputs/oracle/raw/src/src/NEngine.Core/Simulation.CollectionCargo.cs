namespace NEngine.Core;

public sealed partial class Simulation
{
    private void RecordCollectionCargoTransfer(string phase,string source,string? target,List<CollectionStack> items,string reason,string? resourceHold=null){
        var volume=items.Sum(p=>CollectionSites.Volume(p.Units,World.CollectionEnvironment!.Items[p.TypeId].UnitVolumeCubicMeters));
        var record=new CollectionCargoTransfer(World.EventSequence+1,World.TimeUs,phase,source,target,items,volume,reason){ResourceHoldId=resourceHold};
        World.CollectionTransfers.Add(record);var e=Emit(CombatEventKind.CollectionCargoTransferred,source,target,reason:reason);
        Events[^1]=e with{CollectionCargo=record};
    }
    private void ResolveCollectionCargo(){
        foreach(var drone in World.Ships.Where(s=>World.NativeDrones.GetValueOrDefault(s.Id)?.Body.CollectionDrone is not null).OrderBy(s=>s.Id,StringComparer.Ordinal)){
            if(!World.CollectionPayloads.TryGetValue(drone.Id,out var payload)||payload.Count==0)continue;
            if(drone.Destroyed){var lost=payload.OrderBy(p=>p.Key).Select(p=>new CollectionStack(p.Key,p.Value)).ToList();payload.Clear();RecordCollectionCargoTransfer("lost",drone.Id,null,lost,"DRONE_DESTROYED_NO_LOOT_EXPERIMENT");continue;}
            if(CollectionCargo.DeliveryState(World,drone)!="READY")continue;
            var owner=World.Ships.Single(s=>s.Id==drone.Drone!.Settings.OwnerId);var destination=CollectionStorage.DroneDestination(World,drone);var free=CollectionStorage.Free(World,owner,destination);var moved=new List<CollectionStack>();
            foreach(var (type,units) in payload.OrderBy(p=>p.Key).ToArray()){
                if(!CollectionStorage.Accepts(World,owner.Id,destination,type))continue;
                var unit=World.CollectionEnvironment!.Items[type].UnitVolumeCubicMeters;var count=(long)Math.Min(units,decimal.Floor(free/unit));if(count==0)continue;
                var cargo=CollectionStorage.Inventory(World,owner.Id,destination,true)!;
                // Both sides change in this engine transaction; no actor or UI callback intervenes.
                cargo[type]=checked(cargo.GetValueOrDefault(type)+count);payload[type]-=count;if(payload[type]==0)payload.Remove(type);
                free-=count*unit;moved.Add(new(type,count));
            }
            if(moved.Count>0)RecordCollectionCargoTransfer("delivered",drone.Id,owner.Id,moved,destination is null?"DOCKED_TO_ORDINARY_HOLD":"DOCKED_TO_RESOURCE_HOLD",destination);
        }
        foreach(var ship in World.Ships.Where(s=>s.Destroyed&&World.CollectionResourceCargo.ContainsKey(s.Id)).OrderBy(s=>s.Id,StringComparer.Ordinal))
        foreach(var (id,cargo) in World.CollectionResourceCargo[ship.Id].OrderBy(p=>p.Key,StringComparer.Ordinal)){
            if(cargo.Count==0)continue;var lost=cargo.OrderBy(p=>p.Key).Select(p=>new CollectionStack(p.Key,p.Value)).ToList();cargo.Clear();RecordCollectionCargoTransfer("lost",ship.Id,null,lost,"CARRIER_DESTROYED_NO_LOOT_EXPERIMENT",id);
        }
        foreach(var ship in World.Ships.Where(s=>s.Destroyed&&World.CollectedCargo.ContainsKey(s.Id)).OrderBy(s=>s.Id,StringComparer.Ordinal)){
            var cargo=World.CollectedCargo[ship.Id];if(cargo.Count==0)continue;var lost=cargo.OrderBy(p=>p.Key).Select(p=>new CollectionStack(p.Key,p.Value)).ToList();cargo.Clear();RecordCollectionCargoTransfer("lost",ship.Id,null,lost,"CARRIER_DESTROYED_NO_LOOT_EXPERIMENT");
        }
    }
}
