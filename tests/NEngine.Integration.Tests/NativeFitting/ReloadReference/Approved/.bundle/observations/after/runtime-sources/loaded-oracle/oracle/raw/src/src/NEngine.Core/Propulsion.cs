namespace NEngine.Core;

public sealed record PropulsionDefinition(string Kind,string MassAdditionRef,string ThrustRef,string SpeedBonusPercentRef,string? SignatureBonusPercentRef=null);
public sealed record PropulsionSettings(string Kind,double MassAdditionKilograms,double Thrust,double SpeedBonusPercent,double SignatureBonusPercent=0);
public sealed record PropulsionProjection(string EffectId,string AbilityId,PropulsionSettings Settings,double EffectiveMassKilograms,
    double SpeedMultiplier,Dogma.DogmaFormula Formula,string FormulaVersion=Dogma.EvePropulsion.RuleVersion);

/// <summary>Paid-cycle propulsion payload; lifecycle and payment stay in the effect system and scheduler.</summary>
public static class PropulsionSystem
{
    public static void Validate(PropulsionSettings p)
    {
        if(p.Kind is not ("afterburner" or "microwarpdrive")||!double.IsFinite(p.MassAdditionKilograms)||p.MassAdditionKilograms<0||p.MassAdditionKilograms>1e9
            ||!double.IsFinite(p.Thrust)||p.Thrust<=0||p.Thrust>1e9||!double.IsFinite(p.SpeedBonusPercent)||p.SpeedBonusPercent<=0||p.SpeedBonusPercent>10000
            ||!double.IsFinite(p.SignatureBonusPercent)||p.SignatureBonusPercent<0||p.SignatureBonusPercent>10000
            ||p.Kind=="afterburner"&&p.SignatureBonusPercent!=0)
            throw new EngineException("PROPULSION_PARAMETERS","Explicit bounded thrust, mass addition and speed bonus required; only MWD has signature bloom.");
    }
    public static bool IsPropulsion(AbilityState ability)=>ability.Effects.Any(e=>e.Channel==EffectChannel.Propulsion);
    public static string? TargetFailure(ShipState ship,PropulsionSettings p)
        =>ship.PhysicalMotion is null?"TARGET_PHYSICAL_MOTION_REQUIRED":p.Kind=="microwarpdrive"&&ship.SignatureRadiusMeters is null?"TARGET_SIGNATURE_REQUIRED":null;
    public static IReadOnlyList<PropulsionProjection> AddModifiers(AttributeDocument graph,ShipState ship,IReadOnlyList<EffectState> effects,bool applyModifiers=true)
    {
        var active=effects.Where(e=>e.Channel==EffectChannel.Propulsion).ToArray();
        if(active.Length==0)return [];
        if(active.Length!=1)throw new EngineException("PROPULSION_ACTIVE_LIMIT","Only one paid propulsion cycle can affect a ship.");
        var effect=active[0];var p=effect.Propulsion??throw new EngineException("PROPULSION_PARAMETERS","Missing payload.");Validate(p);
        if(TargetFailure(ship,p) is string failure)throw new EngineException(failure,ship.Id);
        graph.Objects.Add(new(){Id=effect.Id,Kind="propulsion"});
        if(applyModifiers)graph.Modifiers.Add(new(){Id=effect.Id+".mass",SourceId=effect.Id,Target=new(){Ids=["target"]},Attribute="mass",Operation="add",
            Value=new(){Value=p.MassAdditionKilograms,Unit="kg"}});
        if(applyModifiers&&p.SignatureBonusPercent!=0)graph.Modifiers.Add(new(){Id=effect.Id+".signature",SourceId=effect.Id,Target=new(){Ids=["target"]},
            Attribute="signatureRadius",Operation="percent",Value=new(){Value=p.SignatureBonusPercent},StackingGroup="signature"});
        // Resolve final mass (including all mass effects) before the shared nonlinear propulsion formula.
        var mass=new AttributeEvaluator(graph).Evaluate("target/mass").Final.Value;
        var multiplier=Dogma.EvePropulsion.SpeedMultiplier(mass,p.Thrust,p.SpeedBonusPercent);
        if(applyModifiers)graph.Modifiers.Add(new(){Id=effect.Id+".speed",SourceId=effect.Id,Target=new(){Ids=["target"]},Attribute="maxSpeed",Operation="multiply",
            Value=new(){Value=multiplier},StackingGroup="propulsion_speed"});
        return [new(effect.Id,effect.AbilityId,p,mass,multiplier,Dogma.EvePropulsion.FactorFormula("module","ship"))];
    }
}
