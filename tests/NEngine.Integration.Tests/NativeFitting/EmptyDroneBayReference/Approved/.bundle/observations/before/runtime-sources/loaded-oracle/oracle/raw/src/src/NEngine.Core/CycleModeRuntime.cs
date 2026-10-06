using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record CycleModeSettings(ModeCycleSettings Cycle,ModeResourceCost Cost){ public string? DroneDefenseCapacityPolicy { get; init; } }
public static class CycleModeRuntime
{
    public static bool IsMode(AbilityState a)=>a.Bastion is not null||a.CycleMode is not null;
    public static IEnumerable<ModeCycleState> All(WorldState w)=>w.BastionCycles.Select(BastionCycle.ToMode).Concat(w.CycleModes).OrderBy(p=>p.ActivationSequence);
    // Historical cursors describe the world immediately before the named event.
    public static bool ActiveAt(WorldState world,ModeCycleState cycle)=>world.NativeGraphBeforeSequence is {} cursor
        ?cycle.ActivationSequence<cursor&&(cycle.EndSequence is null||cycle.EndSequence>=cursor):cycle.Status=="active";
    public static ModeCycleSettings Settings(AbilityState a)=>a.CycleMode?.Cycle??new(a.Bastion!.DurationUs,a.Bastion.AutoRepeat);
    public static ModeResourceCost Cost(AbilityState a)=>a.CycleMode?.Cost??new(ScriptNumber.Known(a.Bastion!.ActivationCostGJ),null,0,ModeResources.ExactFuel);
    public static void Put(WorldState w,ModeCycleState p){
        var ability=w.Ships.Single(s=>s.Id==p.SourceId).Abilities.Single(a=>a.Id==p.AbilityId);
        if(ability.Bastion is {} legacy){
            var value=BastionCycle.FromMode(p,legacy);var i=w.BastionCycles.FindIndex(c=>c.ActivationSequence==p.ActivationSequence);
            if(i<0)w.BastionCycles.Add(value);else w.BastionCycles[i]=value;
        }else{
            var i=w.CycleModes.FindIndex(c=>c.ActivationSequence==p.ActivationSequence);
            if(i<0)w.CycleModes.Add(p);else w.CycleModes[i]=p;
        }
    }
    public static void ValidateDefinition(NativeMotionBinding? native,ShipState ship){
        var abilities=ship.Abilities.Where(a=>a.CycleMode is not null||a.Mechanism=="cycleMode").ToArray();
        if(abilities.Length==0&&native?.CycleModes.Count is null or 0)return;
        if(native is null||native.CycleModes.Count!=1||native.Bastions.Count!=0||abilities.Length!=1||ship.Fighter is not null||ship.Drone is not null)
            throw new EngineException("CYCLE_MODE_NATIVE_BINDING","One source-bound ordinary ship mode is required.");
        var a=abilities.Single();
        if(a.CycleMode is not {} settings||a.Bastion is not null||a.Mechanism!="cycleMode"||!native.CycleModes.TryGetValue(a.Id,out var input)
            ||input.EffectId is not(6581 or 6582 or 4575 or 8119 or 12597)||!input.DisallowEarlyDeactivation||input.CapacitorCostGJ.State!=ScriptValueState.known
            ||Wire.Hash(input.Inactive)!=Wire.Hash(native.Snapshot)||settings.Cycle!=new ModeCycleSettings(input.DurationUs,!input.DisallowAutoRepeat)
            ||settings.Cost!=new ModeResourceCost(input.CapacitorCostGJ,input.FuelTypeId,input.FuelQuantity,ModeResources.ExactFuel)
            ||input.FuelQuantity!=Math.Truncate(input.FuelQuantity)||a.CycleUs!=input.DurationUs||a.CapacitorCost!=input.CapacitorCostGJ.Value
            ||a.Effects.Count!=0||a.AmmoPerActivation!=0||a.Repair is not null||a.Energy is not null||native.ActivationCosts.ContainsKey(a.Id))
            throw new EngineException("CYCLE_MODE_NATIVE_BINDING","Mode source, fixed payment settings and ability differ.");
        ModeCycle.ValidateSettings(settings.Cycle);
        if(settings.DroneDefenseCapacityPolicy is not(null or DefenseCapacitySystem.Policy))throw new EngineException("CYCLE_MODE_DRONE_POLICY","Unknown drone capacity policy.");
        NativeDroneRuntime.ValidateModeTransition(input,settings.DroneDefenseCapacityPolicy);
    }
    public static void Validate(WorldState world){
        ModePayments.Validate(world);ScriptExecutions.Validate(world);
        foreach(var ship in world.Ships)foreach(var a in ship.Abilities.Where(a=>a.CycleMode is not null)){
            var cycles=world.CycleModes.Where(p=>p.SourceId==ship.Id&&p.AbilityId==a.Id).OrderBy(p=>p.ActivationSequence).ToArray();
            if(cycles.Length!=a.Activations||!world.ModeResourceAccounts.TryGetValue(ship.Id,out var account)||account.Payments.Count(p=>p.AbilityId==a.Id)!=cycles.Length)
                throw new EngineException("CYCLE_MODE_HISTORY","Mode cycle and payment count differ.");
            ModeCycleState? previous=null;
            foreach(var p in cycles){
                ModeCycle.Validate(p);var paid=account.Payments.SingleOrDefault(r=>r.ActivationSequence==p.ActivationSequence);
                if(p.Settings!=a.CycleMode!.Cycle||paid is null||paid.Cost!=a.CycleMode.Cost||paid.TimeUs!=p.StartedAtUs||paid.OriginalReceiptSequence!=p.OriginalReceiptSequence
                    ||p.Status=="active"&&p.DueAtUs<=world.TimeUs||p.EndSequence>world.EventSequence||p.EndedAtUs>world.TimeUs
                    ||previous is not null&&(previous.Status!="ended"||p.StartedAtUs<previous.EndedAtUs||p.ActivationSequence<=previous.EndSequence))
                    throw new EngineException("CYCLE_MODE_HISTORY","Mode history disagrees with payment or temporal ordering.");
                if(p.PreviousActivationSequence is not null&&(previous is null||p.PreviousActivationSequence!=previous.ActivationSequence||previous.Reason!="CYCLE_EXPIRED"||p.StartedAtUs!=previous.DueAtUs||p.OriginalReceiptSequence!=previous.OriginalReceiptSequence))
                    throw new EngineException("CYCLE_MODE_HISTORY","Renewal predecessor differs.");
                if(previous is not null&&p.PreviousActivationSequence is null&&p.OriginalReceiptSequence<=previous.EndSequence)
                    throw new EngineException("CYCLE_MODE_HISTORY","Fresh cycle requires a fresh accepted command.");
                var cause=BastionRuntime.CauseAt(world,p,p.EndSequence??checked(world.EventSequence+1));
                if(cause is not null?(p.Reason!=cause.Reason||p.EndedAtUs!=cause.TimeUs||p.CauseSequence!=cause.Sequence):p.CauseSequence is not null||p.Reason is "SOURCE_DESTROYED" or "SOURCE_NOT_IN_SPACE" or "MODULE_BURNED_OUT" or "MODULE_OFFLINE")
                    throw new EngineException("CYCLE_MODE_HISTORY","Physical cause differs.");
                var stop=world.ScriptCommandOutcomes.Values.Where(o=>o.Team==ship.Team&&o.Receipt.Status==ScriptFeedbackStatus.accepted&&o.Receipt.Submission?.Kind=="DeactivateAbility"
                    &&o.Receipt.EntityId==ship.Id&&o.Receipt.AbilityId==a.Id&&o.Receipt.EventSequence>p.ActivationSequence&&o.Receipt.EventSequence<(p.EndSequence??world.EventSequence+1))
                    .OrderBy(o=>o.Receipt.EventSequence).FirstOrDefault()?.Receipt;
                if(p.StopReceiptSequence!=stop?.EventSequence||p.StopRequestedAtUs!=stop?.TimeUs)throw new EngineException("CYCLE_MODE_HISTORY","First stop origin differs.");
                previous=p;
            }
        }
        if(world.CycleModes.Any(p=>!world.Ships.Any(s=>s.Id==p.SourceId&&s.Abilities.Any(a=>a.Id==p.AbilityId&&a.CycleMode is not null))))
            throw new EngineException("CYCLE_MODE_HISTORY","Unbound mode cycle.");
    }
}

