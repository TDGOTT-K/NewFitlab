using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record CollectionHold(DogmaTrace Capacity,IReadOnlyDictionary<int,decimal> FuelUnitVolumes,IReadOnlyDictionary<string,decimal> PrivateAmmoUnitVolumes)
{
    public string Policy {get;init;}=CollectionCargo.Policy;
    public string ResourcePolicy {get;init;}=CollectionStorage.Policy;
    public Dictionary<string,CollectionResourceHold> ResourceHolds {get;init;}=[];
    public Dictionary<string,string> ModuleRoutes {get;init;}=[];
    public Dictionary<string,string> DroneRoutes {get;init;}=[];
}
public sealed record CollectionCargoTransfer(long Sequence,long TimeUs,string Phase,string SourceId,string? DestinationId,IReadOnlyList<CollectionStack> Items,decimal VolumeCubicMeters,string Reason){ public string? ResourceHoldId {get;init;} }
public sealed record CollectionHoldView(string OwnerId,decimal CapacityCubicMeters,decimal OtherCargoAndReservationsCubicMeters,decimal CollectedVolumeCubicMeters,decimal FreeVolumeCubicMeters,IReadOnlyList<CollectionStack> CollectedItems)
{
    public string Policy=>CollectionCargo.Policy;
    public string HoldKind=>"ordinary_cargo";
}
public static class CollectionCargo
{
    public const string Policy="native-ordinary-cargo-docked-partial-delivery-destruction-loss-experiment-v1";
    public static decimal CollectedVolume(WorldState world,string id)=>world.CollectedCargo.GetValueOrDefault(id)?.Sum(p=>CollectionSites.Volume(p.Value,world.CollectionEnvironment!.Items[p.Key].UnitVolumeCubicMeters))??0;
    public static decimal ExtraVolume(WorldState world,ShipState ship){
        if(BattleFuelAccounts.Shared(world,ship.Id))return CollectedVolume(world,ship.Id)+BattleFuelAccounts.OrdinaryFuelVolume(world,ship.Id)+BattleFuelAccounts.PrivateAmmoVolume(world,ship);
        if(!world.CollectionHolds.TryGetValue(ship.Id,out var hold))return 0;
        var fuel=(world.ModeResourceAccounts.GetValueOrDefault(ship.Id)?.Fuel??[]).Sum(p=>p.Value*hold.FuelUnitVolumes[p.Key]);
        var privateAmmo=ship.Abilities.Where(a=>a.ReloadSettings is not null&&a.ReloadSettings.CargoKey is null).Sum(a=>((decimal)a.Reload.Reserve+a.Reload.Reserved)*hold.PrivateAmmoUnitVolumes[a.Id]);
        return CollectedVolume(world,ship.Id)+fuel+privateAmmo;
    }
    public static CollectionHoldView Inspect(WorldState world,ShipState ship){
        var hold=world.CollectionHolds[ship.Id];var binding=world.FittingGraphs[ship.Id];
        var live=new DogmaEvaluator(NativeModeRuntime.Graph(world,ship,binding)).Evaluate("ship",38);
        if(live.UnitId!=9||live.Value!=hold.Capacity.Value)throw new EngineException("COLLECTION_CARGO_CAPACITY_TRANSITION","Changing collection hold capacity requires a separate overflow policy.");
        var collected=CollectedVolume(world,ship.Id);var extra=ExtraVolume(world,ship);
        var other=ChargeSwitching.RequiredCargoVolume(world,ship)+(ship.CrystalLedger is {} ledger?CrystalExchangeSchedule.RequiredCargoVolume(ledger.Schedule):0)+extra-collected;
        var capacity=(decimal)hold.Capacity.Value;
        return new(ship.Id,capacity,other,collected,Math.Max(0,capacity-other-collected),world.CollectedCargo.GetValueOrDefault(ship.Id)?.OrderBy(p=>p.Key).Select(p=>new CollectionStack(p.Key,p.Value)).ToArray()??[]);
    }
    public static string DeliveryState(WorldState world,ShipState drone){
        var owner=world.Ships.Single(s=>s.Id==drone.Drone!.Settings.OwnerId);
        if(drone.Destroyed)return "PAYLOAD_LOST";
        if(owner.Destroyed)return "CARRIER_DESTROYED";
        if(!world.CollectionHolds.ContainsKey(owner.Id))return "DELIVERY_UNSUPPORTED";
        if(CollectionRuntime.Used(world,drone.Id)==0)return "EMPTY";
        if(drone.Drone!.Status!="in_bay")return "NOT_DOCKED";
        if(!DroneSystem.InSpace(owner))return "CARRIER_NOT_IN_SPACE";
        var destination=CollectionStorage.DroneDestination(world,drone);var free=CollectionStorage.Free(world,owner,destination);
        if(!world.CollectionPayloads[drone.Id].Any(p=>p.Value>0&&CollectionStorage.Accepts(world,owner.Id,destination,p.Key)))return "COLLECTION_STORAGE_ITEM_NOT_ALLOWED";
        return world.CollectionPayloads[drone.Id].Any(p=>p.Value>0&&CollectionStorage.Accepts(world,owner.Id,destination,p.Key)&&world.CollectionEnvironment!.Items[p.Key].UnitVolumeCubicMeters<=free)?"READY":"HOLD_FULL";
    }
    public static void ValidateDefinitions(WorldState world){
        foreach(var (id,hold) in world.CollectionHolds){
            if(!world.FittingGraphs.TryGetValue(id,out var binding)||hold.Policy!=Policy||hold.Capacity is null||hold.FuelUnitVolumes is null||hold.PrivateAmmoUnitVolumes is null)throw new EngineException("COLLECTION_CARGO_BINDING","Native ordinary hold and source volume registries required.");
            var ship=world.Ships.Single(s=>s.Id==id);var trace=new DogmaEvaluator(binding.Snapshot.Graph).Evaluate("ship",38);
            if(trace.UnitId!=9||trace.Origin=="declared_dogma_default"||!double.IsFinite(trace.Value)||trace.Value is <0 or >1e9||Wire.Hash(trace)!=Wire.Hash(hold.Capacity)
                ||!(world.ModeResourceAccounts.GetValueOrDefault(id)?.Fuel??[]).Keys.Order().SequenceEqual(hold.FuelUnitVolumes.Keys.Order())
                ||!ship.Abilities.Where(a=>a.ReloadSettings is not null&&a.ReloadSettings.CargoKey is null).Select(a=>a.Id).Order(StringComparer.Ordinal).SequenceEqual(hold.PrivateAmmoUnitVolumes.Keys.Order(StringComparer.Ordinal))
                ||hold.FuelUnitVolumes.Values.Concat(hold.PrivateAmmoUnitVolumes.Values).Any(v=>v is <=0 or >1_000_000_000))throw new EngineException("COLLECTION_CARGO_BINDING","Hold capacity or inventory source binding differs.");
            var view=Inspect(world,ship);if(view.OtherCargoAndReservationsCubicMeters+view.CollectedVolumeCubicMeters>view.CapacityCubicMeters)throw new EngineException("COLLECTION_CARGO_OVERFLOW","Combined ammunition, crystals, fuel and collected cargo exceed ordinary hold capacity.");
        }
    }
    public static IReadOnlyList<CollectionHoldView> Observe(WorldState world,string team)=>world.CollectionHolds.Keys.Order(StringComparer.Ordinal).Select(id=>world.Ships.Single(s=>s.Id==id)).Where(s=>s.Team==team).Select(s=>Inspect(world,s)).ToArray();
}
