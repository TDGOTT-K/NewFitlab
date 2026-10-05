namespace NEngine.Core;

/// <summary>Scenario-bound shape and closed fuel proof; production replay verifies every sampled pulse and energy event.</summary>
public static class BeamDoomsdayHistory
{
    static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){
        if(!ok)throw new EngineException("CHECKPOINT_BEAM_HISTORY","Beam source, pulse lifecycle, payment or closed fuel history differs.");
    }
    public static void Validate(WorldState world,WorldState initial){
        Need(world.BeamDoomsdayBindings is not null&&world.BeamDoomsdayFuel is not null&&world.BeamDoomsdayShots is not null
            &&world.ScriptExecutionOrigins is not null&&world.BeamDoomsdayShots.Count<=10000&&Wire.Hash(world.BeamDoomsdayBindings)==Wire.Hash(initial.BeamDoomsdayBindings));
        var fuel=Wire.Clone(initial.BeamDoomsdayFuel);long last=0;
        foreach(var shot in world.BeamDoomsdayShots){
            Need(shot is not null&&shot.SourceId is not null&&initial.BeamDoomsdayBindings.ContainsKey(shot.SourceId));
            var binding=initial.BeamDoomsdayBindings[shot.SourceId];var p=binding.Parameters;
            if(binding.DisruptiveInput is not null)
                Need(BeamDoomsdays.SiegeFailure(world with{NativeGraphBeforeSequence=shot.ActivationSequence},shot.SourceId) is null);
            Need(shot.ModuleId==binding.ModuleId&&shot.ActivationSequence>last&&shot.ActivationSequence<=world.EventSequence
                &&shot.Id=="beam:"+shot.ActivationSequence&&shot.Plan is not null&&shot.Plan.Geometry is not null&&shot.Plan.Geometry.Origin is not null&&shot.Plan.Geometry.AimPoint is not null);
            var plan=shot.Plan;Need(plan.StartedAtUs>=0&&plan.StartedAtUs<=world.TimeUs);
            BeamDoomsdayPulsePlan expected;
            try{expected=binding.Plan(plan.StartedAtUs,plan.Geometry.Origin,plan.Geometry.AimPoint,plan.Geometry.EndAimPoint);}
            catch(EngineException){throw new EngineException("CHECKPOINT_BEAM_HISTORY","Invalid retained beam geometry or clock.");}
            Need(Wire.Hash(plan)==Wire.Hash(expected)&&shot.ImmobileUntilUs-plan.StartedAtUs==p.ImmobilityDurationUs
                &&shot.RestrictedUntilUs-plan.StartedAtUs==p.NoJumpOrCloakDurationUs
                &&double.IsFinite(shot.Damage)&&shot.Damage>=0&&Wire.Hash(shot.Profile)==Wire.Hash(p.DamageAttributesHP)
                &&shot.PulsesIssued>=0&&shot.PulsesIssued<=plan.PulseCount);
            last=shot.ActivationSequence;
            var origin=shot.Origin;var source=initial.Ships.Single(s=>s.Id==shot.SourceId);
            Need(origin is not null&&origin.ActivationSequence==shot.ActivationSequence&&origin.TimeUs==plan.StartedAtUs
                &&origin.EntityId==shot.SourceId&&origin.AbilityId==shot.ModuleId&&origin.Team==source.Team
                &&world.ScriptExecutionOrigins.TryGetValue(shot.ActivationSequence,out var retained)&&retained==origin);
            var pay=shot.Payment;var stock=BattleFuelAccounts.HistoryStock(world,shot.SourceId,shot.ModuleId,shot.ActivationSequence,pay,p.FuelTypeId,fuel);
            Need(pay is not null&&pay.FuelTypeId==p.FuelTypeId&&pay.FuelPolicy==ModeResources.ExactFuel
                &&pay.SourcedFuelQuantity==p.FuelQuantity&&pay.ChargedFuelUnits==p.FuelQuantity&&pay.FuelBefore==stock
                &&pay.FuelAfter==stock-pay.ChargedFuelUnits&&pay.FuelAfter>=0
                &&double.IsFinite(pay.CapacitorBefore)&&double.IsFinite(pay.CapacitorAfter)&&pay.CapacitorBefore>=pay.CapacitorAfter&&pay.CapacitorAfter>=0);
            if(!BattleFuelAccounts.Shared(world,shot.SourceId))fuel[shot.SourceId][p.FuelTypeId]=pay.FuelAfter;
            if(shot.Status=="pending"){
                Need(world.TimeUs<plan.EndExclusiveUs&&shot.EndedAtUs is null&&shot.EndSequence is null&&shot.Reason is null
                    &&shot.PulsesIssued==PeriodicPulseSchedule.CountThrough(plan.FirstAtUs,plan.IntervalUs,plan.EndExclusiveUs,world.TimeUs));
            }else{
                Need(shot.Status is "completed" or "cancelled"&&shot.EndedAtUs>=plan.StartedAtUs&&shot.EndedAtUs<=plan.EndExclusiveUs
                    &&shot.EndedAtUs<=world.TimeUs&&shot.EndSequence>shot.ActivationSequence&&shot.EndSequence<=world.EventSequence);
                if(shot.Status=="completed")Need(shot.EndedAtUs==plan.EndExclusiveUs&&shot.PulsesIssued==plan.PulseCount&&shot.Reason=="PULSE_WINDOW_ENDED");
                else Need(shot.Reason is "SOURCE_UNAVAILABLE" or "MODULE_BURNED_OUT"
                    &&shot.PulsesIssued<=PeriodicPulseSchedule.CountThrough(plan.FirstAtUs,plan.IntervalUs,plan.EndExclusiveUs,shot.EndedAtUs!.Value));
            }
        }
        Need(Wire.Hash(fuel)==Wire.Hash(world.BeamDoomsdayFuel));
    }
}
