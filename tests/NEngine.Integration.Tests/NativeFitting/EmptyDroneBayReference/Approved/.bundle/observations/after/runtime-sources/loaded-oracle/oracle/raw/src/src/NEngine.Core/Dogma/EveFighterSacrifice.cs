using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveFighterSacrificeProjection(DamageVector PerMemberDamage,int Members,double SquadronDamage,
    double ActivationDurationSeconds,double SourceSignatureRadiusMeters,double DetonationRangeMeters,int ReceiverAttributeId,
    IReadOnlyDictionary<int,DogmaTrace> Attributes,SdeRecordSource EffectSource)
{
    public string RuleVersion=>"fighter-sacrifice-static-v1";
    public string Cost=>"destroy_entire_activating_squadron";
    public string Scope=>"one_activation_all_fitted_members_alive_no_delivery_or_target_application_assumed";
    public string TargetApplicationState=>"unsupported";
    public string TargetApplicationReason=>"SACRIFICE_TARGET_APPLICATION_AND_DELIVERY_ADAPTER_REQUIRED";
}
public static class EveFighterSacrifice
{
    public static EveFighterSacrificeProjection Project(SdeStore store,DogmaEvaluator evaluator,string nodeId,EveFitFighter roster,
        FighterAbilitySlotMetadata ability){
        var effect=store.Read("dogmaEffects",6554);
        if(ability.AbilityId!=38||ability.Duration?.EffectId!=6554||ability.TargetMode!="itemTargeted"||ability.Charges is not null
            ||ability.UninterpretedFields.Count!=0||effect.GetProperty("name").GetString()!="fighterAbilityKamikaze"
            ||SdeCompiler.Integer(effect,"durationAttributeID")!=2401||SdeCompiler.Integer(effect,"effectCategoryID")!=2
            ||effect.TryGetProperty("modifierInfo",out _)||effect.TryGetProperty("rangeAttributeID",out _))
            throw new EngineException("EVE_FIGHTER_SACRIFICE_METADATA","Pinned one-shot sacrifice ability metadata required.");
        var attributes=new Dictionary<int,DogmaTrace>();
        double Read(int id,int unit,bool explicitValue=true){
            if(explicitValue&&!store.ExplicitAttributes(roster.TypeId).ContainsKey(id))throw new EngineException("EVE_FIGHTER_SACRIFICE_ATTRIBUTE","Explicit sacrifice parameter required: "+id);
            var t=evaluator.Evaluate(nodeId,id);
            if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("EVE_FIGHTER_SACRIFICE_ATTRIBUTE",t.Key);
            attributes[id]=t;return t.Value;
        }
        // The SDE explicitly labels these as per-fighter damage. They are not the
        // ordinary primary/missile multiplier attributes and must not inherit them.
        var damage=new DamageVector(Read(2325,113),Read(2328,113),Read(2327,113),Read(2326,113));damage.Validate();
        var duration=Read(2401,101,false)/1000;var signature=Read(2329,1);var range=Read(2330,1);var receiver=Read(2432,119);
        if(duration<=0||signature<=0||receiver!=2433||damage.Total<=0)throw new EngineException("EVE_FIGHTER_SACRIFICE_ATTRIBUTE","Positive duration/signature/damage and known receiver binding required.");
        return new(damage,roster.MemberIds.Count,AttributeEvaluator.Finite(damage.Total*roster.MemberIds.Count),duration,signature,range,(int)receiver,attributes,store.Source("dogmaEffects",6554));
    }
}
