namespace NEngine.Core.Data;

public sealed record EveFighterBombResult(int BuildNumber,string SourceSha256,int FighterTypeId,int BombTypeId,
    bool BombPublished,double AbilityCycleSeconds,int SourceChargeCount,double SourceRearmSeconds,
    DamageVector BareBombDamage,double SpeedMetersPerSecond,double FuseSeconds,double NominalFlightDistanceMeters,
    double BlastRadiusMeters,double ExplosionRadiusMeters,double SignatureRadiusMeters,
    double ArmorHitpoints,double StructureHitpoints,FighterAbilitySlotMetadata Metadata,IReadOnlyList<SdeValue> Inputs)
{
    public string RuleVersion=>"bare-fighter-linked-bomb-input-v1";
    public string Scope=>"explicit_linked_projectile_base_inputs_no_carrier_modifiers_salvo_count_charge_ownership_geometry_or_interception_certification";
    public bool FullCombatSupported=>false;
    public bool RuntimeSupported=>false;
}

public static class EveFighterBomb
{
    public static EveFighterBombResult Analyze(SdeStore store,int typeId){
        var type=store.Read("types",typeId);var catalog=FighterAbilityMetadata.Analyze(store,typeId);
        var slots=catalog.Abilities.Where(a=>a.AbilityId==7).ToArray();var effect=store.Read("dogmaEffects",6485);
        if(!type.GetProperty("published").GetBoolean()||SdeCompiler.Integer(type,"groupID")!=1653
            ||slots.Length!=1||slots[0].Duration is not{EffectId:6485}||slots[0].Charges is null||slots[0].CooldownSeconds is not null
            ||slots[0].TargetMode!="pointTargeted"||!slots[0].DisallowInHighSec||!slots[0].DisallowInLowSec||slots[0].UninterpretedFields.Count!=0
            ||catalog.UninterpretedAssignmentFields.Count!=0||effect.GetProperty("name").GetString()!="fighterAbilityLaunchBomb"
            ||SdeCompiler.Integer(effect,"durationAttributeID")!=2349||SdeCompiler.Integer(effect,"effectCategoryID")!=1||effect.TryGetProperty("modifierInfo",out _))
            throw new EngineException("EVE_FIGHTER_BOMB","Published heavy fighter with a sourced point-targeted bomb ability required.");
        var inputs=new List<SdeValue>();
        double Read(int id,int attribute,int? unit,bool positive=false){
            var v=store.Attribute(id,attribute);
            if(v.UnitId!=unit||!double.IsFinite(v.Value)||v.Value<0||positive&&v.Value<=0)
                throw new EngineException("EVE_FIGHTER_BOMB_VALUE","Explicit finite source parameter with matching unit required: "+id+"/"+attribute);
            inputs.Add(v);return v.Value;
        }
        var linked=Read(typeId,2324,116,true);
        if(linked>int.MaxValue||linked!=Math.Truncate(linked))throw new EngineException("EVE_FIGHTER_BOMB_LINK","Integral linked projectile type required.");
        var bombId=(int)linked;var bomb=store.Read("types",bombId);var body=store.Read("typeDogma",bombId);
        // Internal projectile types may be unpublished; their exact ability reference is the authority.
        var effects=SdeCompiler.Array(body,"dogmaEffects").ToArray();var launch=store.Read("dogmaEffects",2971);
        if(SdeCompiler.Integer(bomb,"groupID")!=90||effects.Length!=1||SdeCompiler.Integer(effects[0],"effectID")!=2971||!effects[0].GetProperty("isDefault").GetBoolean()
            ||launch.GetProperty("name").GetString()!="bombLaunching"||SdeCompiler.Integer(launch,"effectCategoryID")!=1||launch.TryGetProperty("modifierInfo",out _))
            throw new EngineException("EVE_FIGHTER_BOMB_LINK","Linked internal bomb must carry the known bomb-launch payload effect.");
        var cycle=Read(typeId,2349,101,true)/1000;var speed=Read(bombId,37,11,true);var fuse=Read(bombId,281,101,true)/1000;
        var blast=Read(bombId,99,1,true);var radius=Read(bombId,654,1,true);var signature=Read(bombId,552,1,true);
        var armor=Read(bombId,265,113,true);var hull=Read(bombId,9,113,true);
        var damage=new DamageVector(Read(bombId,114,113),Read(bombId,116,113),Read(bombId,117,113),Read(bombId,118,113));damage.Validate();
        var charges=slots[0].Charges!;
        if(cycle!=slots[0].Duration!.Seconds||cycle>3600||fuse>3600||speed*fuse>1e9||damage.Total<=0||charges.ChargeCount<=0||charges.RearmTimeSeconds<=0)
            throw new EngineException("EVE_FIGHTER_BOMB_VALUE","Positive bounded cycle, flight, damage and independent charge/rearm metadata required.");
        return new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,typeId,bombId,bomb.GetProperty("published").GetBoolean(),cycle,
            charges.ChargeCount,charges.RearmTimeSeconds,damage,speed,fuse,speed*fuse,blast,radius,signature,armor,hull,slots[0],inputs);
    }
}
