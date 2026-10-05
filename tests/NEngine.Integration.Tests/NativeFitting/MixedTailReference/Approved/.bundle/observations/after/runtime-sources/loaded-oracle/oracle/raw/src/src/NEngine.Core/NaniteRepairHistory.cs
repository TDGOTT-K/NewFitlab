namespace NEngine.Core;

/// <summary>Source and arithmetic reconciliation; full scheduler replay additionally proves causal execution.</summary>
public static class NaniteRepairHistory
{
    static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){
        if(!ok)throw new EngineException("CHECKPOINT_NANITE_HISTORY","Nanite source, ordering, timing, durability or paste settlement differs.");
    }
    public static void Validate(WorldState w,WorldState initial){
        Require(w.NaniteBindings is not null&&w.NaniteRepairs is not null&&w.NaniteRepairs.Count<=10000&&Wire.Hash(w.NaniteBindings)==Wire.Hash(initial.NaniteBindings));
        var previous=new Dictionary<(string,string),(long Time,long Sequence)>();long last=0;
        foreach(var j in w.NaniteRepairs){
            Require(j is not null&&j.ShipId is not null&&j.ModuleId is not null&&w.NaniteBindings.ContainsKey(j.ShipId));
            var binding=initial.NaniteBindings[j.ShipId];
            Require(binding.Experiment.BasePasteUnitsPerHitpoint.ContainsKey(j.ModuleId));
            var capacity=binding.Input.Modules.Single(m=>m.Id==j.ModuleId).StructureCapacity.Value;
            Require(j.Command is not null&&j.Command.Kind=="RepairModule"&&j.Command.EntityId==j.ShipId&&j.Command.AbilityId==j.ModuleId
                &&j.Id=="nanite:"+j.StartSequence&&j.StartSequence>last&&j.StartSequence<=w.EventSequence
                &&j.StartedAtUs>=0&&j.StartedAtUs<=w.TimeUs&&j.StartedAtUs<=3_600_000_000&&j.DueAtUs>j.StartedAtUs&&j.DueAtUs<=j.StartedAtUs+3_600_000_000
                &&double.IsFinite(j.InitialHitpoints)&&double.IsFinite(j.TargetHitpoints)&&j.InitialHitpoints>0&&j.TargetHitpoints>j.InitialHitpoints&&j.TargetHitpoints<=capacity
                &&j.TargetHitpoints==(j.Command.ModuleTargetHitpoints??capacity)&&j.RatePerMinute==binding.Input.Parameters.RatePerMinute.Value
                &&j.PasteUnitsPerHitpoint==binding.Experiment.BasePasteUnitsPerHitpoint[j.ModuleId]*(decimal)binding.Input.Parameters.CostMultiplier.Value);
            last=j.StartSequence;
            var duration=NaniteRepairMath.Timing(j.InitialHitpoints,j.TargetHitpoints,j.RatePerMinute).DurationUs;
            Require(j.DueAtUs-j.StartedAtUs==duration&&j.ReservedPaste is >0 and <=100000&&j.ReservedPaste==NaniteRepairSystem.ConsumedPaste(j,j.DueAtUs));
            var key=(j.ShipId,j.ModuleId);if(previous.TryGetValue(key,out var prior))Require(j.StartedAtUs>=prior.Time&&j.StartSequence>prior.Sequence);
            if(j.Status=="pending"){
                Require(j.DueAtUs>w.TimeUs&&j.EndedAtUs is null&&j.EndSequence is null&&j.Reason is null&&j.StopCommand is null
                    &&j.ConsumedPaste is null&&j.ReturnedPaste is null&&j.LostPaste is null&&j.RestoredHitpoints==NaniteRepairSystem.Restored(j,w.TimeUs));
                previous[key]=(long.MaxValue,long.MaxValue);continue;
            }
            Require(j.Status is "completed" or "cancelled"&&j.EndedAtUs is long&&j.EndSequence is long&&j.EndedAtUs>=j.StartedAtUs&&j.EndedAtUs<=j.DueAtUs&&j.EndedAtUs<=w.TimeUs
                &&j.EndSequence>j.StartSequence&&j.EndSequence<=w.EventSequence);
            var end=j.EndedAtUs!.Value;var consumed=NaniteRepairSystem.ConsumedPaste(j,end);
            Require(j.RestoredHitpoints==NaniteRepairSystem.Restored(j,end)&&j.ConsumedPaste==consumed
                &&j.ReturnedPaste==(j.Reason=="SOURCE_DESTROYED"?0:j.ReservedPaste-consumed)
                &&j.LostPaste==(j.Reason=="SOURCE_DESTROYED"?j.ReservedPaste-consumed:0));
            if(j.Status=="completed")Require(end==j.DueAtUs&&j.Reason=="TARGET_REPAIRED"&&j.StopCommand is null);
            else{
                Require(j.Reason is "MANUAL_STOP" or "SOURCE_DESTROYED" or "SOURCE_NOT_IN_SPACE");
                if(j.Reason=="MANUAL_STOP")Require(j.StopCommand is not null&&j.StopCommand.Kind=="StopModuleRepair"&&j.StopCommand.EntityId==j.ShipId&&j.StopCommand.AbilityId==j.ModuleId);
                else Require(j.StopCommand is null);
            }
            previous[key]=(end,j.EndSequence!.Value);
        }
    }

    /// <summary>Merge repair starts/ends into existing thermal replay, preserving exclusive event ordering.</summary>
    public sealed class ThermalReplay
    {
        readonly (long Time,long Sequence,NaniteRepairJob Job,bool Start)[] transitions;
        readonly HashSet<string> active=[];
        int cursor;
        public ThermalReplay(WorldState world){
            transitions=world.NaniteRepairs.SelectMany(j=>new[]{(j.StartedAtUs,j.StartSequence,j,true),(j.EndedAtUs??world.TimeUs,j.EndSequence??world.EventSequence+1,j,false)}).OrderBy(t=>t.Item1).ThenBy(t=>t.Item2).ToArray();
        }
        public void ApplyBefore(WorldState probe,long time,long sequence){
            while(cursor<transitions.Length&&(transitions[cursor].Time<time||transitions[cursor].Time==time&&transitions[cursor].Sequence<sequence)){
                var (at,_,job,start)=transitions[cursor++];var ship=probe.Ships.Single(s=>s.Id==job.ShipId);var module=ship.ModuleThermal[job.ModuleId];
                Require(module.BurnSequence is null&&module.Hitpoints==job.InitialHitpoints);
                if(start){Require(active.Add(job.Id));continue;}
                Require(active.Remove(job.Id));
                ship.ModuleThermal[job.ModuleId]=module with{Hitpoints=at>=job.DueAtUs?job.TargetHitpoints:job.InitialHitpoints+NaniteRepairSystem.Restored(job,at)};
            }
        }
    }
}
