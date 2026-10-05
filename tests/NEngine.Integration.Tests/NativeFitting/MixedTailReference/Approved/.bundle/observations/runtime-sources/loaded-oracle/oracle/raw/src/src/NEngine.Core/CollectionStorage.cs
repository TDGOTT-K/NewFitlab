using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record CollectionStorageExperiment(string Policy,IReadOnlyDictionary<string,string> Holds,IReadOnlyDictionary<string,string> ModuleRoutes,IReadOnlyDictionary<string,string> DroneRoutes);
public sealed record CollectionResourceHold(string Id,string Kind,DogmaTrace Capacity);
public sealed record CollectionResourceHoldView(string OwnerId,string HoldId,string Kind,decimal CapacityCubicMeters,decimal UsedVolumeCubicMeters,decimal FreeVolumeCubicMeters,IReadOnlyList<CollectionStack> Items)
{
    public string Policy {get;init;}=CollectionStorage.Policy;
    public string NativeSelectionState=>"unknown";
    public string NativeItemAdmissionState=>"unknown";
    public int CapacityAttributeId=>CollectionStorage.Attribute(Kind);
    public string ItemAdmissionPolicy=>Policy==CollectionStorage.GasPolicy?"explicit_category25_ore_ice_and_group711_gas_subset":"explicit_category25_ore_ice_subset";
}
/// <summary>Fixed per-consumer destinations. Dedicated inventory never occupies ordinary cargo.</summary>
public static class CollectionStorage
{
    public const string GasPolicy="native-resource-hold-capacity-explicit-ore-ice-gas-routes-no-fallback-v1";
    public static bool Supports(string policy)=>policy is Policy or GasPolicy;
    public const string Policy="native-resource-hold-capacity-explicit-ore-ice-routes-no-fallback-v1";
    public static int Attribute(string kind)=>kind switch{"general_mining"=>1556,"ice"=>3136,"gas"=>1557,_=>throw new EngineException("COLLECTION_STORAGE_KIND","Native general mining, ice or gas storage required.")};
    public static string? ModuleDestination(WorldState world,string owner,string module)=>world.CollectionHolds[owner].ModuleRoutes.GetValueOrDefault(module);
    public static string? DroneDestination(WorldState world,ShipState drone)=>world.CollectionHolds[drone.Drone!.Settings.OwnerId].DroneRoutes.GetValueOrDefault(drone.Id);
    public static bool Accepts(WorldState world,string owner,string? hold,int type){
        if(hold is null)return true;
        var item=world.CollectionEnvironment!.Items[type];var kind=world.CollectionHolds[owner].ResourceHolds[hold].Kind;
        return item.CategoryId==25&&(kind=="general_mining"||kind=="ice"&&item.GroupId==465)||world.CollectionHolds[owner].ResourcePolicy==GasPolicy&&item.CategoryId==2&&item.GroupId==711&&kind is "general_mining" or "gas";
    }
    public static Dictionary<int,long>? Inventory(WorldState world,string owner,string? hold,bool create=false){
        if(hold is null){if(!world.CollectedCargo.TryGetValue(owner,out var ordinary)&&create)world.CollectedCargo[owner]=ordinary=[];return ordinary;}
        if(!world.CollectionResourceCargo.TryGetValue(owner,out var holds)){if(!create)return null;world.CollectionResourceCargo[owner]=holds=[];}
        if(!holds.TryGetValue(hold,out var inventory)&&create)holds[hold]=inventory=[];
        return inventory;
    }
    public static CollectionResourceHoldView Inspect(WorldState world,ShipState ship,string hold){
        var definition=world.CollectionHolds[ship.Id].ResourceHolds[hold];var attribute=Attribute(definition.Kind);
        var live=new DogmaEvaluator(NativeModeRuntime.Graph(world,ship,world.FittingGraphs[ship.Id])).Evaluate("ship",attribute);
        if(live.UnitId!=9||live.Value!=definition.Capacity.Value)throw new EngineException("COLLECTION_STORAGE_CAPACITY_TRANSITION","Dynamic specialized hold capacity needs an overflow policy.");
        var inventory=Inventory(world,ship.Id,hold);var used=inventory?.Sum(p=>CollectionSites.Volume(p.Value,world.CollectionEnvironment!.Items[p.Key].UnitVolumeCubicMeters))??0;
        var capacity=(decimal)definition.Capacity.Value;
        return new(ship.Id,hold,definition.Kind,capacity,used,Math.Max(0,capacity-used),inventory?.OrderBy(p=>p.Key).Select(p=>new CollectionStack(p.Key,p.Value)).ToArray()??[]){Policy=world.CollectionHolds[ship.Id].ResourcePolicy};
    }
    public static decimal Free(WorldState world,ShipState ship,string? hold)=>hold is null?CollectionCargo.Inspect(world,ship).FreeVolumeCubicMeters:Inspect(world,ship,hold).FreeVolumeCubicMeters;
    public static void Validate(WorldState world){
        if(world.CollectionResourceCargo is null)throw new EngineException("COLLECTION_STORAGE_INVENTORY","Resource hold inventory container required.");
        foreach(var (owner,hold) in world.CollectionHolds){
            if(!Supports(hold.ResourcePolicy)||hold.ResourceHolds is null||hold.ModuleRoutes is null||hold.DroneRoutes is null||hold.ResourceHolds.Count>16||hold.ResourceHolds.Values.Select(h=>h.Kind).Distinct().Count()!=hold.ResourceHolds.Count)
                throw new EngineException("COLLECTION_STORAGE_BINDING","Bounded distinct physical hold kinds and complete route containers required.");
            var ship=world.Ships.Single(s=>s.Id==owner);var graph=world.FittingGraphs[owner].Snapshot.Graph;var node=graph.Items.Single(n=>n.Id=="ship");
            foreach(var (id,h) in hold.ResourceHolds){
                if(h.Kind=="gas"&&hold.ResourcePolicy!=GasPolicy)throw new EngineException("COLLECTION_STORAGE_POLICY","Gas holds require the explicit gas storage policy.");
                var attr=Attribute(h.Kind);var trace=new DogmaEvaluator(graph).Evaluate("ship",attr);
                if(id!=h.Id||string.IsNullOrWhiteSpace(id)||id.Length>128||!node.Attributes.ContainsKey(attr)||trace.UnitId!=9||trace.Origin=="declared_dogma_default"||!double.IsFinite(trace.Value)||trace.Value is <=0 or >1e9||Wire.Hash(trace)!=Wire.Hash(h.Capacity))
                    throw new EngineException("COLLECTION_STORAGE_BINDING","Explicit native positive source capacity and identity required.");
                var view=Inspect(world,ship,id);if(view.UsedVolumeCubicMeters>view.CapacityCubicMeters)throw new EngineException("COLLECTION_STORAGE_OVERFLOW","Specialized hold overflow.");
            }
            foreach(var (module,destination) in hold.ModuleRoutes)
                if(!hold.ResourceHolds.ContainsKey(destination)||world.MiningModules.GetValueOrDefault(owner)?.Any(m=>m.ModuleId==module)!=true)throw new EngineException("COLLECTION_STORAGE_ROUTE","Registered module and physical hold required.");
            foreach(var (drone,destination) in hold.DroneRoutes)
                if(!hold.ResourceHolds.ContainsKey(destination)||world.Ships.SingleOrDefault(s=>s.Id==drone)?.Drone?.Settings.OwnerId!=owner||world.NativeDrones.GetValueOrDefault(drone)?.Body.CollectionDrone is null)throw new EngineException("COLLECTION_STORAGE_ROUTE","Owned registered collector and physical hold required.");
        }
        foreach(var (owner,holds) in world.CollectionResourceCargo){
            if(holds is null||!world.CollectionHolds.TryGetValue(owner,out var definition))throw new EngineException("COLLECTION_STORAGE_INVENTORY","Known owner required.");
            foreach(var (id,inventory) in holds){
                if(!definition.ResourceHolds.ContainsKey(id)||inventory is null||inventory.Any(p=>p.Value<0||world.CollectionEnvironment?.Items.ContainsKey(p.Key)!=true||!Accepts(world,owner,id,p.Key)))throw new EngineException("COLLECTION_STORAGE_INVENTORY","Inventory violates resource hold definition.");
            }
        }
    }
    public static IReadOnlyList<CollectionResourceHoldView> Observe(WorldState world,string team)=>world.CollectionHolds.OrderBy(p=>p.Key,StringComparer.Ordinal)
        .Where(p=>world.Ships.Single(s=>s.Id==p.Key).Team==team).SelectMany(p=>p.Value.ResourceHolds.Keys.Order(StringComparer.Ordinal).Select(id=>Inspect(world,world.Ships.Single(s=>s.Id==p.Key),id))).ToArray();
}
