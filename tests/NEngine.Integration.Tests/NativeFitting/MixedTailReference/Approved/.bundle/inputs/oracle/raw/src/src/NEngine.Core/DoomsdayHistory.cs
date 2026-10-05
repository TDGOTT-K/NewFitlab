namespace NEngine.Core;

/// <summary>Scenario-rooted shape and closed-pool reconciliation; WorldReplay verifies sampled values and causality.</summary>
public static class DoomsdayHistory
{
    static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){
        if(!ok)throw new EngineException("CHECKPOINT_DOOMSDAY_HISTORY","Doomsday source, lifecycle, payment or closed fuel history differs.");
    }
    public static void Validate(WorldState world,WorldState initial){
        Need(world.DoomsdayBindings is not null&&world.DoomsdayFuel is not null&&world.DoomsdayShots is not null
            &&world.DoomsdayShots.Count<=10000&&Wire.Hash(world.DoomsdayBindings)==Wire.Hash(initial.DoomsdayBindings));
        var fuel=Wire.Clone(initial.DoomsdayFuel);long last=0;
        var starts=new Dictionary<string,long>();
        foreach(var shot in world.DoomsdayShots){
            Need(shot is not null&&shot.SourceId is not null&&initial.DoomsdayBindings.ContainsKey(shot.SourceId));
            var binding=initial.DoomsdayBindings[shot.SourceId];var p=binding.Input.Parameters;
            Need(shot.ModuleId==binding.Input.ModuleId&&shot.TargetId!=shot.SourceId&&world.Ships.Any(s=>s.Id==shot.TargetId)
                &&shot.ActivationSequence>last&&shot.ActivationSequence<=world.EventSequence&&shot.Id=="doomsday:"+shot.ActivationSequence
                &&shot.StartedAtUs>=0&&shot.StartedAtUs>=starts.GetValueOrDefault(shot.SourceId)&&shot.StartedAtUs<=world.TimeUs
                &&shot.DueAtUs-shot.StartedAtUs==p.DamageDelayUs&&shot.ImmobileUntilUs-shot.StartedAtUs==p.ImmobilityDurationUs
                &&shot.RestrictedUntilUs-shot.StartedAtUs==p.NoJumpOrCloakDurationUs
                &&double.IsFinite(shot.Damage)&&shot.Damage>=0&&Wire.Hash(shot.Profile)==Wire.Hash(p.Damage));
            last=shot.ActivationSequence;starts[shot.SourceId]=shot.StartedAtUs; // Live cycle modifiers and cooldown are verified by production replay.
            var origin=shot.Origin;var source=initial.Ships.Single(s=>s.Id==shot.SourceId);
            Need(origin is not null&&origin.ActivationSequence==shot.ActivationSequence&&origin.TimeUs==shot.StartedAtUs
                &&origin.EntityId==shot.SourceId&&origin.AbilityId==shot.ModuleId&&origin.Team==source.Team);
            var pay=shot.Payment;var stock=BattleFuelAccounts.HistoryStock(world,shot.SourceId,shot.ModuleId,shot.ActivationSequence,pay,p.FuelTypeId,fuel);
            Need(pay is not null&&pay.FuelTypeId==p.FuelTypeId&&pay.FuelPolicy==ModeResources.ExactFuel
                &&pay.SourcedFuelQuantity==p.FuelQuantity&&pay.ChargedFuelUnits==p.FuelQuantity&&pay.FuelBefore==stock
                &&pay.FuelAfter==stock-pay.ChargedFuelUnits&&pay.FuelAfter>=0
                &&double.IsFinite(pay.CapacitorBefore)&&double.IsFinite(pay.CapacitorAfter)&&pay.CapacitorBefore>=pay.CapacitorAfter&&pay.CapacitorAfter>=0);
            if(!BattleFuelAccounts.Shared(world,shot.SourceId))fuel[shot.SourceId][p.FuelTypeId]=pay.FuelAfter;
            if(shot.Status=="pending")Need(shot.DueAtUs>world.TimeUs&&shot.EndedAtUs is null&&shot.EndSequence is null&&shot.Reason is null);
            else{
                Need(shot.Status is "delivered" or "cancelled"&&shot.EndedAtUs>=shot.StartedAtUs&&shot.EndedAtUs<=shot.DueAtUs
                    &&shot.EndedAtUs<=world.TimeUs&&shot.EndSequence>shot.ActivationSequence&&shot.EndSequence<=world.EventSequence);
                if(shot.Status=="delivered")Need(shot.EndedAtUs==shot.DueAtUs&&shot.Reason=="DAMAGE_SUBMITTED");
                else Need(shot.Reason is "SOURCE_UNAVAILABLE" or "TARGET_UNAVAILABLE" or "TARGET_PROTECTED");
            }
        }
        Need(Wire.Hash(fuel)==Wire.Hash(world.DoomsdayFuel));
    }
}
