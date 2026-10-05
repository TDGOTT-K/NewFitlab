using NEngine.Core.Dogma;
using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record NativeFighterRocketExperiment(string Policy,[property:JsonRequired] int LoadedCharges,[property:JsonRequired] int ReserveCharges);
public static class NativeFighterRockets
{
    public const string Policy="instant_rocket_squadron_charge_finite_rearm_experiment_v1";
    public static bool Valid(NativeFighterRocketExperiment? p)=>p is not null&&p.Policy==Policy&&p.LoadedCharges is >=0 and <=100000&&p.ReserveCharges is >=0 and <=100000;
    public static (AbilityDefinition Ability,FighterRearmSettings Rearm) Build(NativeFighterBinding binding,Func<string,double,string,string> value)
    {
        var policy=binding.Experiment.Rockets;
        if(!Valid(policy))throw new EngineException("NATIVE_FIGHTER_ROCKET_POLICY","Explicit instantaneous application, one charge per squadron activation and finite docked rearm policy required.");
        var record=binding.Tackle.Records.SingleOrDefault(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id==6431)
            ??throw new EngineException("NATIVE_FIGHTER_ROCKET_SOURCE","Retained rocket effect required.");
        var input=EveFighterRockets.Project(binding.Snapshot,binding.Roster,binding.AbilityMetadata,record.Row);
        if(policy!.LoadedCharges>input.Charges)throw new EngineException("NATIVE_FIGHTER_ROCKET_CHARGES","Loaded squadron charges exceed source capacity.");
        var damage=input.PerMemberDamage;var application=input.Application;
        return(new(){Id="rockets",Mechanism="fighterAttack",Ammo=policy.LoadedCharges,AmmoPerActivation=1,FighterAbility=new(0),
            DamageProfile=new(damage.Em,damage.Explosive,damage.Kinetic,damage.Thermal),
            Stats=new(){["damage"]=value("rockets.damage",damage.Total,"hp"),["cycle"]=value("rockets.cycle",input.CycleSeconds,"s"),
                ["range"]=value("rockets.range",input.RangeMeters,"m"),["capacitorCost"]=value("rockets.cost",0,"gj")},
            FighterAttack=new(new(value("rockets.radius",application.ExplosionRadiusMeters,"m"),value("rockets.velocity",application.ExplosionVelocityMetersPerSecond,"m/s"),
                value("rockets.exponent",application.ReductionExponent,"scalar")),value("rockets.falloff",0,"m"))},
            new(input.Charges,policy.ReserveCharges,checked((long)Math.Round(input.SourceRearmTimeSeconds*1e6))));
    }
    public static bool Manages(WorldState w,ShipState ship,AbilityState ability)=>ability.Id=="rockets"&&w.NativeFighters.GetValueOrDefault(ship.Id)?.Experiment.Policy==NativeFighterRuntime.RocketPolicy;
    public static string? Failure(WorldState w,ShipState ship,AbilityState ability,ShipState? target,double range)
        =>Manages(w,ship,ability)&&target is not null&&(target.Position-ship.Position).Length()>range?"OUT_OF_RANGE":null;
}
