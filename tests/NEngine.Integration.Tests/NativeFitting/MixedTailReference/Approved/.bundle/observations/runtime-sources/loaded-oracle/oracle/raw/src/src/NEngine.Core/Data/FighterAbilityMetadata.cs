using System.Text.Json;

namespace NEngine.Core.Data;

public sealed record SdeRecordSource(string Table,int Id,int Line,int BuildNumber,string SourceSha256,string TableSha256,string CompilerVersion);
public sealed record FighterChargeMetadata(int ChargeCount,double RearmTimeSeconds);
public sealed record FighterDurationMetadata(int EffectId,SdeValue Source,double Seconds);
public sealed record FighterAbilitySlotMetadata(int Slot,int AbilityId,Dictionary<string,string> DisplayName,string TargetMode,bool DisallowInHighSec,bool DisallowInLowSec,
    double? CooldownSeconds,FighterChargeMetadata? Charges,FighterDurationMetadata? Duration,SdeRecordSource AssignmentSource,SdeRecordSource AbilitySource,
    List<string> UninterpretedFields,JsonElement RawAssignment,JsonElement RawAbility)
{
    public bool RuntimePolicySupported=>false;
}
public sealed record EveFighterAbilityCatalog(int BuildNumber,string SourceSha256,int TypeId,Dictionary<string,string> Name,
    SdeValue? MaximumMembers,SdeValue? RefuelingDuration,double? RefuelingSeconds,List<FighterAbilitySlotMetadata> Abilities,
    SdeRecordSource TypeSource,List<string> UninterpretedAssignmentFields,JsonElement RawAssignment)
{
    public string RuleVersion=>"fighter-ability-metadata-v1";
    public string Verification=>"official_metadata_and_scoped_duration_bindings";
    public bool FullCombatSupported=>false;
    public string TimingScope=>"Duration, optional cooldown and rearm time are distinct; cooldown origin and refueling scaling are not inferred.";
}

