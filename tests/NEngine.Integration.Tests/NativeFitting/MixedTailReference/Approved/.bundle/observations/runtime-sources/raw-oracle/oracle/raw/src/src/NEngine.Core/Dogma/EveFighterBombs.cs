using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveFighterBombProjection(string FighterId,int FighterTypeId,double AbilityCycleSeconds,
    int SourceChargeCount,double SourceRearmSeconds,EveBombPayload Payload,IReadOnlyList<string> AttributeKeys)
{
    public string Scope=>"fitted_linked_projectile_no_salvo_count_charge_ownership_or_server_delivery_inferred";
    public bool RuntimeSupported=>false;
}
public sealed record EveFighterBombInput(EveDataBinding Source,EveFitRequest Request,string FitHash,EveFittingGraphSnapshot Snapshot,
    IReadOnlyDictionary<string,EveFighterBombProjection> Bombs,IReadOnlyDictionary<string,DogmaTrace> Inputs)
{
    public string RuleVersion=>EveFighterBombs.RuleVersion;
}
public static class EveFighterBombs
{
    public const string RuleVersion="fitted-linked-fighter-bomb-input-v1";
    public static EveFighterBombProjection Project(SdeStore store,DogmaEvaluator evaluator,DogmaItem fighter,DogmaItem bomb,string id,EveFighterBombResult source){
        return Project(evaluator,fighter,bomb,id,source,store.Read("types",bomb.TypeId).GetProperty("radius").GetDouble(),store.Source("types",bomb.TypeId));
    }
    public static EveFighterBombProjection Project(DogmaEvaluator evaluator,DogmaItem fighter,DogmaItem bomb,string id,EveFighterBombResult source,double bodyRadius,SdeRecordSource typeSource){
        if(source.FighterTypeId!=fighter.TypeId||source.BombTypeId!=bomb.TypeId||bomb.CategoryId!=8||bomb.GroupId!=90
            ||bomb.LocationId!=fighter.Id||bomb.OtherId!=fighter.Id||fighter.OtherId!=bomb.Id||bomb.OwnerId!=fighter.OwnerId)
            throw new EngineException("EVE_FIGHTER_BOMB_BINDING","Linked fighter projectile identity and graph ownership must match source.");
        var keys=new List<string>();
        double Read(DogmaItem node,int attribute,int? unit,bool defaults=false){
            var t=evaluator.Evaluate(node.Id,attribute);keys.Add(t.Key);
            if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0||!defaults&&!node.Attributes.ContainsKey(attribute))
                throw new EngineException("EVE_FIGHTER_BOMB_ATTRIBUTE","Sourced finite projectile parameter with matching unit required: "+t.Key);
            return t.Value;
        }
        double B(int attribute,int? unit,bool defaults=false)=>Read(bomb,attribute,unit,defaults);
        if(Read(fighter,2324,116)!=bomb.TypeId)throw new EngineException("EVE_FIGHTER_BOMB_BINDING","Modified bomb type needs a separately compiled payload.");
        var cycle=Read(fighter,2349,101)/1000;
        var damage=new DamageVector(B(114,113),B(116,113),B(117,113),B(118,113));damage.Validate();
        var speed=B(37,11);var fuse=B(281,101)/1000;var radius=B(99,1);var explosion=B(654,1);var signature=B(552,1);
        if(cycle is <.001 or >3600||speed<=0||fuse is <.001 or >3600||radius<=0||B(107,1)!=radius||explosion<=0||signature<=0||damage.Total<=0)
            throw new EngineException("EVE_FIGHTER_BOMB_ATTRIBUTE","Positive fitted cycle, flight, geometry and damage required.");
        var defense=new LayeredDefense(LayeredDamage.RuleVersion,ShipMetrics.DefenseAttributes.Select(row=>{
            var hp=B(row.Hp,113,row.Name=="shield");
            return new DefenseLayer(row.Name,hp,hp,new(B(row.Em,108,true),B(row.Explosive,108,true),B(row.Kinetic,108,true),B(row.Thermal,108,true)));
        }).ToList());LayeredDamage.Validate(defense);
        if(!double.IsFinite(bodyRadius)||bodyRadius<=0)throw new EngineException("EVE_FIGHTER_BOMB_ATTRIBUTE","Explicit positive type radius required.");
        var payload=new EveBombPayload(bomb.TypeId,"damage",speed,fuse,radius,explosion,signature,bodyRadius,damage,defense,null,null,null,typeSource);
        return new(id,fighter.TypeId,cycle,source.SourceChargeCount,source.SourceRearmSeconds,payload,keys.Distinct().ToArray());
    }
    public static EveFighterBombInput Compile(SdeStore store,EveFitRequest request){
        var fit=Wire.Clone(request);var compiled=new EveFitting(store).Compile(fit);var analysis=compiled.Analysis;
        if(analysis.FighterBombs.Count==0)throw new EngineException("EVE_FIGHTER_BOMB_INPUT","A fitted fighter with a linked bomb ability is required.");
        var traces=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);
        var pending=new Queue<string>(analysis.FighterBombs.Values.SelectMany(p=>p.AttributeKeys));
        while(pending.TryDequeue(out var key)){
            if(traces.ContainsKey(key))continue;
            var trace=analysis.Attributes[key];traces.Add(key,trace);foreach(var dependency in trace.Dependencies)pending.Enqueue(dependency);
        }
        return new(compiled.Source,fit,compiled.FitHash,compiled.ExportGraph(),analysis.FighterBombs,traces);
    }
    public static void Verify(SdeStore store,EveFighterBombInput input){
        if(input.RuleVersion!=RuleVersion||Wire.Hash(Compile(store,input.Request))!=Wire.Hash(input))
            throw new EngineException("EVE_FIGHTER_BOMB_BINDING","Fitted projectile differs from original request and pinned source.");
    }
}
