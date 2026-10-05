using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveSemanticBinding(string SourceId,int EffectId,int ModifierIndex,int TargetAttribute,
    string BindingState,IReadOnlyList<string> TargetIds,string ConsumerState,string ExecutionState,string RuleVersion)
{
    public string EffectState=>BindingState=="unverified_signature"?"recognized_effect_unverified_target_signature":"recognized_target_signature";
    public bool? Executable=>null;
}

/// <summary>Resolve authored semantic scope against our explicit launcher/payload hierarchy.</summary>
public static class EveSemanticTargets
{
    public const string RuleVersion="semantic-mounted-missile-targets-v1";
    internal static IReadOnlyList<DogmaItem> MountedPayloads(DogmaGraph graph,IEnumerable<DogmaItem> hosts,int attribute,params int[] groups){
        var parents=hosts.Where(m=>m.CategoryId==7&&m.LocationId==m.ShipId).ToDictionary(m=>m.Id,StringComparer.Ordinal);
        var payloads=graph.Items.Where(c=>c.CategoryId==8&&groups.Contains(c.GroupId)
            &&c.LocationId is {} location&&parents.TryGetValue(location,out var m)
            &&m.OtherId==c.Id&&c.OtherId==m.Id&&m.ShipId==c.ShipId&&m.OwnerId==c.OwnerId
            &&graph.Items.Any(ship=>ship.Id==c.ShipId&&ship.OwnerId==c.OwnerId))
            .OrderBy(c=>c.Id,StringComparer.Ordinal).ToArray();
        if(payloads.Any(c=>!c.Attributes.ContainsKey(attribute)))
            throw new EngineException("DOGMA_PAYLOAD_ATTRIBUTE_UNAVAILABLE","Matched mounted payload lacks its explicit native attribute: "+attribute);
        return payloads;
    }
    public static DogmaItem[] MountedMissiles(DogmaGraph graph,string ship,int skill)=>graph.Items.Where(c=>
        c.CategoryId==8&&c.ShipId==ship&&graph.Items.Any(h=>h.Id==ship&&h.OwnerId==c.OwnerId)&&c.RequiredSkills.ContainsKey(3319)&&c.RequiredSkills.ContainsKey(skill)
        &&c.Attributes.ContainsKey(281)&&c.Attributes.ContainsKey(37)
        &&graph.Items.Any(m=>m.CategoryId==7&&m.ShipId==ship&&m.OwnerId==c.OwnerId&&m.LocationId==ship&&m.Id==c.LocationId&&m.OtherId==c.Id&&c.OtherId==m.Id))
        .OrderBy(c=>c.Id,StringComparer.Ordinal).ToArray();
    public static IReadOnlyList<DogmaItem> Select(DogmaGraph graph,DogmaItem source,int effect,string domain,string function,int? group,int? skill,int from,int target,int op){
        var direct=DogmaScope.Select(graph.Items,source,domain,function,group,skill);
        if(domain=="charID"&&function=="OwnerRequiredSkillModifier"&&group is null&&skill is not null
            &&EveSemanticPayloadSignatures.OwnerMissile.Contains((effect,from,target,skill.Value,op)))
            return MountedMissiles(graph,source.ShipId,skill.Value).Where(p=>direct.Any(d=>d.Id==p.Id)).ToArray();
        if(domain!="shipID"||function!="LocationRequiredSkillModifier"||skill is null)return direct;
        if(!EveSemanticPayloadSignatures.Missile.Contains((effect,from,target,skill.Value,op))){
            // Do not let a new missile signature silently bind a default-zero launcher field.
            if(skill is 3319 or 3320 or 3321 or 3324 or 3325 or 3326 or 25719 or 21668 or 32435
                &&target is 37 or 281 or 653 or 654 or 114 or 116 or 117 or 118)
                throw new EngineException("DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED","Missile payload selector requires reviewed effect signature: "+effect);
            return direct;
        }
        return MountedMissiles(graph,source.ShipId,skill.Value);
    }
    public static IReadOnlyList<DogmaItem> Resolve(SdeStore store,DogmaGraph graph,DogmaItem source,int effect,int ordinal,JsonElement modifier,List<EveSemanticBinding> diagnostics){
        var domain=modifier.GetProperty("domain").GetString()!;var function=modifier.GetProperty("func").GetString()!;
        int? group=modifier.TryGetProperty("groupID",out var g)?g.GetInt32():null;
        int? skill=modifier.TryGetProperty("skillTypeID",out var s)?s.GetInt32():null;
        // Target-footprint diagnostics must still resolve direct selectors for unsupported operators.
        // The fitting compiler validates executable operations before invoking this resolver.
        // Reviewed missile signatures continue to include the exact operator, so this cannot widen their scope.
        var target=modifier.GetProperty("modifiedAttributeID").GetInt32();var from=modifier.GetProperty("modifyingAttributeID").GetInt32();var op=modifier.GetProperty("operation").GetInt32();
        IReadOnlyList<DogmaItem> payloads;
        try{payloads=Select(graph,source,effect,domain,function,group,skill,from,target,op);}
        catch(EngineException e)when(e.Code=="DOGMA_PAYLOAD_SIGNATURE_UNVERIFIED"){
            diagnostics.Add(new(source.Id,effect,ordinal,target,"unverified_signature",[],"unknown","not_evaluated",RuleVersion));throw;
        }
        var reviewedLocation=domain=="shipID"&&function=="LocationRequiredSkillModifier"&&EveSemanticPayloadSignatures.Missile.Contains((effect,from,target,skill??-1,op));
        var reviewedOwner=domain=="charID"&&function=="OwnerRequiredSkillModifier"&&group is null&&EveSemanticPayloadSignatures.OwnerMissile.Contains((effect,from,target,skill??-1,op));
        if(!reviewedLocation&&!reviewedOwner)return payloads;
        foreach(var payload in payloads){
            var launcher=graph.Items.Single(m=>m.Id==payload.LocationId);
            var defaults=SdeCompiler.Array(store.Read("typeDogma",launcher.TypeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
            if(defaults.Length!=1||SdeCompiler.Integer(defaults[0],"effectID")!=101){
                diagnostics.Add(new(source.Id,effect,ordinal,target,"bound_payload",payloads.Select(p=>p.Id).ToArray(),"unsupported_launcher_consumer","not_evaluated",RuleVersion));
                throw new EngineException("DOGMA_PAYLOAD_CONSUMER_UNSUPPORTED","Matched payload is not an admitted conventional missile launcher: "+launcher.Id);
            }
        }
        diagnostics.Add(new(source.Id,effect,ordinal,target,payloads.Count==0?"resolved_no_mounted_payload":"bound_payload",
            payloads.Select(p=>p.Id).ToArray(),"conventional_missile_attribute_consumer","requires_runtime_admission_and_action_validation",RuleVersion));
        return payloads;
    }
}
