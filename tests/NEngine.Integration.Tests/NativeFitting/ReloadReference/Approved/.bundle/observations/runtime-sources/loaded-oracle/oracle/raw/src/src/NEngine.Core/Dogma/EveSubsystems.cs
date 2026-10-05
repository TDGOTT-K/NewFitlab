using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveFitSubsystem
{
    public required string Id { get; init; }
    public int TypeId { get; init; }
}
public sealed record EveSubsystemProjection(string InstanceId,int TypeId,string Kind,int Slot,int HullTypeId);

public static class EveSubsystems
{
    public const string RuleVersion="eve-strategic-subsystems-3503375-v1";
    private static readonly Dictionary<int,(int Slot,string Kind)> Groups=new(){
        [958]=(125,"core"),[954]=(126,"defensive"),[956]=(127,"offensive"),[957]=(128,"propulsion")};
    public static IReadOnlyList<(int Slot,string Kind)> SlotDefinitions()=>Groups.Values.OrderBy(v=>v.Slot).ToArray();
    public static IReadOnlyList<EveSubsystemProjection> Candidates(SdeStore store,DogmaItem hull){
        ValidateSupportedHull(store,hull);
        var result=new List<EveSubsystemProjection>();
        foreach(var type in store.Records("types")){
            var group=SdeCompiler.Integer(type,"groupID");if(!Groups.ContainsKey(group)||!type.GetProperty("published").GetBoolean())continue;
            var id=SdeCompiler.Integer(type,"_key");var attributes=store.ExplicitAttributes(id);
            if(!attributes.TryGetValue(1380,out var parent)||parent!=hull.TypeId)continue;
            var node=new DogmaItem{Id="candidate",TypeId=id,GroupId=group,CategoryId=SdeCompiler.Integer(store.Read("groups",group),"categoryID"),OwnerId="pilot",ShipId="ship",
                Attributes=attributes.ToDictionary(p=>p.Key,p=>new DogmaValue(p.Value,$"typeDogma:{id}:{p.Key}"))};
            result.Add(Validate(store,hull,node,"candidate",[]));
        }
        return result.OrderBy(p=>p.TypeId).ToArray();
    }
    public static void ValidateHull(SdeStore store,DogmaItem hull,IReadOnlyList<EveFitSubsystem> inputs)
    {
        if(hull.GroupId!=963){
            if(inputs.Count!=0)throw new EngineException("EVE_SUBSYSTEM_HULL","Only strategic cruisers accept subsystems.");
            return;
        }
        ValidateSupportedHull(store,hull);
        if(inputs.Count!=4)throw new EngineException("EVE_SUBSYSTEM_REQUIRED","Select exactly one core, defensive, offensive and propulsion subsystem.");
    }
    public static void ValidateSupportedHull(SdeStore store,DogmaItem hull){
        if(hull.GroupId!=963||store.Manifest.Source.BuildNumber!=3503375||hull.TypeId is not(29984 or 29986 or 29988 or 29990))
            throw new EngineException("EVE_SUBSYSTEM_SOURCE","No verified strategic cruiser source for this hull/build.");
    }
    public static EveSubsystemProjection Validate(SdeStore store,DogmaItem hull,DogmaItem node,string id,HashSet<int> occupied)
    {
        if(node.CategoryId!=32||!Groups.TryGetValue(node.GroupId,out var spec))
            throw new EngineException("EVE_SUBSYSTEM_CATEGORY","A current strategic cruiser subsystem is required.");
        var raw=store.Read("types",node.TypeId);
        if(!raw.TryGetProperty("published",out var published)||!published.GetBoolean()
            ||Required(node,1380)!=hull.TypeId||Required(node,1366)!=spec.Slot)
            throw new EngineException("EVE_SUBSYSTEM_HULL","Subsystem slot or fitsToShipType does not match this hull.");
        if(!occupied.Add(spec.Slot))throw new EngineException("EVE_SUBSYSTEM_SLOT_OCCUPIED",spec.Kind);
        var effects=SdeCompiler.Array(store.Read("typeDogma",node.TypeId),"dogmaEffects").Select(e=>SdeCompiler.Integer(e,"effectID")).ToArray();
        if(effects.Count(e=>e==3772)!=1||effects.Count(e=>e==3774)!=1||node.GroupId==956&&effects.Count(e=>e==3773)!=1)
            throw new EngineException("EVE_SUBSYSTEM_METADATA","Required subsystem installation effects are missing.");
        return new(id,node.TypeId,spec.Kind,spec.Slot,hull.TypeId);
    }
    private static double Required(DogmaItem node,int attribute)=>node.Attributes.TryGetValue(attribute,out var value)
        &&double.IsFinite(value.Value)?value.Value:throw new EngineException("EVE_SUBSYSTEM_METADATA",$"Missing explicit attribute {attribute} on {node.TypeId}.");
    public static List<DogmaModifier> Modifiers(DogmaItem node,int effectId,JsonElement effect)
    {
        var name=effectId switch{3772=>"subSystem",3773=>"hardPointModifierEffect",3774=>"slotModifier",_=>throw new EngineException("EVE_SUBSYSTEM_EFFECT",effectId.ToString())};
        if(node.CategoryId!=32||SdeCompiler.Integer(effect,"effectCategoryID")!=0||effect.GetProperty("name").GetString()!=name
            ||SdeCompiler.Array(effect,"modifierInfo").Any())
            throw new EngineException("EVE_SUBSYSTEM_EFFECT","Unexpected imperative subsystem effect metadata.");
        (int Source,int Target)[] pairs=effectId switch{3773=>[(1368,102),(1369,101)],3774=>[(1374,14),(1375,13),(1376,12)],_=>[]};
        var result=new List<DogmaModifier>();
        foreach(var (source,target) in pairs){
            var value=Required(node,source);
            if(value!=Math.Truncate(value)||value<0||value>8)throw new EngineException("EVE_SUBSYSTEM_METADATA","Integral bounded nonnegative slot/hardpoint contribution required.");
            result.Add(new($"{node.Id}.{effectId}.{target}",node.Id,source,"ship",target,2,false,effectId));
        }
        return result;
    }
}
