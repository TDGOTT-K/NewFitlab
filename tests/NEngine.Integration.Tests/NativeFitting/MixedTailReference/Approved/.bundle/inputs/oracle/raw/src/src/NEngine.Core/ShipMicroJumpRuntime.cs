namespace NEngine.Core;

// Opt-in experiment. This is not an angular dynamics model or an EVE server timing claim.
public sealed record ShipFacing(Vec3 Direction)
{
    public string RuleVersion { get; init; }=ShipMicroJumpRuntime.FacingRule;
}
public static class ShipMicroJumpRuntime
{
    public const string FacingRule="explicit-initial-follow-velocity-retain-at-rest-experiment-v1";
    static bool Unit(Vec3? p)=>p is not null&&double.IsFinite(p.X)&&double.IsFinite(p.Y)&&double.IsFinite(p.Z)&&Math.Abs(p.Length()-1)<1e-9;
    public static void UpdateFacing(ShipState ship){
        if(ship.Facing is not null&&ship.Velocity.Length()>0)ship.Facing=ship.Facing with{Direction=ship.Velocity*(1/ship.Velocity.Length())};
    }
    public static void ValidateDefinition(ShipState ship){
        if(ship.Facing is {} facing&&(facing.RuleVersion!=FacingRule||!Unit(facing.Direction)||ship.Fighter is not null||ship.Drone is not null))
            throw new EngineException("SHIP_FACING","Explicit versioned ordinary ship unit heading required.");
        foreach(var a in ship.Abilities){
            if((a.Mechanism=="shipMicroJump")!=(a.ShipJump is not null))throw new EngineException("SHIP_MJD_DEFINITION","Ship microjump settings require their dedicated mechanism.");
            if(a.ShipJump is not {} settings)continue;
            ShipMicroJump.ValidateSettings(settings);
            if(ship.Facing is null||ship.SignatureRadiusMeters is null||ship.Fighter is not null||ship.Drone is not null
                ||a.CycleUs!=settings.PreparationUs||a.CapacitorCost!=settings.CapacitorCostGJ||a.AmmoPerActivation!=0
                ||a.Effects.Count!=0||a.FighterAbility is not null||a.SpoolSettings is not null)
                throw new EngineException("SHIP_MJD_DEFINITION","Explicit ordinary ship facing, signature and matching preparation/payment required.");
        }
        UpdateFacing(ship);
    }
    // Ordinary ship interruption is sourced from the MJD item description, not a fabricated effect5934 stopper.
    public static EffectState? Blocker(WorldState w,string shipId)=>w.Effects.Where(e=>e.TargetId==shipId&&e.Status=="active"&&e.Scrambler is not null)
        .OrderBy(e=>e.Id,StringComparer.Ordinal).FirstOrDefault();
    public static string? ActivationFailure(WorldState w,ShipState s,AbilityState a)=>a.ShipJump is null?null:
        CycleModeActions.MicroJumpBlocker(w,s.Id) is not null?"MODE_MICROJUMP_INHIBITED":
        w.ShipJumps.Any(j=>j.SourceId==s.Id&&j.Status=="preparing")?"SHIP_MJD_PREPARING":
        w.TimeUs<a.ReactivationReadyAtUs?"REACTIVATION_DELAY":Blocker(w,s.Id) is not null?"MICROJUMP_INHIBITED":
        s.Facing is null||!Unit(s.Facing.Direction)?"SHIP_FACING_REQUIRED":null;
    public static void AddSignatureModifiers(AttributeDocument graph,WorldState w,ShipState s){
        if(s.Destroyed||w.FittingGraphs.ContainsKey(s.Id))return;
        foreach(var j in w.ShipJumps.Where(j=>j.SourceId==s.Id&&j.Status=="preparing")){
            var id="shipMicrojump.signature."+j.ActivationSequence;
            graph.Objects.Add(new(){Id=id,Kind="shipMicrojump"});
            graph.Modifiers.Add(new(){Id=id,SourceId=id,Target=new(){Ids=["target"]},Attribute="signatureRadius",Operation="percent",Value=new(){Value=j.Settings.SignatureBonusPercent}});
        }
    }
    public sealed record TerminationCause(string Reason,long TimeUs,long Sequence,string? BlockerEffectId=null);
    public static TerminationCause? CauseAt(WorldState w,ShipMicroJumpPlan j,long time,long endSequence){
        var causes=new List<(int Priority,TerminationCause Cause)>();
        void Add(int priority,string reason,long at,long sequence,string? blocker=null){
            if(at>=j.StartedAtUs&&at<=time&&sequence>j.ActivationSequence&&sequence<endSequence)causes.Add((priority,new(reason,at,sequence,blocker)));
        }
        foreach(var d in w.ShipDestructions.Where(d=>d.ShipId==j.SourceId))Add(0,"SOURCE_DESTROYED",d.TimeUs,d.Sequence);
        foreach(var t in w.SpatialTrips.Where(t=>t.Plan.ShipId==j.SourceId&&t.DepartureSequence is not null))Add(1,"SPATIAL_DEPARTURE",t.Plan.DepartAtUs,t.DepartureSequence!.Value);
        foreach(var b in w.ModuleBurnouts.Where(b=>b.ShipId==j.SourceId&&b.ModuleId==j.AbilityId))Add(2,"MODULE_BURNED_OUT",b.TimeUs,b.Sequence);
        foreach(var e in w.Effects.Where(e=>e.TargetId==j.SourceId&&e.Scrambler is not null&&e.StartEventSequence is not null
            &&(e.EndEventSequence is null||e.EndEventSequence>endSequence||e.EndedAtUs>e.StartedAtUs)))Add(3,"MICROJUMP_INHIBITED",e.StartedAtUs,e.StartEventSequence!.Value,e.Id);
        foreach(var c in CycleModeRuntime.All(w).Where(c=>c.SourceId==j.SourceId&&CycleModeActions.BlocksMicroJump(w,c)))
            Add(4,"MODE_MICROJUMP_INHIBITED",c.StartedAtUs,c.ActivationSequence);
        foreach(var c in w.CloakHistory.Where(c=>c.ShipId==j.SourceId&&c.Cause=="activation"))Add(5,"SOURCE_CLOAKED",c.TimeUs,c.Sequence);
        foreach(var o in w.ScriptCommandOutcomes.Values.Where(o=>o.Team==w.Ships.Single(s=>s.Id==j.SourceId).Team)){
            var r=o.Receipt;
            if(r is {Status:ScriptFeedbackStatus.accepted,Submission:{Kind:"DeactivateAbility"}}&&r.Submission.EntityId==j.SourceId&&r.Submission.AbilityId==j.AbilityId)
                Add(6,"MANUAL_STOP",r.TimeUs,r.EventSequence);
        }
        return causes.OrderBy(c=>c.Cause.TimeUs).ThenBy(c=>c.Priority).ThenBy(c=>c.Cause.BlockerEffectId,StringComparer.Ordinal).ThenBy(c=>c.Cause.Sequence).Select(c=>c.Cause).FirstOrDefault();
    }
    public static void Validate(WorldState w,WorldState initial){
        void Need(bool ok){if(!ok)throw new EngineException("CHECKPOINT_SHIP_MJD","Ship microjump identity, lifecycle, geometry or payment history differs.");}
        if(w.ShipJumps is null)throw new EngineException("CHECKPOINT_SHIP_MJD","Missing ship microjump history.");
        Need(w.ShipJumps.Where(j=>j.EndSequence is not null).Select(j=>j.EndSequence).Distinct().Count()==w.ShipJumps.Count(j=>j.EndSequence is not null));
        Need(w.ShipJumps.Count<=50000&&w.ShipJumps.Select(j=>j.ActivationSequence).Distinct().Count()==w.ShipJumps.Count);
        foreach(var ship in w.Ships){
            var original=initial.Ships.Single(s=>s.Id==ship.Id);Need((ship.Facing is null)==(original.Facing is null));
            if(ship.Facing is {} f){Need(f.RuleVersion==FacingRule&&Unit(f.Direction));if(ship.Velocity.Length()>0)Need((f.Direction-ship.Velocity*(1/ship.Velocity.Length())).Length()<1e-9);}
            Need(w.ShipJumps.Count(j=>j.SourceId==ship.Id&&j.Status=="preparing")<=1);
            foreach(var ability in ship.Abilities.Where(a=>a.ShipJump is not null)){
                var history=w.ShipJumps.Where(j=>j.SourceId==ship.Id&&j.AbilityId==ability.Id).OrderBy(j=>j.ActivationSequence).ToArray();
                Need(history.LongLength==ability.Activations);
                for(var i=1;i<history.Length;i++)Need(history[i-1].ReactivationReadyAtUs is long ready&&history[i].StartedAtUs>=ready);
                if(history.Length>0){var last=history[^1];Need(ability.ReadyAtUs==(last.ReactivationReadyAtUs??checked(last.DueAtUs+last.Settings.ReactivationDelayUs)));
                    Need(ability.ReactivationReadyAtUs==(last.ReactivationReadyAtUs??0));}
            }
        }
        foreach(var j in w.ShipJumps!){
            GroupMicroJump.ValidateRecipients(w,initial,j);
            var ship=w.Ships.SingleOrDefault(s=>s.Id==j.SourceId);var a=ship?.Abilities.SingleOrDefault(a=>a.Id==j.AbilityId);
            Need(a?.ShipJump is not null&&a.ShipJump==j.Settings&&j.ActivationSequence>0&&j.ActivationSequence<=w.EventSequence&&j.StartedAtUs<=w.TimeUs);
            Need(w.ScriptExecutionOrigins.TryGetValue(j.ActivationSequence,out var origin)&&origin.EntityId==j.SourceId&&origin.AbilityId==j.AbilityId&&origin.TimeUs==j.StartedAtUs);
            ShipMicroJumpPlan expected;
            try{
                var prepared=ShipMicroJump.Prepare(j.SourceId,j.AbilityId,j.ActivationSequence,j.StartedAtUs,j.Settings);
                if(j.Status=="preparing"){expected=prepared;Need(CauseAt(w,j,w.TimeUs,w.EventSequence+1) is null);Need(j.DueAtUs>w.TimeUs&&ship is {Destroyed:false,SpatialPresence:"local"}&&a!.Active&&!ModuleThermal.IsBurned(ship,a.Id)&&Blocker(w,ship.Id) is null);}
                else{
                    Need(j.EndedAtUs is not null&&j.EndedAtUs<=w.TimeUs&&j.EndSequence>j.ActivationSequence&&j.EndSequence<=w.EventSequence);
                    var cause=CauseAt(w,j,j.EndedAtUs!.Value,j.EndSequence!.Value);
                    Need(j.CauseSequence==cause?.Sequence);
                    if(j.Status=="cancelled")Need(cause is not null&&cause.Reason==j.Reason&&cause.TimeUs==j.EndedAtUs&&cause.BlockerEffectId==j.BlockerEffectId);
                    else Need(cause is null);
                    if(j.Reason=="MANUAL_STOP"){
                        var intent=j.StopIntent;var team=ship!.Team;
                        Need(intent is not null&&intent.Kind=="DeactivateAbility"&&intent.EntityId==j.SourceId&&intent.AbilityId==j.AbilityId
                            &&w.Commands.TryGetValue(CommandIdentity.Key(team,intent.CommandId),out var hash)&&hash==Wire.Hash(intent)
                            &&w.ScriptCommandOutcomes.TryGetValue(CommandIdentity.Key(team,intent.CommandId),out var receipt)&&receipt.Receipt.EventSequence==j.CauseSequence);
                    }else Need(j.StopIntent is null);
                    expected=j.Status=="cancelled"?ShipMicroJump.Cancel(prepared,j.EndedAtUs!.Value,j.Reason!,j.BlockerEffectId):
                        ShipMicroJump.Complete(prepared,j.EndedAtUs!.Value,j.Before!,j.CompletionHeading!,j.RetainedVelocity!);
                    GroupMicroJump.ValidateHistory(j);
                    expected=expected with{EndSequence=j.EndSequence,CauseSequence=j.CauseSequence,StopIntent=j.StopIntent,GroupResult=j.GroupResult};
                    if(w.ScriptExecutions.TryGetValue(ship!.Team,out var lane)){
                        var records=lane.Records.Where(r=>r.Origin.ActivationSequence==j.ActivationSequence&&r.EventKind is "ShipJumpCompleted" or "ShipJumpCancelled" or "ShipJumpFailed").ToArray();
                        Need(records.Length<=1);
                        foreach(var r in records)Need(r.EventSequence==j.EndSequence&&r.TimeUs==j.EndedAtUs&&r.ReasonCode==j.Reason
                            &&r.EventKind==(j.Status=="completed"?"ShipJumpCompleted":j.Status=="cancelled"?"ShipJumpCancelled":"ShipJumpFailed"));
                    }
                }
                Need(Wire.Hash(expected)==Wire.Hash(j));
            }catch(EngineException e)when(e.Code!="CHECKPOINT_SHIP_MJD"){throw new EngineException("CHECKPOINT_SHIP_MJD",e.Message);}
        }
    }
}
