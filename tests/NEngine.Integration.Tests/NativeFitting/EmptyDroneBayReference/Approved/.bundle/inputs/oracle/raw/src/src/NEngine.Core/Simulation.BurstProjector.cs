using System.Globalization;

namespace NEngine.Core;

public sealed partial class Simulation
{
    private void EmitBurstProjector(CombatEventKind kind,NativeBurstProjectorShot shot)
    {
        Emit(kind,shot.SourceId,entity:shot.Id,cause:shot.ActivationSequence.ToString(CultureInfo.InvariantCulture),reason:shot.Reason??NativeBurstProjector.Policy);
        Events[^1]=Events[^1] with{BurstProjector=Wire.Clone(shot)};
    }
    private void StartBurstProjector(ShipState ship,AbilityState ability,long sequence,ModeResourcePayment payment)
    {
        var p=Wire.Clone(NativeBurstProjector.Sample(World,ship,ability));
        var due=checked(World.TimeUs+p.WarningUs);
        var shot=new NativeBurstProjectorShot("burst-projector:"+sequence,ship.Id,ability.Id,sequence,ability.Activations,
            World.TimeUs,due,ability.ReadyAtUs,p.EffectDurationUs is long duration?checked(due+duration):null,
            ship.Position with{},ability.BeamAim! with{},p,payment,World.ScriptExecutionOrigins[sequence]){StartSequence=World.EventSequence+1};
        World.BurstProjectorShots.Add(shot);ability.Active=false;ability.Retry=null;
        EmitBurstProjector(CombatEventKind.BurstProjectorStarted,shot);
    }
    private void EndBurstProjector(NativeBurstProjectorShot shot,string reason,bool cancelled=false)
    {
        shot.Status=cancelled?"cancelled":"completed";shot.Reason=reason;shot.EndedAtUs=World.TimeUs;shot.EndSequence=World.EventSequence+1;
        EmitBurstProjector(CombatEventKind.BurstProjectorEnded,shot);
    }
    private void ResolveBurstProjectors(bool cancellationsOnly=false)
    {
        foreach(var shot in World.BurstProjectorShots.Where(s=>s.Status is "pending" or "resolved").OrderBy(s=>s.ActivationSequence)){
            if(shot.Status=="resolved"){
                if(shot.ExpiresAtUs<=World.TimeUs)EndBurstProjector(shot,"EXPIRED");
                continue;
            }
            var ship=World.Ships.Single(s=>s.Id==shot.SourceId);
            var failure=!DroneSystem.InSpace(ship)?"SOURCE_UNAVAILABLE":ModuleThermal.IsBurned(ship,shot.AbilityId)?"MODULE_BURNED_OUT":null;
            if(failure is not null){EndBurstProjector(shot,failure,true);continue;}
            if(cancellationsOnly||shot.ResolveAtUs>World.TimeUs)continue;
            if(shot.ResolveAtUs!=World.TimeUs)throw new EngineException("BURST_PROJECTOR_SCHEDULE","A warning-end boundary was skipped.");
            var parameters=shot.Parameters;
            var targets=World.Ships.Where(s=>s.Id!=shot.SourceId&&s.Drone is null&&s.Fighter is null&&s.Observatory is null
                &&DroneSystem.InSpace(s)&&!NativeCloaking.Hidden(s)&&!NativeJumpCloaking.Protected(s,World.TimeUs)
                &&(s.Position-shot.Center).Length()<=parameters.RadiusMeters).OrderBy(s=>s.Id,StringComparer.Ordinal).ToArray();
            shot.Recipients.AddRange(targets.Select(s=>s.Id));
            foreach(var target in targets){
                var signature=target.Capabilities?.SignatureRadiusMeters;
                var energy=parameters.NeutralizationGJ is double nominal&&signature is >0
                    ?nominal*Math.Min(1,signature.Value/parameters.SignatureReferenceMeters!.Value):(double?)null;
                var rejection=parameters.NeutralizationGJ is null?null:target.CapacitorRecharge is null?"CAPACITOR_DEFINITION_REQUIRED":signature is not >0?"TARGET_SIGNATURE_REQUIRED":energy<=0?"ZERO_NOMINAL_ENERGY":null;
                shot.Outcomes.Add(new(target.Id,target.Position with{},signature,energy,rejection));
            }
            shot.Status="resolved";shot.ResolveSequence=World.EventSequence+1;
            EmitBurstProjector(CombatEventKind.BurstProjectorResolved,shot);
            foreach(var (target,outcome) in targets.Zip(shot.Outcomes)){
                foreach(var payload in parameters.Effects){
                    var request=new EffectRequest(shot.SourceId,shot.AbilityId,target.Id,shot.ActivationSequence.ToString(CultureInfo.InvariantCulture),shot.ActivationOrdinal,parameters.RadiusMeters,payload){
                        BurstProjector=new(shot.Id,shot.ResolveSequence.Value),Ecm=payload.Ecm is {} ecm&&target.Capabilities?.SensorStrengths is {} sensors&&target.EcmReceiver is not null
                            ?EcmSystem.Calculate(World.TimeUs,ecm,sensors,EcmSystem.Receiver(target,target.Capabilities),target.EffectResistances.GetValueOrDefault(EffectChannel.Ecm),
                                target.EffectImmunities.Contains(EffectChannel.Ecm),shot.Center,target.Position,parameters.RadiusMeters,
                                target.Capabilities.Contributions.Where(e=>SensorStrength.Manages(e.Channel)).OrderBy(e=>e.EffectId,StringComparer.Ordinal).ToArray()):null};
                    if(payload.Ecm is not null&&request.Ecm is null){
                        var id=CommandBursts.EffectId(request.CauseId,payload.RuleId,target.Id,true);
                        var roll=new EffectRoll(id,0,DeterministicRandom.EffectSample(World.Seed,shot.SourceId,shot.AbilityId,shot.ActivationOrdinal,payload.RuleId,target.Id),false,"TARGET_ECM_RECEIVER_REQUIRED");
                        outcome.Rolls.Add(roll);Emit(CombatEventKind.EffectAttempted,shot.SourceId,target.Id,id,reason:roll.Rejection,cause:request.CauseId,roll:roll);
                        continue;
                    }
                    var applied=EffectSystem.Apply(World,request);outcome.Rolls.Add(applied);
                    Emit(CombatEventKind.EffectAttempted,request.SourceId,request.TargetId,applied.EffectId,reason:applied.Rejection,cause:request.CauseId,roll:applied);
                    if(applied.Applied)World.Effects[^1].StartEventSequence=Emit(CombatEventKind.EffectStarted,request.SourceId,request.TargetId,applied.EffectId,
                        World.Effects[^1].Percent,payload.Channel.ToString(),request.CauseId).Sequence;
                }
                if(parameters.NeutralizationGJ is not null&&outcome.Reason is null){
                    var result=EnergySystem.Resolve(World,new(shot.SourceId,target.Id,shot.AbilityId,shot.ActivationSequence.ToString(CultureInfo.InvariantCulture),
                        new("neutralize","always",outcome.RequestedEnergyGJ!.Value))) with{Scope=NativeBurstProjector.EnergyScope};
                    outcome.Energy=result;
                    Emit(CombatEventKind.EnergyResolved,shot.SourceId,target.Id,shot.AbilityId,result.Applied,result.Reason,result.CauseId,energy:result);
                }
            }
            if(parameters.EffectDurationUs is null)EndBurstProjector(shot,"DELIVERED");
            ReconcileEffectsAndLocks();
        }
    }
}
