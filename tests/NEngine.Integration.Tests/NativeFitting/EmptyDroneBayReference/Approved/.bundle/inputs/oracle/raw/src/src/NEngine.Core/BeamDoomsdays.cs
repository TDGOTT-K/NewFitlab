using NEngine.Core.Dogma;
using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record BeamDoomsdayExperiment(string Policy,Dictionary<int,long> Fuel)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? ReceiverPolicy {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? ReceiverWarpPolicy {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public double? ExperimentalHalfAngleDegrees {get;init;}
}
public sealed record BeamDoomsdayBinding(EveBeamDoomsdayInput? Input,BeamDoomsdayExperiment Experiment)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public EveConeDoomsdayInput? ConeInput {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public EveDisruptiveLanceInput? DisruptiveInput {get;init;}
    [JsonIgnore] public string ModuleId=>Input?.ModuleId??ConeInput?.ModuleId??DisruptiveInput!.ModuleId;
    [JsonIgnore] public string Family=>Input?.Family??ConeInput?.Family??DisruptiveInput!.Family;
    [JsonIgnore] public IPulsedDoomsdayParameters Parameters=>(IPulsedDoomsdayParameters?)Input?.Parameters??(IPulsedDoomsdayParameters?)ConeInput?.Parameters??DisruptiveInput!.Parameters;
    public void Validate(){
        if(new object?[]{Input,ConeInput,DisruptiveInput}.Count(x=>x is not null)!=1||Experiment is null||Input is {Parameters:null}||ConeInput is {Parameters:null}||DisruptiveInput is {Parameters:null})
            throw new EngineException("BEAM_BINDING","Exactly one typed pulsed source and an experiment required.");
        if(Experiment.ReceiverPolicy is not null&&(DisruptiveInput is null||Experiment.ReceiverPolicy!=PulsedReceiverEffects.Policy))
            throw new EngineException("PULSED_RECEIVER_POLICY","Explicit disruptive historical receiver experiment required.");
        if(Experiment.ReceiverWarpPolicy is not null&&(Experiment.ReceiverPolicy!=PulsedReceiverEffects.Policy||Experiment.ReceiverWarpPolicy!=PulsedReceiverEffects.WarpPolicy))
            throw new EngineException("PULSED_RECEIVER_WARP_POLICY","Explicit recipient lifecycle and warp-entry policy required.");
        if(DisruptiveInput is {} disruptive){
            if(disruptive.TypeId is <77398 or >77401||disruptive.EffectId!=11691||disruptive.Family!="disruptive_lance"
                ||!disruptive.RequiresActiveSiegeModule||!disruptive.FittedDisallowCloaking||Experiment.Policy!=(Experiment.ReceiverPolicy is null?BeamDoomsdays.DisruptiveDevelopmentPolicy:BeamDoomsdays.DisruptiveReceiverDevelopmentPolicy)||Experiment.ExperimentalHalfAngleDegrees is not null)
                throw new EngineException("DISRUPTIVE_POLICY","Explicit damage-only development policy and native disruptive source required; receiver effects are not implemented.");
        }else if(ConeInput is {} cone){
            if(cone.TypeId!=40633||cone.EffectId!=6473||cone.Family!="cone"||Experiment.Policy!=BeamDoomsdays.ConePolicy||Experiment.ExperimentalHalfAngleDegrees is not double angle)
                throw new EngineException("CONE_POLICY","Cone source and explicit experimental angle policy required.");
            _=ConeGeometry.Direction(new(Vec3.Zero,new(1,0,0),cone.Parameters.SourceRangeMeters,angle));
        }else if(Input!.Family is not("lance" or "reaper")||Experiment.Policy!=BeamDoomsdays.Policy||Experiment.ExperimentalHalfAngleDegrees is not null)
            throw new EngineException("BEAM_POLICY","Lance/reaper source and policy without a cone angle required.");
    }
    public BeamGeometryDefinition Geometry(Vec3 origin,Vec3 aim,Vec3? end)=>new(Family,origin,aim,end,Parameters.SourceRangeMeters,Input?.Parameters.DamageRadiusMeters??DisruptiveInput?.Parameters.DamageRadiusMeters){ExperimentalHalfAngleDegrees=Experiment.ExperimentalHalfAngleDegrees};
    public BeamDoomsdayPulsePlan Plan(long time,Vec3 origin,Vec3 aim,Vec3? end)=>BeamDoomsdayPreview.Plan(Family,time,Parameters.WarningDurationUs,Parameters.DamageDurationUs,Parameters.DamageCycleTimeUs,Geometry(origin,aim,end));
}
public sealed record BeamDoomsdayShot(string Id,string SourceId,string ModuleId,long ActivationSequence,BeamDoomsdayPulsePlan Plan,
    long ImmobileUntilUs,long RestrictedUntilUs,double Damage,DamageProfile Profile,ModeResourcePayment Payment,ScriptExecutionOrigin Origin)
{
    public long PulsesIssued {get;set;}
    public string Status {get;set;}="pending";
    public long? EndedAtUs {get;set;}
    public long? EndSequence {get;set;}
    public string? Reason {get;set;}
}
public sealed record BeamReceiverSample(string EntityId,bool Inside,double? SignatureMeters,double? RequestedAmount,string? Reason);
public sealed record BeamDoomsdayDelivery(string ShotId,long? PulseOrdinal,string Kind,IReadOnlyList<BeamReceiverSample> Receivers);
public sealed record BeamDoomsdayView(string ShipId,string ModuleId,string Policy,string Family,EveBeamDoomsdayParameters? Parameters,Dictionary<int,long> Fuel,int OmittedShots,IReadOnlyList<BeamDoomsdayShot> RecentShots)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? ReceiverWarpPolicy {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? ReceiverPolicy {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public bool? RemoteAssistanceImpedanceSupported=>DisruptiveParameters is null?null:ReceiverPolicy==PulsedReceiverEffects.Policy;
    public long? ImmobileUntilUs {get;init;}
    public long? RestrictedUntilUs {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public EveConeDoomsdayParameters? ConeParameters {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public double? ExperimentalHalfAngleDegrees {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public EveDisruptiveLanceParameters? DisruptiveParameters {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public bool? ReceiverDisruptionSupported=>DisruptiveParameters is null?null:false;
    public bool NativeRulesVerified=>false;
    public bool CheckpointRecoverySupported=>true;
}
public static class BeamDoomsdays
{
    public const string DisruptiveReceiverDevelopmentPolicy="disruptive-siege-at-payment-persist-paid-pulses-receiver-experiment-development-v2";
    public const string DisruptiveDevelopmentPolicy="disruptive-siege-at-payment-persist-paid-pulses-no-receiver-effects-development-v1";
    public const string ConePolicy="cone-explicit-angle-anchored-pulses-linear-signature-shared-neut-closed-fuel-experiment-v1";
    public const string Policy="beam-anchored-pulses-linear-signature-shared-neut-closed-fuel-experiment-v1";
    public static double Applied(double amount,double signature,double reference)=>DoomsdayEnergyWaves.Applied(amount,signature,reference);
    public static void Initialize(WorldState w,Scenario scene){
        foreach(var s in scene.Ships){
            if(s.BeamDoomsday is not {} b){if(s.Abilities.Any(a=>a.Mechanism=="beamDoomsday"))throw new EngineException("BEAM_BINDING","Beam source binding required.");continue;}
            b.Validate();var p=b.Parameters;
            if(b.Experiment.Fuel is null||b.Experiment.Fuel.Any(k=>k.Key!=p.FuelTypeId||k.Value is <0 or >1_000_000_000)
                ||s.Abilities.Count(a=>a.Mechanism=="beamDoomsday")!=1||!s.Abilities.Any(a=>a.Mechanism=="beamDoomsday"&&a.Id==b.ModuleId)||p.EnergyNeutralizationResistanceAttributeId!=2045)
                throw new EngineException("BEAM_BINDING","Explicit native beam, reviewed energy receiver attribute and closed fuel experiment required.");
            w.BeamDoomsdayBindings.Add(s.Id,Wire.Clone(b));w.BeamDoomsdayFuel.Add(s.Id,new(b.Experiment.Fuel));
        }
    }
    public static string? CommandFailure(WorldState w,ShipState ship,AbilityState? a,Intent i){
        if(a?.Mechanism!="beamDoomsday")return null;
        if(i.Kind=="DeactivateAbility"&&w.BeamDoomsdayShots.Any(s=>s.SourceId==ship.Id&&s.Status=="pending"))return "BEAM_PAID_SHOT_NOT_CANCELLABLE";
        if(i.Kind!="ActivateAbility")return null;
        if(a.ReadyAtUs>w.TimeUs)return "BEAM_COOLDOWN";
        if(SiegeFailure(w,ship.Id) is string siegeFailure)return siegeFailure;
        if(i.TargetId is not null)return "BEAM_POINT_TARGET_REQUIRED";
        if(i.AimPoint is null)return "BEAM_AIM_POINT_REQUIRED";
        try{var b=w.BeamDoomsdayBindings[ship.Id];BeamGeometry.Validate(b.Geometry(ship.Position,i.AimPoint,i.EndAimPoint));}
        catch(EngineException e){return e.Code;}
        return null;
    }
    public static string? SiegeFailure(WorldState w,string shipId)=>w.BeamDoomsdayBindings.GetValueOrDefault(shipId)?.DisruptiveInput is not null
        &&NativeModeRequirements.Query(w,shipId,NativeModeRequirements.SiegeEffectId).State!="satisfied"?"DISRUPTIVE_ACTIVE_SIEGE_REQUIRED":null;
    public static string? ActivationFailure(WorldState w,ShipState ship,AbilityState a){
        if(SiegeFailure(w,ship.Id) is string siegeFailure)return siegeFailure;
        if(WarpEntry.Pending(w,ship.Id) is not null||w.ShipJumps.Any(j=>j.SourceId==ship.Id&&j.Status=="preparing"))return "BEAM_SOURCE_TRAVEL_PENDING";
        if(w.BeamDoomsdayShots.Count>=10000)return "BEAM_HISTORY_BUDGET";
        if(a.BeamAim is null)return "BEAM_AIM_POINT_REQUIRED";
        try{var b=w.BeamDoomsdayBindings[ship.Id];_=b.Plan(w.TimeUs,ship.Position,a.BeamAim,a.BeamEndAim);}catch(EngineException e){return e.Code;}
        return null;
    }
    public static IReadOnlyList<BeamDoomsdayView> Observe(WorldState w,string team)=>w.BeamDoomsdayBindings.Where(p=>w.Ships.Single(s=>s.Id==p.Key).Team==team).OrderBy(p=>p.Key,StringComparer.Ordinal)
        .Select(p=>{var shots=w.BeamDoomsdayShots.Where(s=>s.SourceId==p.Key).ToArray();return new BeamDoomsdayView(p.Key,p.Value.ModuleId,p.Value.Experiment.Policy,p.Value.Family,p.Value.Input?.Parameters,new(BattleFuelAccounts.Balance(w,p.Key,p.Value.ModuleId,w.BeamDoomsdayFuel.GetValueOrDefault(p.Key)??[])),Math.Max(0,shots.Length-64),shots.TakeLast(64).Select(Wire.Clone).ToArray()){ReceiverWarpPolicy=p.Value.Experiment.ReceiverWarpPolicy,ReceiverPolicy=p.Value.Experiment.ReceiverPolicy,ConeParameters=p.Value.ConeInput?.Parameters,DisruptiveParameters=p.Value.DisruptiveInput?.Parameters,ExperimentalHalfAngleDegrees=p.Value.Experiment.ExperimentalHalfAngleDegrees,ImmobileUntilUs=shots.Select(s=>(long?)s.ImmobileUntilUs).Max(),RestrictedUntilUs=shots.Select(s=>(long?)s.RestrictedUntilUs).Max()};}).ToArray();
}
