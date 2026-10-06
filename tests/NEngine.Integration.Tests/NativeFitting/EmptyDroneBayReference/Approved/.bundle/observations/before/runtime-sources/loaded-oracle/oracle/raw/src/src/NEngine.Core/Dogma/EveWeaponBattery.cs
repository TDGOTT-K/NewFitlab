using System.Text.Json.Serialization;
using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveWeaponSupply([property:JsonRequired] int Loaded,[property:JsonRequired] int Reserve,[property:JsonRequired] bool AutomaticReload);
public sealed record EveWeaponBatteryInput(EveDataBinding Source,string InputFitHash,string ActiveFitHash,
    AttributeObject Attributes,List<AbilityDefinition> Abilities,IReadOnlyDictionary<string,EveWeaponProjection> Weapons,
    IReadOnlyList<CapacitorConsumer> ActivationCosts,IReadOnlyDictionary<string,DogmaTrace> Inputs)
{
    public string RuleVersion=>EveWeaponBatteryAdapter.RuleVersion;
    public string Scope=>"all_online_loaded_weapons_fixed_cold_attributes_explicit_finite_supplies";
    public bool FullCombatSupported=>false;
    public string Limitations=>"Weapon inputs only; caller supplies ship, target, locking and navigation. Synthetic cycle/reload/flight scheduling; no dynamic fitting, booster expiry, heat, shared cargo or server collision timing.";
}

