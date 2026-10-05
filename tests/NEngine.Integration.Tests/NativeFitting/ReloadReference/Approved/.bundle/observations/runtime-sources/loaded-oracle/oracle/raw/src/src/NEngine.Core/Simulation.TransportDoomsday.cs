namespace NEngine.Core;

public sealed partial class Simulation
{
    private void StartTransportDoomsday(ShipState ship,AbilityState a,long sequence,ModeResourcePayment payment,List<EnergyRequest> energy){
        var b=World.TransportDoomsdayBindings[ship.Id];var p=b.Input.Parameters;
        var shot=new TransportDoomsdayShot("transport:"+sequence,ship.Id,a.Id,sequence,b.Plan(World.TimeUs,ship.Position,a.BeamAim!,a.BeamEndAim!),
            checked(World.TimeUs+p.ImmobilityDurationUs),checked(World.TimeUs+p.NoJumpOrCloakDurationUs),payment,World.ScriptExecutionOrigins[sequence]);
        World.TransportDoomsdayShots.Add(shot);a.Active=false;a.Retry=null;
        ClearNavigation(ship,"DOOMSDAY_IMMOBILE");ship.CommandedVelocity=Vec3.Zero;MotionSystem.Stop(ship,World.TimeUs);
        EmitTransport(CombatEventKind.TransportDoomsdayStarted,shot);
        var wave=DoomsdayEnergyWaves.Capture(World,ship,a.Id,sequence,p.EnergyNeutralizationRadiusMeters,p.EnergyNeutralizationAmountGJ,p.EnergyNeutralizationSignatureRadiusMeters);
        energy.AddRange(wave.Requests);
        EmitTransport(CombatEventKind.TransportDoomsdayEnergyWave,shot,new(shot.Id,null,"activation_energy_wave",wave.Receivers));
    }
    private void EmitTransport(CombatEventKind kind,TransportDoomsdayShot shot,BeamDoomsdayDelivery? wave=null){
        Emit(kind,shot.SourceId,entity:shot.Id,reason:shot.Reason,cause:shot.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Events[^1]=Events[^1] with{TransportDoomsday=Wire.Clone(shot),TransportEnergyWave=wave};
    }
    private void ResolveTransportDoomsdays(bool cancellationsOnly=false){
        var changed=false;
        foreach(var shot in World.TransportDoomsdayShots.Where(s=>s.Status=="pending").OrderBy(s=>s.ActivationSequence)){
            var source=World.Ships.Single(s=>s.Id==shot.SourceId);
            var failure=!DroneSystem.InSpace(source)?"SOURCE_UNAVAILABLE":ModuleThermal.IsBurned(source,shot.ModuleId)?"MODULE_BURNED_OUT":null;
            if(failure is null&&(cancellationsOnly||World.TimeUs<shot.Plan.ExperimentalResolveAtUs))continue;
            if(failure is null){
                if(World.TimeUs!=shot.Plan.ExperimentalResolveAtUs)throw new EngineException("TRANSPORT_SCHEDULE","Skipped transport boundary.");
                var binding=World.TransportDoomsdayBindings[source.Id];var snapshot=TransportWorldReceivers.Capture(World,binding.Input);
                var previews=snapshot.Receivers.Chunk(256).SelectMany(batch=>TransportDoomsdayPreview.Select(shot.Plan,source.Id,binding.Input.DescribedCapitalWarpRestrictionDurationUs,
                    batch.Select(r=>new TransportReceiverSample(r.EntityId,r.PositionMeters,r.VelocityMetersPerSecond,r.Classification)).ToArray())).ToDictionary(r=>r.EntityId);
                var rows=new List<TransportReceiverOutcome>();
                foreach(var r in snapshot.Receivers){
                    var preview=previews[r.EntityId];var reason=r.AvailabilityReason??preview.ReasonCode;
                    var target=World.Ships.Single(s=>s.Id==r.EntityId);
                    if(reason=="EXPERIMENTAL_TRANSPORT_PLANNED"&&Doomsdays.Immobile(World,r.EntityId))reason="TRANSPORT_RECEIVER_IMMOBILE";
                    var move=reason=="EXPERIMENTAL_TRANSPORT_PLANNED";
                    long? until=reason=="CAPITAL_NOT_TRANSPORTED"?checked(World.TimeUs+binding.Input.DescribedCapitalWarpRestrictionDurationUs):null;
                    if(move){ClearNavigation(target,"TRANSPORT_DOOMSDAY");DiscreteDisplacements.Reanchor(target,preview.ProposedAfterMeters!,World.TimeUs);}
                    rows.Add(new(r.EntityId,r.EntityKind,r.Classification,r.ClassificationReason,preview.Inside,move,move?"EXPERIMENTAL_TRANSPORT_APPLIED":reason,
                        r.PositionMeters,move?preview.ProposedAfterMeters:null,r.VelocityMetersPerSecond,until));
                }
                shot.Receivers=rows;changed=true;
            }
            shot.Status=failure is null?"completed":"cancelled";shot.Reason=failure??"TRANSPORT_RESOLVED";
            shot.EndedAtUs=World.TimeUs;shot.EndSequence=World.EventSequence+1;
            EmitTransport(CombatEventKind.TransportDoomsdayEnded,shot);
            InterdictionEmitters.RecordDisplacements(World,DiscreteDisplacements.FromTransport(shot));
        }
        if(changed)ReconcileEffectsAndLocks();
    }
}
