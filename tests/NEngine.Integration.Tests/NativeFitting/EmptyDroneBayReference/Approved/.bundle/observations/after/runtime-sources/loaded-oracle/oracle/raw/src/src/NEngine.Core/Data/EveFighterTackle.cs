using System.Text.Json;
using NEngine.Core.Dogma;

namespace NEngine.Core.Data;

public sealed record FighterTackleRecord(SdeRecordSource Source,JsonElement Row);
public sealed record FighterTackleBinding(EveDataBinding Source,int TypeId,List<FighterTackleRecord> Records,DogmaGraph Graph,string GraphHash)
{
    public string RuleVersion { get; init; }=EveFighterTackle.RuleVersion;
    public string Scope=>"bare_fighter_tackle_and_vorton_receiver_only_no_carrier_skills_full_fit_or_fighter_warp";
}
public static class EveFighterTackle
{
    public const string RuleVersion="bare-fighter-tackle-receiver-v6";
    static readonly Dictionary<int,(string Name,int? Unit)> definitions=new(){[104]=("warpScrambleStatus",null),[105]=("warpScrambleStrength",null),
        [1349]=("activationBlocked",null),[1350]=("activationBlockedStrenght",null),[1470]=("maxVelocityMultiplier",104),[6186]=("chainLightningDamageResistance",108),[2189]=("fighterAbilityAntiFighterMissileResistance",108)};
    static bool Hash(string? s)=>s is {Length:64}&&s.All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f');
    public static FighterTackleBinding Compile(SdeStore store,int typeId){
        var rows=new List<FighterTackleRecord>();void Add(string table,int id)=>rows.Add(new(store.Source(table,id),store.Read(table,id)));
        Add("types",typeId);Add("typeDogma",typeId);Add("groups",SdeCompiler.Integer(rows[0].Row,"groupID"));
        foreach(var id in definitions.Keys.Order())Add("dogmaAttributes",id);
        foreach(var id in SdeCompiler.Array(rows[1].Row,"dogmaEffects").Select(e=>SdeCompiler.Integer(e,"effectID")).Order())Add("dogmaEffects",id);
        var m=store.Manifest;var source=new EveDataBinding(m.Source.BuildNumber,m.Source.Sha256,m.IndexSha256,RuleVersion);
        var graph=Build(source,typeId,rows);return new(source,typeId,rows,graph,Wire.Hash(graph));
    }
    public static void Verify(SdeStore store,FighterTackleBinding b){
        if(Wire.Hash(b)!=Wire.Hash(Compile(store,b.TypeId)))throw new EngineException("FIGHTER_TACKLE_SOURCE","Receiver differs from pinned official source records.");
    }
    public static void Validate(FighterTackleBinding b){
        if(b.RuleVersion!=RuleVersion||b.Graph is null||!Hash(b.GraphHash)||Wire.Hash(b.Graph)!=b.GraphHash||Wire.Hash(Build(b.Source,b.TypeId,b.Records))!=b.GraphHash)
            throw new EngineException("FIGHTER_TACKLE_BINDING","Receiver graph must reproduce its complete retained source records.");
    }
    static DogmaGraph Build(EveDataBinding source,int typeId,List<FighterTackleRecord> rows){
        if(source is null||source.RuleVersion!=RuleVersion||source.BuildNumber<=0||!Hash(source.ArchiveSha256)||!Hash(source.IndexSha256)
            ||typeId<=0||rows is null||rows.Count is <8 or >32||rows.Any(r=>r is null||r.Source is null||r.Row.ValueKind!=JsonValueKind.Object
                ||r.Source.BuildNumber!=source.BuildNumber||r.Source.SourceSha256!=source.ArchiveSha256||!Hash(r.Source.TableSha256)||r.Source.CompilerVersion!=SdeCompiler.Version
                ||r.Source.Line<=0||!r.Row.TryGetProperty("_key",out var key)||!key.TryGetInt32(out var id)||id!=r.Source.Id)
            ||rows.Select(r=>(r.Source.Table,r.Source.Id)).Distinct().Count()!=rows.Count)
            throw new EngineException("FIGHTER_TACKLE_BINDING","Complete uniquely identified source records and version required.");
        JsonElement Read(string table,int id)=>rows.SingleOrDefault(r=>r.Source.Table==table&&r.Source.Id==id)?.Row??throw new EngineException("FIGHTER_TACKLE_BINDING","Missing source record: "+table+":"+id);
        var type=Read("types",typeId);var group=SdeCompiler.Integer(type,"groupID");var groupRow=Read("groups",group);var dogma=Read("typeDogma",typeId);
        if(group is not (1537 or 1652 or 1653)||!type.GetProperty("published").GetBoolean()||SdeCompiler.Integer(groupRow,"categoryID")!=87)
            throw new EngineException("FIGHTER_TACKLE_TYPE","Published ship-launched fighter receiver required.");
        var effectIds=SdeCompiler.Array(dogma,"dogmaEffects").Select(e=>SdeCompiler.Integer(e,"effectID")).ToArray();
        var missileFamily=group==1652&&effectIds.Order().SequenceEqual(new[]{6431,6439,6464});
        var neutralizerFamily=group==1537&&effectIds.Order().SequenceEqual(new[]{6434,6441});
        var webFamily=group==1537&&effectIds.Order().SequenceEqual(new[]{6435,6441});
        var pointFamily=group==1537&&effectIds.Order().SequenceEqual(new[]{6436,6440});
        var ecmFamily=group==1537&&effectIds.Order().SequenceEqual(new[]{6437,6441});
        var supportFamily=neutralizerFamily||webFamily||pointFamily||ecmFamily;
        if(group==1537&&!supportFamily||!supportFamily&&!missileFamily&&(effectIds.Distinct().Count()!=effectIds.Length||effectIds.Any(e=>e is not (6431 or 6441 or 6442 or 6465 or 6485))||effectIds.Count(e=>e is 6441 or 6442)!=1))
            throw new EngineException("FIGHTER_TACKLE_EFFECTS","This bare receiver requires an audited fighter effect family and one known movement ability.");
        foreach(var id in effectIds){var effect=Read("dogmaEffects",id);
            if(webFamily&&id==6435&&(effect.GetProperty("name").GetString()!="fighterAbilityStasisWebifier"||SdeCompiler.Integer(effect,"effectCategoryID")!=2)
                ||pointFamily&&id==6436&&(effect.GetProperty("name").GetString()!="fighterAbilityWarpDisruption"||SdeCompiler.Integer(effect,"effectCategoryID")!=2)
                ||id==6440&&(effect.GetProperty("name").GetString()!="fighterAbilityAfterburner"||SdeCompiler.Integer(effect,"effectCategoryID")!=1)
                ||neutralizerFamily&&id==6434&&(effect.GetProperty("name").GetString()!="fighterAbilityEnergyNeutralizer"||SdeCompiler.Integer(effect,"effectCategoryID")!=2)
                ||ecmFamily&&id==6437&&(effect.GetProperty("name").GetString()!="fighterAbilityECM"||SdeCompiler.Integer(effect,"effectCategoryID")!=2)
                ||missileFamily&&id==6439&&(effect.GetProperty("name").GetString()!="fighterAbilityEvasiveManeuvers"||SdeCompiler.Integer(effect,"effectCategoryID")!=1)
                ||missileFamily&&id==6464&&(effect.GetProperty("name").GetString()!="fighterAbilityTackle"||SdeCompiler.Integer(effect,"effectCategoryID")!=2)
                ||effect.TryGetProperty("modifierInfo",out _)||id==6441&&(effect.GetProperty("name").GetString()!="fighterAbilityMicroWarpDrive"||SdeCompiler.Integer(effect,"effectCategoryID")!=1)
                ||id==6442&&(effect.GetProperty("name").GetString()!="fighterAbilityMicroJumpDrive"||SdeCompiler.Integer(effect,"effectCategoryID")!=1))
                throw new EngineException("FIGHTER_TACKLE_EFFECTS","Additional native modifiers or unknown movement effect identity need a separate receiver adapter.");
        }
        if(rows.Count!=3+definitions.Count+effectIds.Length)throw new EngineException("FIGHTER_TACKLE_BINDING","Unexpected extra source records.");
        var attrs=SdeCompiler.Array(dogma,"dogmaAttributes").ToDictionary(a=>SdeCompiler.Integer(a,"attributeID"),a=>a.GetProperty("value").GetDouble());
        var graph=new DogmaGraph();var item=new DogmaItem{Id="ship",TypeId=typeId,GroupId=group,CategoryId=87,ShipId="ship",OwnerId="fighter"};graph.Items.Add(item);
        foreach(var (id,expected) in definitions){var d=Read("dogmaAttributes",id);var unit=d.TryGetProperty("unitID",out var u)?u.GetInt32():(int?)null;
            if(d.GetProperty("name").GetString()!=expected.Name||unit!=expected.Unit||!d.TryGetProperty("defaultValue",out var raw)||!raw.TryGetDouble(out var value)||!double.IsFinite(value))
                throw new EngineException("FIGHTER_TACKLE_ATTRIBUTE","Exact receiver/source definition, unit and sourced default required.");
            graph.Definitions.Add(id,new(id,expected.Name,unit,value,d.GetProperty("stackable").GetBoolean()));
        }
        foreach(var id in new[]{104,1470,6186,2189})if(attrs.TryGetValue(id,out var value))item.Attributes.Add(id,new(value,"explicit_type_attribute"));
        var evaluator=new DogmaEvaluator(graph);VortonReceiver.Evaluate(evaluator,"ship");var status=evaluator.Evaluate("ship",104);var velocity=evaluator.Evaluate("ship",1470);
        if(!double.IsFinite(status.Value)||Math.Abs(status.Value)>1e9||status.Value!=Math.Truncate(status.Value)||!double.IsFinite(velocity.Value)||velocity.Value<0||velocity.Value>1e9)
            throw new EngineException("FIGHTER_TACKLE_ATTRIBUTE","Bounded integer status and nonnegative raw velocity multiplier required.");
        return graph;
    }
    public static IReadOnlyList<int> MovementEffects(FighterTackleBinding b)=>b.Records.Where(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id is 6441 or 6442).Select(r=>r.Source.Id).ToArray();
}
