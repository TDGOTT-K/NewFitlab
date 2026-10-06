using System.Text.Json;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record CollectionStack(int TypeId,long Units);
public sealed record CollectionSiteRequest(string Id,string Kind,Vec3 Position,IReadOnlyList<CollectionStack> Contents,double? SalvageAccessDifficulty=null);
public sealed record CollectionEnvironmentRequest(string Policy,IReadOnlyList<CollectionSiteRequest> Sites);
public sealed record CollectionItemSource(int TypeId,int GroupId,int CategoryId,decimal UnitVolumeCubicMeters,JsonElement Type,JsonElement Group);
public sealed record CollectionEnvironment(EveDataBinding Source,CollectionEnvironmentRequest Request,IReadOnlyDictionary<int,CollectionItemSource> Items)
{
    public string RuleVersion {get;init;}=CollectionSites.RuleVersion;
    public bool CollectionOperationsSupported=>true;
    public string OperationScope=>"explicit_native_mining_and_salvage_experiments";
}
public sealed record CollectionSiteState(CollectionSiteRequest Definition,Dictionary<int,long> Remaining){ public bool Salvaged {get;set;} }
public sealed record CollectionSiteView(string Id,string Kind,Vec3 Position,string InventoryKnowledge,int? ResourceTypeId,long? RemainingUnits,decimal? RemainingVolumeCubicMeters)
{
    public string EntityKind=>"collectionSite";
    public bool CollectCommandSupported {get;init;}
    public bool? Salvaged {get;init;}
}

