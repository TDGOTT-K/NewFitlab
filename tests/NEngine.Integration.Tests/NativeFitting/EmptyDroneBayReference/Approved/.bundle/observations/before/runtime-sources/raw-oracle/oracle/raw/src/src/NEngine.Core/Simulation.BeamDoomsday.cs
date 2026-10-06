namespace NEngine.Core;

public sealed partial class Simulation
{
    private void StartBeamDoomsday(ShipState ship,AbilityState a,long sequence,ModeResourcePayment payment,double damage,List<EnergyRequest> energy){
        var b=World.BeamDoomsdayBindings[ship.Id];var p=b.Parameters;
        var plan=b.Plan(World.TimeUs,ship.Position,a.BeamAim!,a.BeamEndAim);
        var shot=new BeamDoomsdayShot("beam:"+sequence,ship.Id,a.Id,sequence,plan,checked(World.TimeUs+p.ImmobilityDurationUs),checked(World.TimeUs+p.NoJumpOrCloakDurationUs),damage,p.DamageAttributesHP,payment,World.ScriptExecutionOrigins[sequence]);
        World.BeamDoomsdayShots.Add(shot);a.Active=false;a.Retry=null;
        ClearNavigation(ship,"DOOMSDAY_IMMOBILE");ship.CommandedVelocity=Vec3.Zero;MotionSystem.Stop(ship,World.TimeUs);
        EmitBeam(CombatEventKind.BeamDoomsdayStarted,shot);
        var wave=DoomsdayEnergyWaves.Capture(World,ship,a.Id,sequence,p.EnergyNeutralizationRadiusMeters,p.EnergyNeutralizationAmountGJ,p.EnergyNeutralizationSignatureRadiusMeters);
        energy.AddRange(wave.Requests);
        EmitBeam(CombatEventKind.BeamDoomsdayEnergyWave,shot,new(shot.Id,null,"activation_energy_wave",wave.Receivers));
    }
    private string? BeamReceiverFailure(ShipState target,bool energy)=>DoomsdayEnergyWaves.ReceiverFailure(World,target,energy);
    private void EmitBeam(CombatEventKind kind,BeamDoomsdayShot shot,BeamDoomsdayDelivery? delivery=null){
        Emit(kind,shot.SourceId,entity:shot.Id,reason:shot.Reason,cause:shot.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Events[^1]=Events[^1] with{BeamDoomsday=Wire.Clone(shot),BeamDelivery=delivery};
    }
    private IReadOnlyList<DamageRequest> ResolveBeamDoomsdays(bool cancellationsOnly=false){
        var damage=new List<DamageRequest>();
        foreach(var shot in World.BeamDoomsdayShots.Where(s=>s.Status=="pending").OrderBy(s=>s.ActivationSequence)){
            var ship=World.Ships.Single(s=>s.Id==shot.SourceId);
            var reason=!DroneSystem.InSpace(ship)?"SOURCE_UNAVAILABLE":ModuleThermal.IsBurned(ship,shot.ModuleId)?"MODULE_BURNED_OUT":null;
            if(reason is null&&cancellationsOnly)continue;
            if(reason is not null||World.TimeUs>=shot.Plan.EndExclusiveUs){shot.Status=reason is null?"completed":"cancelled";shot.Reason=reason??"PULSE_WINDOW_ENDED";shot.EndedAtUs=World.TimeUs;shot.EndSequence=World.EventSequence+1;EmitBeam(CombatEventKind.BeamDoomsdayEnded,shot);continue;}
            var due=PeriodicPulseSchedule.Next(shot.Plan.FirstAtUs,shot.Plan.IntervalUs,shot.Plan.EndExclusiveUs,shot.PulsesIssued);
            if(due is null||due>World.TimeUs)continue;
            if(due!=World.TimeUs)throw new EngineException("BEAM_SCHEDULE","Simulation skipped a beam pulse boundary.");
            var fraction=(double)(World.TimeUs-shot.Plan.FirstAtUs)/shot.Plan.DamageDurationUs;var p=World.BeamDoomsdayBindings[shot.SourceId].Parameters;
            var rows=new List<BeamReceiverSample>();
            foreach(var target in World.Ships.Where(s=>s.Id!=ship.Id&&DroneSystem.InSpace(s)).OrderBy(s=>s.Id,StringComparer.Ordinal)){
                var inside=BeamGeometry.Intersect(shot.Plan.Geometry,fraction,new(target.Id,target.Position)).Inside;
                var failure=BeamReceiverFailure(target,false);var signature=target.Capabilities?.SignatureRadiusMeters;double? amount=null;
                if(!inside)failure="OUTSIDE_BEAM";
                else if(failure is null){amount=BeamDoomsdays.Applied(shot.Damage,signature!.Value,p.DamageSignatureRadiusMeters);damage.Add(new(ship.Id,target.Id,amount.Value,shot.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture),shot.Profile));}
                rows.Add(new(target.Id,inside,signature,amount,failure));
            }
            var ordinal=shot.PulsesIssued++;EmitBeam(CombatEventKind.BeamDoomsdayPulse,shot,new(shot.Id,ordinal,"damage_submitted_before_resistance",rows));
            var effects=PulsedReceiverEffects.Requests(World,shot,ordinal,World.EventSequence,rows).ToArray();
            if(effects.Length!=0){ApplyEffectRequests(effects);ReconcileEffectsAndLocks();}
        }
        return damage;
    }
}