/// <summary>Lossless fighter ability metadata, with strict known-field validation and explicit unresolved semantics.</summary>
public static class FighterAbilityMetadata
{
    static EngineException Invalid(string field)=>new("SDE_FIGHTER_METADATA","Invalid fighter metadata field: "+field);
    public static Dictionary<string,string> Names(JsonElement row,string field)
    {
        if(!row.TryGetProperty(field,out var names)||names.ValueKind!=JsonValueKind.Object)throw Invalid(field);
        var result=new Dictionary<string,string>();
        foreach(var p in names.EnumerateObject()){
            if(p.Value.ValueKind!=JsonValueKind.String||p.Value.GetString() is not string value||value.Length>16000)throw Invalid(field+"."+p.Name);
            result.Add(p.Name,value);
        }
        if(result.Count==0)throw Invalid(field);return result;
    }
    static string Text(JsonElement row,string field)
    {
        if(!row.TryGetProperty(field,out var value)||value.ValueKind!=JsonValueKind.String||string.IsNullOrWhiteSpace(value.GetString())||value.GetString()!.Length>120)throw Invalid(field);
        return value.GetString()!;
    }
    static bool Boolean(JsonElement row,string field)
    {
        if(!row.TryGetProperty(field,out var value)||value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))throw Invalid(field);
        return value.GetBoolean();
    }
    static double Seconds(JsonElement row,string field)
    {
        if(!row.TryGetProperty(field,out var value)||value.ValueKind!=JsonValueKind.Number||!value.TryGetDouble(out var n)||!double.IsFinite(n)||n<0)throw Invalid(field);
        return n;
    }
    public static IEnumerable<(int Slot,JsonElement Value)> Slots(JsonElement row)
    {
        for(var i=0;i<3;i++)if(row.TryGetProperty("abilitySlot"+i,out var slot))yield return(i,slot);
    }
    public static void ValidateAbility(JsonElement row)
    {
        _=SdeCompiler.Integer(row,"_key");_=Names(row,"displayName");_=Text(row,"targetMode");
        _=Boolean(row,"disallowInHighSec");_=Boolean(row,"disallowInLowSec");
        if(row.TryGetProperty("tooltipText",out _))_=Names(row,"tooltipText");
        foreach(var field in new[]{"iconID","turretGraphicID"})if(row.TryGetProperty(field,out _))_=SdeCompiler.Integer(row,field);
    }
    public static void ValidateAssignment(JsonElement row)
    {
        _=SdeCompiler.Integer(row,"_key");
        foreach(var (index,slot) in Slots(row)){
            if(slot.ValueKind!=JsonValueKind.Object)throw Invalid("abilitySlot"+index);
            _=SdeCompiler.Integer(slot,"abilityID");
            if(slot.TryGetProperty("cooldownSeconds",out _))_=Seconds(slot,"cooldownSeconds");
            if(slot.TryGetProperty("charges",out var charges)){
                if(charges.ValueKind!=JsonValueKind.Object)throw Invalid("charges");
                _=SdeCompiler.Integer(charges,"chargeCount");_=Seconds(charges,"rearmTimeSeconds");
            }
        }
    }
    static List<string> Unknown(JsonElement row,params string[] known)=>row.EnumerateObject().Select(p=>p.Name).Where(n=>!known.Contains(n)).Order(StringComparer.Ordinal).ToList();
    static (int Effect,int Attribute)? Binding(int ability)=>ability switch{
        22 or 23 or 24 or 25 or 26 or 27 or 44 or 45=>(6465,2233),
        18 or 19 or 20 or 21 or 29 or 30 or 31 or 32 or 33 or 34 or 35 or 36=>(6431,2182),
        4=>(6441,2157),13=>(6439,2123),16=>(6464,2238),
        2=>(6435,2183),5=>(6442,2155),7=>(6485,2349),9=>(6440,2158),10=>(6436,2203),11=>(6434,2208),12=>(6437,2220),38=>(6554,2401),_=>null};
    public static EveFighterAbilityCatalog Analyze(SdeStore store,int typeId)
    {
        if(!store.HasTable("fighterAbilities")||!store.HasTable("fighterAbilitiesByType"))
            throw new EngineException("SDE_FIGHTER_TABLES_REQUIRED","Re-import the pinned archive with sde-import into a new directory; this legacy index has no fighter ability tables.");
        var type=store.Read("types",typeId);var group=store.Read("groups",SdeCompiler.Integer(type,"groupID"));
        if(SdeCompiler.Integer(group,"categoryID")!=87)throw new EngineException("EVE_FIGHTER_CATEGORY","A fighter type is required.");
        var assignment=store.Read("fighterAbilitiesByType",typeId);ValidateAssignment(assignment);
        var source=store.Source("fighterAbilitiesByType",typeId);var abilities=new List<FighterAbilitySlotMetadata>();
        var effectIds=SdeCompiler.Array(store.Read("typeDogma",typeId),"dogmaEffects").Select(e=>SdeCompiler.Integer(e,"effectID")).ToHashSet();
        foreach(var (slotIndex,slot) in Slots(assignment)){
            var id=SdeCompiler.Integer(slot,"abilityID");var definition=store.Read("fighterAbilities",id);ValidateAbility(definition);
            var unknown=Unknown(slot,"abilityID","cooldownSeconds","charges").Select(n=>"slot."+n).ToList();
            unknown.AddRange(Unknown(definition,"_key","displayName","tooltipText","targetMode","disallowInHighSec","disallowInLowSec","iconID","turretGraphicID").Select(n=>"ability."+n));
            var mode=Text(definition,"targetMode");if(mode is not ("itemTargeted" or "pointTargeted" or "untargeted"))unknown.Add("ability.targetMode="+mode);
            FighterChargeMetadata? charges=null;
            if(slot.TryGetProperty("charges",out var charge)){
                charges=new(SdeCompiler.Integer(charge,"chargeCount"),Seconds(charge,"rearmTimeSeconds"));
                unknown.AddRange(Unknown(charge,"chargeCount","rearmTimeSeconds").Select(n=>"charges."+n));
            }
            FighterDurationMetadata? duration=null;
            if(Binding(id) is {} binding){
                if(!effectIds.Contains(binding.Effect)||SdeCompiler.Integer(store.Read("dogmaEffects",binding.Effect),"durationAttributeID")!=binding.Attribute)
                    throw new EngineException("EVE_FIGHTER_DURATION","Ability duration binding differs from the type's Dogma effect.");
                var value=store.Attribute(typeId,binding.Attribute,true);
                if(value.UnitId!=101||value.Value<=0)throw new EngineException("EVE_FIGHTER_DURATION","Positive millisecond ability duration with explicit or declared-default provenance required.");
                duration=new(binding.Effect,value,value.Value/1000);
            }else unknown.Add("ability.duration_binding");
            abilities.Add(new(slotIndex,id,Names(definition,"displayName"),mode,Boolean(definition,"disallowInHighSec"),Boolean(definition,"disallowInLowSec"),
                slot.TryGetProperty("cooldownSeconds",out _)?Seconds(slot,"cooldownSeconds"):null,charges,duration,source,store.Source("fighterAbilities",id),unknown,slot.Clone(),definition.Clone()));
        }
        var explicitAttributes=store.ExplicitAttributes(typeId);
        var maximum=explicitAttributes.ContainsKey(2215)?store.Attribute(typeId,2215):null;
        if(maximum is not null&&(maximum.UnitId is not null||maximum.Value<0||maximum.Value!=Math.Floor(maximum.Value)))throw Invalid("fighterSquadronMaxSize");
        var refuel=explicitAttributes.ContainsKey(2426)?store.Attribute(typeId,2426):null;
        if(refuel is not null&&(refuel.UnitId!=101||refuel.Value<0))throw Invalid("fighterRefuelingTime");
        return new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,typeId,Names(type,"name"),maximum,refuel,refuel?.Value/1000,abilities,store.Source("types",typeId),
            Unknown(assignment,"_key","abilitySlot0","abilitySlot1","abilitySlot2"),assignment.Clone());
    }
}