/// <summary>Finite native-item sites, separate from ships and scoped by existing team sensors.</summary>
public static class CollectionSites
{
    public const string RuleVersion="finite-collection-sites-v1";
    public const string Policy="authored-finite-collection-sites-hidden-wreck-contents-v1";
    public const long MaximumUnits=1_000_000_000_000;
    public static void ValidateDefinition(CollectionEnvironment e,IEnumerable<string> shipIds){
        if(e is null||e.RuleVersion!=RuleVersion||e.Source is null||e.Source.BuildNumber!=3503375||e.Request is null||e.Request.Policy!=Policy||e.Request.Sites is null||e.Request.Sites.Count is <1 or >4096||e.Items is null||e.Items.Count>4096)
            throw new EngineException("COLLECTION_ENVIRONMENT","Pinned source, explicit finite-site policy and bounded sites/items required.");
        var ids=shipIds.ToHashSet(StringComparer.Ordinal);
        foreach(var s in e.Request.Sites){
            if(s is null||string.IsNullOrWhiteSpace(s.Id)||s.Id.Length>128||!ids.Add(s.Id)||s.Kind is not("ore" or "ice" or "gas" or "wreck")||s.Contents is null||s.Contents.Count>64||s.Contents.Any(x=>x is null)||s.Contents.Select(x=>x.TypeId).Distinct().Count()!=s.Contents.Count)
                throw new EngineException("COLLECTION_SITE_IDENTITY","Unique bounded non-ship identity, supported kind and unique finite item stacks required.");
            if(s.Position is null)throw new EngineException("COLLECTION_SITE_POSITION","Finite position required.");
            WorldFactory.CheckVector(s.Position);
            if(s.Kind=="wreck"?(s.SalvageAccessDifficulty is not double difficulty||!double.IsFinite(difficulty)||difficulty is <-100 or >100):s.SalvageAccessDifficulty is not null||s.Contents.Count!=1)
                throw new EngineException("COLLECTION_SITE_KIND","Wrecks need explicit bounded authored difficulty; resources need exactly one typed stack and no salvage difficulty.");
            foreach(var stack in s.Contents){
                if(stack.Units is <0 or >MaximumUnits||!e.Items.TryGetValue(stack.TypeId,out var item)||item.TypeId!=stack.TypeId||item.UnitVolumeCubicMeters is <=0 or >1_000_000_000)
                    throw new EngineException("COLLECTION_INVENTORY","Finite nonnegative whole units and positive native unit volume required.");
                if(s.Kind=="ore"&&(item.CategoryId!=25||item.GroupId==465)||s.Kind=="ice"&&(item.CategoryId!=25||item.GroupId!=465)||s.Kind=="gas"&&(item.CategoryId!=2||item.GroupId!=711)||s.Kind=="wreck"&&item.GroupId!=754)
                    throw new EngineException("COLLECTION_RESOURCE_KIND","Resource item or salvage material does not match the site kind.");
                _=Volume(stack.Units,item.UnitVolumeCubicMeters);
            }
        }
        if(!e.Request.Sites.SelectMany(s=>s.Contents).Select(s=>s.TypeId).Distinct().Order().SequenceEqual(e.Items.Keys.Order()))throw new EngineException("COLLECTION_ITEM_REGISTRY","Item registry must exactly cover retained site stacks.");
        foreach(var (id,item) in e.Items){
            if(id!=item.TypeId||item.Type.GetProperty("_key").GetInt32()!=id||item.Type.GetProperty("groupID").GetInt32()!=item.GroupId||!item.Type.GetProperty("published").GetBoolean()
                ||item.Type.GetProperty("volume").GetDecimal()!=item.UnitVolumeCubicMeters||item.Group.GetProperty("_key").GetInt32()!=item.GroupId||item.Group.GetProperty("categoryID").GetInt32()!=item.CategoryId)
                throw new EngineException("COLLECTION_ITEM_SOURCE","Item identity, category and unit volume differ from retained native rows.");
        }
    }
    public static decimal Volume(long units,decimal unitVolume){
        if(units is <0 or >MaximumUnits||unitVolume is <=0 or >1_000_000_000)throw new EngineException("COLLECTION_VOLUME","Bounded whole units and positive decimal unit volume required.");
        return checked(units*unitVolume);
    }
    public static List<CollectionSiteState> Create(CollectionEnvironment? e,IEnumerable<string> shipIds){
        if(e is null)return [];ValidateDefinition(e,shipIds);
        return e.Request.Sites.OrderBy(s=>s.Id,StringComparer.Ordinal).Select(s=>new CollectionSiteState(Wire.Clone(s),s.Contents.ToDictionary(x=>x.TypeId,x=>x.Units))).ToList();
    }
    public static IReadOnlyList<CollectionSiteView> Observe(WorldState world,string team)=>world.CollectionSites.Where(s=>SensorSystem.Detects(world,team,s.Definition.Position)).OrderBy(s=>s.Definition.Id,StringComparer.Ordinal).Select(s=>{
        var d=s.Definition;if(d.Kind=="wreck")return new CollectionSiteView(d.Id,d.Kind,d.Position,"unknown",null,null,null){Salvaged=s.Salvaged,CollectCommandSupported=world.SalvageModules.Any(p=>world.Ships.Any(s=>s.Id==p.Key&&s.Team==team)&&p.Value.Count>0)||world.NativeDrones.Any(b=>b.Value.Body.CollectionDrone?.Source.Role=="salvage"&&world.Ships.Any(ship=>ship.Id==b.Key&&ship.Team==team))};
        var stack=s.Remaining.Single();if(world.MiningSurveyPolicy is not null)return new CollectionSiteView(d.Id,d.Kind,d.Position,"unknown",stack.Key,null,null){CollectCommandSupported=world.MiningModules.Any(p=>world.Ships.Any(ship=>ship.Id==p.Key&&ship.Team==team)&&p.Value.Any(m=>m.Role==d.Kind))||world.NativeDrones.Any(b=>b.Value.Body.CollectionDrone?.Source.Role==d.Kind&&world.Ships.Any(ship=>ship.Id==b.Key&&ship.Team==team))};return new CollectionSiteView(d.Id,d.Kind,d.Position,"known",stack.Key,stack.Value,Volume(stack.Value,world.CollectionEnvironment!.Items[stack.Key].UnitVolumeCubicMeters)){CollectCommandSupported=world.MiningModules.Any(p=>world.Ships.Any(s=>s.Id==p.Key&&s.Team==team)&&p.Value.Any(m=>m.Role==d.Kind))||world.NativeDrones.Any(b=>b.Value.Body.CollectionDrone?.Source.Role==d.Kind&&world.Ships.Any(ship=>ship.Id==b.Key&&ship.Team==team))};
    }).ToArray();
    public static void Validate(WorldState world,WorldState initial){
        if(world.SalvageModules is null||Wire.Hash(world.SalvageModules)!=Wire.Hash(initial.SalvageModules)||world.CollectionCycles is null||world.CollectionPayloads is null||world.CollectionHolds is null||world.CollectedCargo is null||world.CollectionTransfers is null||world.MiningModules is null||Wire.Hash(world.MiningModules)!=Wire.Hash(initial.MiningModules))throw new EngineException("CHECKPOINT_COLLECTION_SITES","Collection history, source registry and payload containers are required.");
        if(world.CollectionResourceCargo is null)throw new EngineException("CHECKPOINT_COLLECTION_SITES","Resource inventory required.");
        WorldReplay.ValidateShape(world,initial);
        if(WorldReplay.Required(initial)){
            if(world.CollectionSites is null||Wire.Hash(world.CollectionEnvironment)!=Wire.Hash(initial.CollectionEnvironment)||Wire.Hash(world.CollectionHolds)!=Wire.Hash(initial.CollectionHolds)||Wire.Hash(world.MiningModules)!=Wire.Hash(initial.MiningModules)
                ||Wire.Hash(world.CollectionSites.Select(s=>s.Definition))!=Wire.Hash(initial.CollectionSites.Select(s=>s.Definition)))throw new EngineException("CHECKPOINT_COLLECTION_SITES","Collection source definitions differ from the scenario.");
            return; // Actual quantities and causal histories are checked by full replay after ordinary validators.
        }
        if(world.CollectionResourceCargo.Count!=0||world.CollectionCycles.Count!=0||world.CollectionPayloads.Count!=0||world.CollectionHolds.Count!=0||world.CollectedCargo.Count!=0||world.CollectionTransfers.Count!=0)throw new EngineException("CHECKPOINT_COLLECTION_SITES","Collection runtime state requires registered collectors.");
        // Worlds without collector runtime still require unchanged initial inventory.
        if(world.CollectionSites is null||Wire.Hash(world.CollectionEnvironment)!=Wire.Hash(initial.CollectionEnvironment)||Wire.Hash(world.CollectionSites)!=Wire.Hash(initial.CollectionSites))
            throw new EngineException("CHECKPOINT_COLLECTION_SITES","Collection site definitions and finite inventory differ without a supported collection operation.");
    }
}
