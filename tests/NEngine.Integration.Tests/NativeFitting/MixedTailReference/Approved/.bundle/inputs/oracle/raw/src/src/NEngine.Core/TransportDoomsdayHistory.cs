namespace NEngine.Core;

/// <summary>Scenario-bound shape and closed fuel proof; mandatory production replay authenticates sampling and physical causes.</summary>
public static class TransportDoomsdayHistory
{
    static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){
        if(!ok)throw new EngineException("CHECKPOINT_TRANSPORT_HISTORY","Transport source, payment, geometry, recipients or lifecycle differs.");
    }
    public static void Validate(WorldState world,WorldState initial){
        Need(world.TransportDoomsdayBindings is not null&&world.TransportDoomsdayFuel is not null&&world.TransportDoomsdayShots is not null
            &&world.ScriptExecutionOrigins is not null&&world.TransportDoomsdayShots.Count<=10000
            &&Wire.Hash(world.TransportDoomsdayBindings)==Wire.Hash(initial.TransportDoomsdayBindings));
        var fuel=Wire.Clone(initial.TransportDoomsdayFuel);long last=0;
        foreach(var shot in world.TransportDoomsdayShots){
            Need(shot is not null&&shot.SourceId is not null&&initial.TransportDoomsdayBindings.ContainsKey(shot.SourceId));
            var binding=initial.TransportDoomsdayBindings[shot.SourceId];var p=binding.Input.Parameters;
            Need(shot.ModuleId==binding.Input.ModuleId&&shot.ActivationSequence>last&&shot.ActivationSequence<=world.EventSequence
                &&shot.Id=="transport:"+shot.ActivationSequence&&shot.Plan is not null&&shot.Plan.Geometry is not null);
            var plan=shot.Plan;Need(plan.StartedAtUs>=0&&plan.StartedAtUs<=world.TimeUs);
            TransportPlan expected;
            try{expected=binding.Plan(plan.StartedAtUs,plan.Geometry.SourcePositionMeters,plan.Geometry.EntranceMeters,plan.Geometry.ExitMeters);}
            catch(EngineException){throw new EngineException("CHECKPOINT_TRANSPORT_HISTORY","Invalid retained transport geometry or clock.");}
            Need(Wire.Hash(plan)==Wire.Hash(expected)&&shot.ImmobileUntilUs-plan.StartedAtUs==p.ImmobilityDurationUs
                &&shot.RestrictedUntilUs-plan.StartedAtUs==p.NoJumpOrCloakDurationUs);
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
            Need(shot.Receivers is not null);
            if(shot.Status=="pending"){
                Need(world.TimeUs<plan.ExperimentalResolveAtUs&&shot.EndedAtUs is null&&shot.EndSequence is null&&shot.Reason is null&&shot.Receivers.Count==0);
                continue;
            }
            Need(shot.Status is "completed" or "cancelled"&&shot.EndedAtUs>=plan.StartedAtUs&&shot.EndedAtUs<=plan.ExperimentalResolveAtUs
                &&shot.EndedAtUs<=world.TimeUs&&shot.EndSequence>shot.ActivationSequence&&shot.EndSequence<=world.EventSequence);
            if(shot.Status=="cancelled"){
                Need(shot.Reason is "SOURCE_UNAVAILABLE" or "MODULE_BURNED_OUT"&&shot.Receivers.Count==0);continue;
            }
            Need(shot.EndedAtUs==plan.ExperimentalResolveAtUs&&shot.Reason=="TRANSPORT_RESOLVED"
                &&shot.Receivers.All(r=>r is not null&&r.EntityId is not null&&Enum.IsDefined(r.Classification))
                &&shot.Receivers.Select(r=>r.EntityId).SequenceEqual(world.Ships.Select(s=>s.Id).Order(StringComparer.Ordinal)));
            var classes=TransportWorldReceivers.Capture(initial,binding.Input).Receivers.ToDictionary(r=>r.EntityId);
            foreach(var r in shot.Receivers){
                Need(classes.TryGetValue(r.EntityId,out var classified)&&r.EntityKind==classified.EntityKind
                    &&r.Classification==classified.Classification&&r.ClassificationReason==classified.ClassificationReason);
                TransportReceiverPreview preview;
                try{preview=TransportDoomsdayPreview.Select(plan,source.Id,binding.Input.DescribedCapitalWarpRestrictionDurationUs,
                    [new(r.EntityId,r.Before,r.Velocity,r.Classification)]).Single();}
                catch(EngineException){throw new EngineException("CHECKPOINT_TRANSPORT_HISTORY","Invalid recipient geometry.");}
                Need(r.Inside==preview.Inside);
                if(r.Moved)Need(preview.WouldTransport&&r.Reason=="EXPERIMENTAL_TRANSPORT_APPLIED"&&r.After==preview.ProposedAfterMeters&&r.WarpRestrictedUntilUs is null);
                else{
                    Need(r.After is null&&(r.Reason==preview.ReasonCode&&r.Reason!="EXPERIMENTAL_TRANSPORT_PLANNED"
                        ||r.Reason is "NOT_IN_SPACE" or "TARGET_PROTECTED" or "CLOAKED_RECEIVER_RULE_UNVERIFIED"
                        ||r.Reason=="TRANSPORT_RECEIVER_IMMOBILE"&&preview.WouldTransport));
                    Need(r.Reason=="CAPITAL_NOT_TRANSPORTED"?r.WarpRestrictedUntilUs==shot.EndedAtUs+binding.Input.DescribedCapitalWarpRestrictionDurationUs:r.WarpRestrictedUntilUs is null);
                }
            }
        }
        Need(Wire.Hash(fuel)==Wire.Hash(world.TransportDoomsdayFuel));
    }
}