public sealed partial class Simulation
{
    // One scheduler for the legacy Bastion wire adapter and newly admitted paid modes.
    private void EmitMode(ModeCycleState p,bool started){
        var a=World.Ships.Single(s=>s.Id==p.SourceId).Abilities.Single(a=>a.Id==p.AbilityId);
        var kind=a.Bastion is null?(started?CombatEventKind.CycleModeStarted:CombatEventKind.CycleModeEnded):(started?CombatEventKind.BastionCycleStarted:CombatEventKind.BastionCycleEnded);
        Emit(kind,p.SourceId,entity:p.AbilityId,reason:p.Reason,cause:p.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Events[^1]=a.Bastion is {} legacy?Events[^1] with{BastionCycle=BastionCycle.FromMode(p,legacy)}:Events[^1] with{CycleMode=Wire.Clone(p)};
    }
    private HashSet<(string Ship,string Ability)> ResolvePaidModes(){
        var renew=new HashSet<(string Ship,string Ability)>();var changed=false;
        foreach(var p in CycleModeRuntime.All(World).Where(p=>p.Status=="active").ToArray()){
            var ship=World.Ships.Single(s=>s.Id==p.SourceId);var a=ship.Abilities.Single(a=>a.Id==p.AbilityId);
            var cause=BastionRuntime.CauseAt(World,p,World.EventSequence+1);var reason=cause?.Reason;
            if(reason is null&&(ship.Destroyed||!DroneSystem.InSpace(ship)||ModuleThermal.IsBurned(ship,a.Id)))throw new EngineException("MODE_TERMINATION_CAUSE_UNKNOWN","Recorded physical cause required.");
            if(cause is not null&&cause.TimeUs!=World.TimeUs)throw new EngineException("MODE_TERMINATION_DELAY","Physical termination was not settled at its boundary.");
            if(reason is null&&World.TimeUs<p.DueAtUs)continue;
            if(reason is null&&p.StopReceiptSequence is null&&p.Settings.AutoRepeat&&a.Active){renew.Add((ship.Id,a.Id));continue;}
            var end=(reason is null?ModeCycle.Expire(p,World.TimeUs,World.EventSequence+1):ModeCycle.ForceEnd(p,World.TimeUs,World.EventSequence+1,reason)) with{CauseSequence=cause?.Sequence};
            CycleModeRuntime.Put(World,end);EmitMode(end,false);changed=true;a.Active=false;a.Retry=null;
        }
        if(changed)ReconcileEffectsAndLocks();return renew;
    }
    private void EndDuePaidMode(ShipState ship,AbilityState a){
        if(!CycleModeRuntime.IsMode(a))return;
        var p=CycleModeRuntime.All(World).SingleOrDefault(p=>p.SourceId==ship.Id&&p.AbilityId==a.Id&&p.Status=="active"&&p.DueAtUs==World.TimeUs);
        if(p is null)return;var end=ModeCycle.Expire(p,World.TimeUs,World.EventSequence+1);CycleModeRuntime.Put(World,end);EmitMode(end,false);
    }
    private void StartPaidMode(ShipState ship,AbilityState a,CombatEvent activation){
        var previous=CycleModeRuntime.All(World).LastOrDefault(p=>p.SourceId==ship.Id&&p.AbilityId==a.Id);
        var origin=World.ScriptActivationOrigins.GetValueOrDefault(CommandIdentity.Key(ship.Id,a.Id))??throw new EngineException("MODE_ORIGIN","Accepted activation command required.");
        var receipt=World.ScriptCommandOutcomes[CommandIdentity.Key(origin.Team,origin.CommandId)].Receipt;
        var cycle=previous is {Status:"ended",Reason:"CYCLE_EXPIRED"}&&previous.DueAtUs==World.TimeUs&&previous.Settings.AutoRepeat&&previous.OriginalReceiptSequence==receipt.EventSequence
            ?ModeCycle.Renew(previous,activation.Sequence):ModeCycle.Begin(ship.Id,a.Id,receipt.EventSequence,activation.Sequence,World.TimeUs,CycleModeRuntime.Settings(a));
        CycleModeRuntime.Put(World,cycle);EmitMode(cycle,true);ReconcileEffectsAndLocks();
    }
}
