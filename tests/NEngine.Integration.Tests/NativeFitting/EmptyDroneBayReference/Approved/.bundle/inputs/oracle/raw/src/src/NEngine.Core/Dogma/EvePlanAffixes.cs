using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EvePlanAffixSource(string InstanceId,int TypeId,int EffectId,int SourceAttribute,bool SideEffect,DogmaTrace? Trace);
public sealed record EvePlanAffix(string Key,int AttributeId,string Name,string Scope,string Domain,string Function,int? GroupId,int? SkillTypeId,
    string State,string? Reason,double? Percent,double? Additive,int? UnitId,string? Unit,bool? HighIsGood,string Direction,List<EvePlanAffixSource> Sources);
public sealed record EvePlanSummary(EveBoosterPlanAnalysis Analysis,List<EvePlanAffix> Items,List<string> Unavailable,List<string> InternalEffects)
{
    public string RuleVersion=>"pilot-plan-affixes-v2";
    public string Scope=>"equipment_only_conditional_attribute_transform_not_fitted_ship_totals";
    public bool Complete=>Unavailable.Count==0;
}
public static class EvePlanAffixes
{
    private sealed record Entry(string Key,int Attribute,string Domain,string Function,int? Group,int? Skill,int Operation,JsonElement Definition,EvePlanAffixSource Source);
    public static EvePlanSummary Analyze(SdeStore store,EveBoosterPlan plan){
        var analysis=new EveBoosterPlans(store).Analyze(plan,includeAffixSources:true);
        var entries=new List<Entry>();var unavailable=new List<string>();var internalEffects=new List<string>();
        var equipment=plan.Implants.Select(i=>(Id:"implant."+i.Id,Type:i.TypeId))
            .Concat(plan.Boosters.Select(b=>(Id:"booster."+b.Id,Type:b.TypeId))).ToArray();
        foreach(var (instance,type) in equipment){
            foreach(var reference in SdeCompiler.Array(store.Read("typeDogma",type),"dogmaEffects")){
                var effectId=SdeCompiler.Integer(reference,"effectID");var effect=store.Read("dogmaEffects",effectId);
                var status=analysis.Coverage.FirstOrDefault(c=>c.SourceId==instance&&c.EffectId==effectId);
                if(status?.Status=="inactive_side_effect")continue;
                if(status?.Status=="outside_static_projection"){
                    internalEffects.Add(instance+"/"+effectId+": outside_static_projection");continue;
                }
                var side=EveBoosters.ChanceAttribute(effect) is not null;
                var mods=SdeCompiler.Array(effect,"modifierInfo").ToArray();
                if(status?.Status=="unsupported_static"){unavailable.Add(instance+"/"+effectId+": "+status.Reason);continue;}
                for(var ordinal=0;ordinal<mods.Length;ordinal++){
                    var m=mods[ordinal];var domain=m.GetProperty("domain").GetString()!;var func=m.GetProperty("func").GetString()!;
                    var attr=SdeCompiler.Integer(m,"modifiedAttributeID");var from=SdeCompiler.Integer(m,"modifyingAttributeID");
                    int? group=m.TryGetProperty("groupID",out var g)?g.GetInt32():null,skill=m.TryGetProperty("skillTypeID",out var sk)?sk.GetInt32():null;
                    // Modifiers targeting plan equipment are already baked into source traces.
                    var internalTarget=domain=="itemID"||domain=="charID"&&group is int gi&&SdeCompiler.Integer(store.Read("groups",gi),"categoryID")==20
                        ||domain=="charID"&&skill is int si&&equipment.Any(e=>new[]{182,183,184,1285,1289,1290}.Any(a=>store.ExplicitAttributes(e.Type).GetValueOrDefault(a)==si));
                    if(internalTarget){internalEffects.Add(instance+"/"+effectId+"/"+ordinal);continue;}
                    var definition=store.Read("dogmaAttributes",attr);
                    // Publication is catalog presentation metadata, not a Dogma scope.
                    // Supported external targets remain conditional transforms even when hidden in the catalog.
                    var key=domain+"/"+func+"/"+group+"/"+skill+"/"+attr;
                    analysis.Attributes.TryGetValue(instance+"/"+from,out var trace);
                    entries.Add(new(key,attr,domain,func,group,skill,DogmaDeclarativeModifiers.Operation(m),definition,new(instance,type,effectId,from,side,trace)));
                }
            }
        }
        var rows=new List<EvePlanAffix>();
        foreach(var bucket in entries.GroupBy(e=>e.Key).OrderBy(g=>g.Key,StringComparer.Ordinal)){
            var first=bucket.First();double? percent=null,additive=null;string? reason=null;
            if(bucket.Any(e=>e.Source.Trace is null))reason="SOURCE_ATTRIBUTE_UNAVAILABLE";
            else if(bucket.Any(e=>e.Operation is -1 or 7))reason="ASSIGNMENT_REQUIRES_TARGET_CONTEXT";
            else{
                try{
                    var graph=new DogmaGraph();var attr=first.Attribute;
                    var definition=first.Definition;
                    var unit=definition.TryGetProperty("unitID",out var u)?u.GetInt32():(int?)null;
                    graph.Definitions[attr]=new(attr,Name(definition,"displayName"),unit,null,definition.GetProperty("stackable").GetBoolean());
                    var target=new DogmaItem{Id="normalized",OwnerId="normalized",ShipId="normalized",Attributes=new(){[attr]=new(0,"normalized_affine_zero_not_ship")}};
                    graph.Items.Add(target);int index=0;
                    foreach(var entry in bucket){
                        var id="source"+index++;var sourceAttr=entry.Source.SourceAttribute;
                        if(!graph.Definitions.ContainsKey(sourceAttr))graph.Definitions[sourceAttr]=new(sourceAttr,"source",null,null,true);
                        graph.Items.Add(new(){Id=id,OwnerId=id,ShipId=id,Attributes=new(){[sourceAttr]=new(entry.Source.Trace!.Value,"evaluated_pilot_plan_source")}});
                        // Same category rule as EveFitting: implants/boosters are not module stacking-penalty sources.
                        graph.Modifiers.Add(new(id,id,sourceAttr,target.Id,attr,entry.Operation,false,entry.Source.EffectId));
                    }
                    var zero=new DogmaEvaluator(graph).Evaluate(target.Id,attr).Value;
                    target.Attributes[attr]=new(1,"normalized_affine_one_not_ship");
                    var one=new DogmaEvaluator(graph).Evaluate(target.Id,attr).Value;
                    percent=(one-zero-1)*100;additive=zero;
                    if(Math.Abs(percent.Value)<1e-10)percent=0;
                    if(Math.Abs(additive.Value)<1e-10)additive=0;
                }catch(EngineException e){reason=e.Code;}
            }
            if(reason is null&&percent==0&&additive==0)continue;
            if(reason is not null)unavailable.Add(first.Key+": "+reason);
            var def=first.Definition;int? unitId=def.TryGetProperty("unitID",out var uid)?uid.GetInt32():null;
            var high=def.TryGetProperty("highIsGood",out var h)?h.GetBoolean():(bool?)null;
            var direction=reason is not null||high is null?"neutral":
                percent>=0&&additive>=0?(high.Value?"benefit":"penalty"):percent<=0&&additive<=0?(high.Value?"penalty":"benefit"):"conditional";
            rows.Add(new(first.Key,first.Attribute,Name(def,"displayName"),ScopeName(store,first.Domain,first.Function,first.Group,first.Skill),
                first.Domain,first.Function,first.Group,first.Skill,reason is null?"available":"unavailable",reason,percent,additive,unitId,
                unitId is int n&&store.Contains("dogmaUnits",n)?Name(store.Read("dogmaUnits",n),"displayName"):null,high,direction,bucket.Select(e=>e.Source).ToList()));
        }
        if(!analysis.ProjectionComplete)unavailable.AddRange(analysis.Coverage.Where(c=>c.Status=="unsupported_static").Select(c=>c.SourceId+"/"+c.EffectId+": "+c.Reason));
        return new(analysis,rows,unavailable.Distinct().ToList(),internalEffects);
    }
    private static string Name(JsonElement value,string property){
        if(value.TryGetProperty(property,out var name)){
            if(name.ValueKind==JsonValueKind.String)return name.GetString()!;
            if(name.ValueKind==JsonValueKind.Object){if(name.TryGetProperty("zh",out var zh))return zh.GetString()!;if(name.TryGetProperty("en",out var en))return en.GetString()!;}
        }
        return value.TryGetProperty("name",out var fallback)&&fallback.ValueKind==JsonValueKind.String?fallback.GetString()!:"";
    }
    private static string ScopeName(SdeStore store,string domain,string func,int? group,int? skill){
        var scope=domain=="shipID"?"舰船":domain=="charID"?"角色":domain;
        if(func=="ItemModifier")return scope;
        if(group is int g)return Name(store.Read("groups",g),"name");
        if(skill is int s)return "需要"+Name(store.Read("types",s),"name")+"的物品";
        return scope+"所属物品";
    }
}