/// <summary>Compile the entire admitted weapon battery into the existing combat schema; no parallel damage formula.</summary>
public static class EveWeaponBatteryAdapter
{
    public const string RuleVersion="eve-weapon-battery-input-v7";
    public static EveWeaponBatteryInput Project(SdeStore store,EveFitRequest input,string objectId,IReadOnlyDictionary<string,EveWeaponSupply> supplies)
    {
        FittingCompiler.CheckId(objectId);
        var fit=Wire.Clone(input);var inputHash=Wire.Hash(fit);
        if(fit.Boosters.Count!=0||fit.Items.Any(i=>i.Overheated))
            throw new EngineException("WEAPON_BATTERY_DYNAMIC_UNSUPPORTED","Timed boosters and overheating need dynamic state; fixed cold inputs required.");
        var selected=fit.Items.Where(i=>i.Online&&i.ChargeTypeId is not null&&!EveDisruption.IsModule(store,i.TypeId)&&!EveSensorBoost.IsModule(store,i.TypeId)).Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        if(selected.Count==0||fit.Items.Any(i=>i.Active&&!selected.Contains(i.Id)))
            throw new EngineException("WEAPON_BATTERY_SELECTION","At least one loaded online weapon required; other modules must be inactive.");
        if(supplies is null||!selected.Order(StringComparer.Ordinal).SequenceEqual(supplies.Keys.Order(StringComparer.Ordinal)))
            throw new EngineException("WEAPON_BATTERY_SUPPLIES","Explicit supply settings must cover exactly all loaded online weapons.");
        fit=fit with{Items=fit.Items.Select(i=>i with{Active=selected.Contains(i.Id)}).ToList()};
        var calculator=new EveFitting(store);var active=calculator.Analyze(fit);
        var inactive=calculator.Analyze(fit with{Items=fit.Items.Select(i=>i with{Active=false}).ToList()});
        foreach(var result in new[]{active,inactive})
            if(!result.StaticCoverageComplete||result.Errors.Count!=0||result.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")||result.Capacitor is null)
                throw new EngineException("WEAPON_BATTERY_FIT_NOT_READY","Complete admitted static effects and valid fitting resources required.");
        RequireFixedAttributes(inactive,active,"WEAPON_BATTERY_DYNAMIC_UNSUPPORTED");
        return Compile(store,active,inputHash,objectId,supplies);
    }
    internal static void RequireFixedAttributes(EveFitAnalysis inactive,EveFitAnalysis active,string errorCode,IReadOnlySet<string>? allowedChanges=null)
    {
        bool SameTrace(string key){
            if(allowedChanges?.Contains(key)==true)return true;
            var a=inactive.Attributes.GetValueOrDefault(key);var b=active.Attributes.GetValueOrDefault(key);
            if(a is not null&&b is not null)return Wire.Hash(a)==Wire.Hash(b);
            var only=a??b!;
            return only.Origin=="declared_dogma_default"&&only.Value==only.BaseValue&&only.Steps.Count==0&&only.Dependencies.Count==0;
        }
        // Active admission can add an unmodified declared default; changed modifier graphs must reject.
        if(!inactive.Attributes.Keys.Union(active.Attributes.Keys).All(SameTrace))
            throw new EngineException(errorCode,"Activation changes static attributes; cannot flatten the fitting into fixed combat inputs.");
    }
    internal static EveWeaponBatteryInput Compile(SdeStore store,EveFitAnalysis active,string inputHash,string objectId,IReadOnlyDictionary<string,EveWeaponSupply> supplies,string? vortonPolicy=null,IReadOnlyDictionary<string,InstalledCrystal>? crystalInstallations=null,string? autoTargetingPolicy=null)
    {
        if(active.BombLaunchers.Count!=0)throw new EngineException("BOMB_BATTERY_UNSUPPORTED","Loaded bombs require their complete payload and reactivation adapter; ordinary weapon batteries cannot drop them.");
        if(active.Weapons.Values.Any(w=>w.Vorton is not null)&&vortonPolicy!=NativeVorton.Policy)throw new EngineException("NATIVE_VORTON_UNSUPPORTED","Standalone battery export has no native receiver policy; use battle assembly with an explicit native Vorton policy.");
        var selected=active.Weapons.Keys;
        if(supplies is null||!selected.Order(StringComparer.Ordinal).SequenceEqual(supplies.Keys.Order(StringComparer.Ordinal)))
            throw new EngineException("WEAPON_BATTERY_SUPPLIES","Explicit supply settings must cover exactly all loaded online weapons.");
        var attributes=new AttributeObject{Id=objectId,Kind="weaponBattery"};var abilities=new List<AbilityDefinition>();
        foreach(var id in selected.Order(StringComparer.Ordinal)){
            var weapon=active.Weapons[id];var supply=supplies[id];var reload=weapon.Reload;
            var automatic=NativeAutoTargeting.Group(SdeCompiler.Integer(store.Read("types",weapon.ChargeTypeId),"groupID"));
            if(automatic){
                if(autoTargetingPolicy!=NativeAutoTargeting.Policy)throw new EngineException("EVE_AUTO_TARGETING_RUNTIME_UNSUPPORTED","Automatic missile batteries require explicit native acquisition, scoped observations and complete recovery.");
                NativeAutoTargeting.ValidateSource(store,weapon.ChargeTypeId);
            }
            var crystal=weapon.Crystal?.FixedRuntimeSupported==true||crystalInstallations?.ContainsKey(id)==true;
            if(reload is null&&!crystal)throw new EngineException("WEAPON_BATTERY_RELOAD_UNSUPPORTED",id+": "+(weapon.Crystal?.RuntimeUnsupportedReason??weapon.ReloadUnsupportedReason));
            if(supply is null)throw new EngineException("WEAPON_BATTERY_SUPPLIES",id);
            if(crystal){
                if(supply.Loaded!=0||supply.Reserve!=0||supply.AutomaticReload)throw new EngineException("EVE_CRYSTAL_SUPPLIES","The installed non-wearing crystal is part of the fitting graph; consumable supply must be 0/0 with automatic reload disabled.");
            }else ReloadSystem.ValidateDefinition(new(reload!.MagazineCharges,checked((long)Math.Round(reload.ReloadSeconds*1e6)),supply.AutomaticReload),supply.Loaded,supply.Reserve);
            var activation=active.Capacitor!.Consumers.Single(c=>c.InstanceId==id);
            if(Math.Abs(activation.CycleSeconds-weapon.CycleSeconds)>1e-12*Math.Max(1,weapon.CycleSeconds))
                throw new EngineException("WEAPON_BATTERY_TIMING","Damage and capacitor cycle projections differ: "+id);
            string Add(string name,double value,string unit){
                var key=id+"."+name;attributes.Attributes.Add(key,new(unit,new(){Value=value,Unit=unit}));return objectId+"/"+key;
            }
            var stats=new Dictionary<string,string>{["damage"]=Add("damage",weapon.VolleyDamage,"hp"),["cycle"]=Add("cycle",weapon.CycleSeconds,"s"),
                ["capacitorCost"]=Add("capacitorCost",activation.CapacitorPerCycle,"gj")};
            TurretDefinition? turret=null;MissileApplicationDefinition? missile=null;VortonDefinition? vorton=null;string mechanism;
            if(weapon.Vorton is {} v){
                mechanism="vorton";stats["range"]=Add("optimal",v.OptimalMeters,"m");
                vorton=new(Add("arc",v.ArcRadiusMeters,"m"),v.MaximumSecondaryTargets,"all_other_ships",new(Add("explosionRadius",v.Application.ExplosionRadiusMeters,"m"),Add("explosionVelocity",v.Application.ExplosionVelocityMetersPerSecond,"m/s"),Add("exponent",v.Application.ReductionExponent,"scalar"))){NativeReceiverRequired=true};
            }else if(weapon.Turret is {} t){
                mechanism=weapon.Entropic is null?"direct":"spool";stats["range"]=Add("optimal",t.OptimalMeters,"m");
                turret=new(Add("tracking",t.Settings.Tracking,"scalar"),Add("resolution",t.Settings.SignatureResolutionMeters,"m"),Add("falloff",t.Settings.FalloffMeters,"m"));
            }else if(weapon.MissileApplication is {} m&&weapon.MissileFlight is {} flight){
                mechanism="missile";stats["range"]=Add("nominalPath",flight.NominalPathMeters,"m");
                stats["missileSignature"]=Add("signature",flight.SignatureRadiusMeters??throw new EngineException("MISSILE_SIGNATURE","Native missile signature required."),"m");
                stats["missileSpeed"]=Add("speed",flight.SpeedMetersPerSecond,"m/s");stats["missileHp"]=Add("hp",flight.Hitpoints,"hp");
                stats["flightLifetime"]=Add("lifetime",flight.LifetimeSeconds,"s");
                missile=new(Add("explosionRadius",m.ExplosionRadiusMeters,"m"),Add("explosionVelocity",m.ExplosionVelocityMetersPerSecond,"m/s"),Add("exponent",m.ReductionExponent,"scalar"));
            }else throw new EngineException("WEAPON_BATTERY_MECHANISM","Missing admitted weapon application inputs: "+id);
            var damage=weapon.Components;
            abilities.Add(new(){AutoTargetingPolicy=automatic?autoTargetingPolicy:null,Crystal=crystalInstallations?.GetValueOrDefault(id),Id=id,Mechanism=mechanism,Vorton=vorton,Stats=stats,Ammo=supply.Loaded,AmmoPerActivation=crystal?0:1,
                Spool=weapon.Entropic is {} e?new(Add("spoolStep",e.StepPercent,"scalar"),Add("spoolMaximum",e.MaximumBonusPercent,"scalar")):null,
                Reload=crystal?null:new(reload!.MagazineCharges,supply.Reserve,Add("reload",reload.ReloadSeconds,"s"),supply.AutomaticReload),Turret=turret,MissileApplication=missile,
                DamageProfile=new DamageProfile(damage["em"],damage["explosive"],damage["kinetic"],damage["thermal"]).Normalize()});
        }
        return new(new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion),
            inputHash,active.FitHash,attributes,abilities,active.Weapons,active.Capacitor!.Consumers.Where(c=>active.Weapons.ContainsKey(c.InstanceId)).ToArray(),active.Attributes);
    }
}
