using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveFighterEntityProjection(string InstanceId,int TypeId,List<string> MemberIds,bool Deployed,string SquadronClass,
    int MaximumMembers,double VolumePerMemberCubicMeters,double MaximumSpeedMetersPerSecond,double SignatureRadiusMeters,
    string PrimaryRole,bool NativeBattleFamilySupported,EveFighterAbilityCatalog AbilityMetadata,IReadOnlyDictionary<int,DogmaTrace> Attributes)
{
    public string? Location { get; init; }
    public int? TubeIndex { get; init; }
    public string Scope=>"static_fighter_roster_and_fitted_source_parameters_not_runtime_admission";
    public string? NativeBattleUnavailableReason=>NativeBattleFamilySupported?null:"FIGHTER_ROLE_NATIVE_BATTLE_UNSUPPORTED";
}
public sealed record EveFighterMissileStats(int MaximumMembers,DamageVector PerMemberDamage,double CycleSeconds,double RangeMeters,
    MissileApplicationSettings Application,IReadOnlyDictionary<string,DogmaTrace> Inputs);
public sealed record EveFighterMissilePrimary(string InstanceId,int TypeId,int Members,FighterAbilitySlotMetadata Ability,EveFighterMissileStats Parameters)
{
    public double VolleyDamage=>AttributeEvaluator.Finite(Parameters.PerMemberDamage.Total*Members);
    public double NominalDps=>AttributeEvaluator.Finite(VolleyDamage/Parameters.CycleSeconds);
    public string Scope=>"fitted_missile_primary_no_flight_interception_or_target_selection_policy_inferred";
}
public static class EveFighterEntities
{
    public static bool NativeFamily(SdeStore store,int typeId,string role)=>role is "attack_m" or "missile"||role=="support"&&FighterAbilityMetadata.Analyze(store,typeId).Abilities.Any(a=>a.Slot==0&&(a.AbilityId==11&&a.Duration?.EffectId==6434||a.AbilityId==2&&a.Duration?.EffectId==6435||a.AbilityId==10&&a.Duration?.EffectId==6436||a.AbilityId==12&&a.Duration?.EffectId==6437));
    public static string Validate(SdeStore store,int typeId){
        var type=store.Read("types",typeId);var group=SdeCompiler.Integer(type,"groupID");
        if(!type.GetProperty("published").GetBoolean()||group is not(1537 or 1652 or 1653))
            throw new EngineException("EVE_FIGHTER_SHIP_TYPE","Published ship-launched fighter required; structure fighters are not ship inventory.");
        var defaults=SdeCompiler.Array(store.Read("typeDogma",typeId),"dogmaEffects").Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
        if(defaults.Length!=1)throw new EngineException("EVE_FIGHTER_PRIMARY","Exactly one supported primary role required.");
        var effect=SdeCompiler.Integer(defaults[0],"effectID");
        var role=effect==6465&&group is 1652 or 1653?"attack_m":effect==6431&&group==1652?"missile":effect is 6434 or 6435 or 6436 or 6437&&group==1537?"support":null;
        if(role is null)throw new EngineException("EVE_FIGHTER_PRIMARY","Primary role is not mapped.");
        if(role=="attack_m")_=EveFighterPrimary.Analyze(store,typeId);
        if(role=="support"){
            var expected=effect switch{
                6434=>("fighterAbilityEnergyNeutralizer",2208,2209,(int?)2210,(int?)2045),
                6435=>("fighterAbilityStasisWebifier",2183,2186,(int?)2187,(int?)null),
                6436=>("fighterAbilityWarpDisruption",2203,2204,(int?)null,(int?)null),
                _=>("fighterAbilityECM",2220,2221,(int?)2222,(int?)2253)};
            var definition=store.Read("dogmaEffects",effect);
            int? Optional(string key)=>definition.TryGetProperty(key,out var value)?value.GetInt32():null;
            if(definition.GetProperty("name").GetString()!=expected.Item1||Optional("durationAttributeID")!=expected.Item2
                ||Optional("rangeAttributeID")!=expected.Item3||Optional("falloffAttributeID")!=expected.Item4
                ||Optional("resistanceAttributeID")!=expected.Item5||Optional("effectCategoryID")!=2
                ||definition.GetProperty("rangeChance").GetBoolean()||definition.TryGetProperty("modifierInfo",out _))
                throw new EngineException("EVE_FIGHTER_SUPPORT_METADATA","Support role requires the pinned duration, range and resistance bindings.");
        }
        var metadata=FighterAbilityMetadata.Analyze(store,typeId);
        if(!metadata.Abilities.Any(a=>a.Slot==0&&a.Duration?.EffectId==effect))throw new EngineException("EVE_FIGHTER_PRIMARY","Primary ability does not match default effect.");
        return role;
    }
    public static EveFighterEntityProjection Project(SdeStore store,DogmaEvaluator evaluator,DogmaItem node,EveFitFighter input){
        var role=Validate(store,input.TypeId);var body=EveFighterBody.Project(evaluator,node);var traces=body.Attributes.ToDictionary();
        if(role!="attack_m")foreach(var id in node.Attributes.Keys)traces[id]=evaluator.Evaluate(node.Id,id);
        return new(input.Id,input.TypeId,[..input.MemberIds],input.Deployed,body.SquadronClass,body.MaximumMembers,body.VolumePerMemberCubicMeters,body.MaximumSpeedMetersPerSecond,body.SignatureRadiusMeters,role,NativeFamily(store,input.TypeId,role),FighterAbilityMetadata.Analyze(store,input.TypeId),traces){Location=input.Location,TubeIndex=input.TubeIndex};
    }
    public static EveFighterMissilePrimary Missile(SdeStore store,DogmaEvaluator evaluator,DogmaItem node,EveFitFighter input,EveFighterEntityProjection entity){
        FighterMissileReceiver.ValidateSource(evaluator,node.Id);
        var slot=entity.AbilityMetadata.Abilities.Single(a=>a.Slot==0);
        if(slot.AbilityId is not(29 or 30 or 31 or 32)||slot.Duration?.EffectId!=6431||slot.Charges is not null||slot.CooldownSeconds is not null||slot.TargetMode!="itemTargeted"
            ||slot.UninterpretedFields.Count!=0||entity.AbilityMetadata.UninterpretedAssignmentFields.Count!=0)throw new EngineException("EVE_FIGHTER_MISSILE_PRIMARY_METADATA","Sourced uncharged missile primary required.");
        return new(input.Id,input.TypeId,input.MemberIds.Count,slot,EveFighterRockets.Parameters(node,input,store.Read("dogmaEffects",6431),evaluator,false));
    }
}
