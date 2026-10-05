namespace NEngine.Core;

/// <summary>Reconciles mode scheduler fields with retained commands and complete event evidence.</summary>
public static class ModeRuntimeHistory
{
    public const string Version="mode-runtime-event-reconciliation-v1";
    public static void Validate(WorldState initial,WorldState world)
    {
        if(!ModeEventHistory.Required(initial))return;
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("MODE_RUNTIME_HISTORY","Current mode scheduler state or lifecycle differs from command/event history.");}
        var log=world.ModeEventJournal?.Events;
        Need(log is not null);
        ScriptFeedback.Validate(world);CycleModeRuntime.Validate(world);BastionRuntime.ValidateOrigins(world);
        var cycles=CycleModeRuntime.All(world).ToArray();
        var life=log!.Where(e=>e.Kind is "CycleModeStarted" or "CycleModeEnded" or "BastionCycleStarted" or "BastionCycleEnded").ToArray();
        Need(life.Length==cycles.Sum(c=>c.Status=="ended"?2:1));
        foreach(var cycle in cycles){
            var legacy=world.Ships.Single(s=>s.Id==cycle.SourceId).Abilities.Single(a=>a.Id==cycle.AbilityId).Bastion is not null;
            foreach(var started in cycle.Status=="ended"?new[]{true,false}:new[]{true}){
                var sequence=started?cycle.ActivationSequence+1:cycle.EndSequence!.Value;
                var matches=life.Where(e=>e.Sequence==sequence).ToArray();Need(matches.Length==1);var e=matches[0];
                var expected=started?cycle with{Status="active",StopReceiptSequence=null,StopRequestedAtUs=null,EndedAtUs=null,EndSequence=null,CauseSequence=null,Reason=null}:cycle;
                var recorded=e.BastionCycle is {} b?BastionCycle.ToMode(b):e.CycleMode;
                Need(e.Kind==(legacy?(started?"BastionCycleStarted":"BastionCycleEnded"):(started?"CycleModeStarted":"CycleModeEnded"))
                    &&e.SourceId==cycle.SourceId&&e.EntityId==cycle.AbilityId&&e.TimeUs==(started?cycle.StartedAtUs:cycle.EndedAtUs)
                    &&e.Reason==expected.Reason&&e.CauseId==cycle.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    &&recorded==expected&&(legacy?e.CycleMode is null:e.BastionCycle is null));
            }
        }
        foreach(var source in initial.Ships)foreach(var original in source.Abilities.Where(CycleModeRuntime.IsMode)){
            var ship=world.Ships.Single(s=>s.Id==source.Id);var ability=ship.Abilities.Single(a=>a.Id==original.Id);
            var receipts=world.ScriptCommandOutcomes.Values.Where(o=>o.Team==ship.Team&&o.Receipt.Status==ScriptFeedbackStatus.accepted&&o.Receipt.EntityId==ship.Id&&o.Receipt.AbilityId==ability.Id).Select(o=>o.Receipt).ToArray();
            Need(receipts.Select(r=>r.EventSequence).Distinct().Count()==receipts.Length);
            var bySequence=receipts.ToDictionary(r=>r.EventSequence);
            var seen=new HashSet<long>();var active=original.Active;var ready=original.ReadyAtUs;var target=original.TargetId;var paid=0;
            foreach(var e in log){
                if(e.Kind=="ShipDestroyed"&&e.TargetId==ship.Id||e.Kind=="SpatialDeparture"&&e.SourceId==ship.Id)active=false;
                if(e.SourceId!=ship.Id||e.EntityId!=ability.Id)continue;
                if(e.Kind=="CommandAccepted"){
                    Need(bySequence.TryGetValue(e.Sequence,out var receipt));
                    Need(receipt!.TimeUs==e.TimeUs&&receipt.Submission?.CommandId==e.CauseId&&receipt.TargetId==e.TargetId
                        &&receipt.ReasonCode==e.Reason&&receipt.Status==ScriptFeedbackStatus.accepted);
                    seen.Add(e.Sequence);
                    if(e.Kind=="CommandAccepted"){
                        if(receipt.Submission!.Kind=="ActivateAbility"){active=true;target=ship.Id;}
                        if(receipt.Submission!.Kind=="DeactivateAbility")active=false;
                    }
                }
                if(e.Kind=="Activated"){ready=checked(e.TimeUs+CycleModeRuntime.Settings(original).DurationUs);paid++;}
                if(e.Kind is "ActivationFailed" or "ModuleBurnedOut")active=false;
                if(e.Kind is "CycleModeEnded" or "BastionCycleEnded"){
                    var p=e.BastionCycle is {} b?BastionCycle.ToMode(b):e.CycleMode!;
                    if(p.Reason!="CYCLE_EXPIRED"||!p.Settings.AutoRepeat)active=false;
                }
            }
            Need(seen.SetEquals(bySequence.Keys)&&ability.Active==active&&ability.ReadyAtUs==ready&&ability.TargetId==target
                &&ability.Activations==paid&&ability.Retry is null&&ability.ReactivationReadyAtUs==0);
        }
    }
}
