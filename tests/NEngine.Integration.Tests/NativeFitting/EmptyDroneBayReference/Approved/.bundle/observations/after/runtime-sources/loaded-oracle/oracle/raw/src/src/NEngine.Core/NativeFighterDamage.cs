using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeFighterWeaponSample(double PerMemberDamage,long CycleUs,double RangeMeters,FighterAttackSettings Application);
/// <summary>Live carrier weapon values, sampled through the authoritative fitting projectors.</summary>
public static class NativeFighterDamage
{
    public const string Policy="live_carrier_primary_and_rocket_damage_v1";
    public const string WeaponPolicy="live_carrier_primary_and_rocket_weapons_v2";
    public static bool SamplesWeapons(string policy)=>policy is WeaponPolicy or NativeFighterMotion.Policy or FighterShieldSystem.CarrierPolicy;
    public static bool Allows(string policy,int attribute)=>(policy is Policy or WeaponPolicy or NativeFighterMotion.Policy or FighterShieldSystem.CarrierPolicy)
        &&(attribute is 2226 or 2130||SamplesWeapons(policy)&&(attribute is 2233 or 2234 or 2235 or 2236 or 2237 or 2182 or 2149 or 2125 or 2126)
            ||NativeFighterMotion.Enabled(policy)&&attribute is 37 or 4 or 70 or 552
            ||policy==FighterShieldSystem.CarrierPolicy&&attribute is 263 or 479);
    public static Dictionary<string,NativeFighterWeaponSample>? Query(WorldState world,ShipState ship){
        if(!world.NativeFighters.TryGetValue(ship.Id,out var binding)||binding.Experiment.CarrierUpdates!=Policy&&!SamplesWeapons(binding.Experiment.CarrierUpdates))return null;
        var owner=world.Ships.Single(s=>s.Id==binding.OwnerId);
        var current=new DogmaEvaluator(NativeDroneRuntime.CarrierGraph(world,owner));
        var item="fighter."+binding.Roster.Id;var result=new Dictionary<string,NativeFighterWeaponSample>();
        foreach(var a in ship.Abilities.Where(a=>a.Id is "primary" or "rockets")){
            if(a.Id=="primary"){
                var p=NativeFighterRuntime.ProjectPrimary(binding,current);
                result.Add(a.Id,new(p.PerMemberVolleyDamage,checked((long)Math.Round(p.CycleSeconds*1e6)),p.OptimalMeters,p.PrimaryApplication));
            }else{
                var effect=binding.Tackle.Records.Single(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id==6431).Row;
                var p=EveFighterRockets.Project(binding.Snapshot,binding.Roster,binding.AbilityMetadata,effect,current);
                result.Add(a.Id,new(p.PerMemberDamage.Total,checked((long)Math.Round(p.CycleSeconds*1e6)),p.RangeMeters,new(p.Application,0)));
            }
        }
        foreach(var p in result.Values)if(!double.IsFinite(p.PerMemberDamage)||p.PerMemberDamage is <0 or >1e9||p.CycleUs is <1000 or >3600_000_000L||!double.IsFinite(p.RangeMeters)||p.RangeMeters is <0 or >1e9)
            throw new EngineException("NATIVE_FIGHTER_WEAPON","Live weapon values exceed runtime bounds.");
        return result;
    }
    public static double At(WorldState world,ShipState ship,AbilityState ability,long sequence){
        return AtWeapon(world,ship,ability,sequence)?.PerMemberDamage??ability.Damage;
    }
    public static NativeFighterWeaponSample? AtWeapon(WorldState world,ShipState ship,AbilityState ability,long sequence){
        if(!world.NativeFighters.TryGetValue(ship.Id,out var binding)||binding.Experiment.CarrierUpdates!=Policy&&!SamplesWeapons(binding.Experiment.CarrierUpdates))return null;
        var history=NativeDroneRuntime.Historical(world,sequence);
        var historicalShip=history.Ships.Single(s=>s.Id==ship.Id);
        NativeFighterRuntime.ValidateCurrent(history,historicalShip);
        return Query(history,historicalShip)?.GetValueOrDefault(ability.Id);
    }
    public static double Sample(ShipState ship,AbilityState ability)=>ship.Capabilities?.Abilities[ability.Id].FighterPerMemberDamage??ability.Damage;
}
