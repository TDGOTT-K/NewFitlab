namespace NEngine.Core;

public sealed record FighterJumpDefinition(string DistanceRef)
{
    public string? SignatureBonusPercentRef { get; init; }
}
public sealed record FighterJumpSettings(double DistanceMeters)
{
    public double SignatureBonusPercent { get; init; }
}
public sealed record FighterJumpState(string Id,string SquadronId,string AbilityId,long ActivationSequence,long StartedAtUs,long DueAtUs,Vec3 Direction,double DistanceMeters)
{
    public string RuleVersion { get; init; }=FighterJump.RuleVersion;
    public string Status { get; set; }="preparing";
    public long? EndedAtUs { get; set; }
    public long? EndSequence { get; set; }
    public string? Reason { get; set; }
    public string? BlockerEffectId { get; set; }
    public string? SourceStatus { get; set; }
    public Vec3? Before { get; set; }
    public Vec3? After { get; set; }
    public Intent? RecallIntent { get; set; }
    public long? RecallAtUs { get; set; }
    public long? RecallSequence { get; set; }
}
public static class FighterJump
{
    public const string RuleVersion="fighter-microjump-frozen-direction-completion-relative-v1";
    public static bool IsJump(AbilityState a)=>a.FighterAbility?.MovementEffectId==6442;
    public static string? TargetFailure(ShipState target,EffectPayload p)=>p.Channel==EffectChannel.FighterJumpInhibit&&target.Fighter is null?"FIGHTER_TARGET_REQUIRED":null;
    public static bool DirectionValid(Vec3? d)=>d is not null&&double.IsFinite(d.X)&&double.IsFinite(d.Y)&&double.IsFinite(d.Z)&&Math.Abs(d.Length()-1)<=1e-12;
    public static void ValidateAbility(ShipState ship,AbilityState a){
        if(!IsJump(a)||ship.Fighter is null||a.Mechanism!="fighterJump"||a.FighterJump is null||!double.IsFinite(a.FighterJump.DistanceMeters)||a.FighterJump.DistanceMeters is <=0 or >1e9
            ||!double.IsFinite(a.FighterJump.SignatureBonusPercent)||a.FighterJump.SignatureBonusPercent is <0 or >1000
            ||a.FighterJump.SignatureBonusPercent>0&&ship.SignatureRadiusMeters is null
            ||a.FighterAbility!.BusyDurationUs<=0||a.Effects.Count!=0||ship.Abilities.Count(IsJump)!=1)
            throw new EngineException("FIGHTER_JUMP","One dedicated fighter microjump with explicit distance and positive preparation duration required.");
    }
    public static EffectState? Blocker(WorldState w,string id)=>w.Effects.Where(e=>e.TargetId==id&&e.Status=="active"&&(e.Channel==EffectChannel.FighterJumpInhibit||WarpScrambler.Stops(e,6442))).OrderBy(e=>e.Id,StringComparer.Ordinal).FirstOrDefault();
    public static FighterJumpState Schedule(ActivationContext c){
        if(!DirectionValid(c.Ability.FighterJumpDirection))throw new EngineException("FIGHTER_JUMP_DIRECTION","Explicit unit direction required.");
        return new("fighter-jump-"+c.ActivationId,c.Source.Id,c.Ability.Id,long.Parse(c.ActivationId,System.Globalization.CultureInfo.InvariantCulture),c.TimeUs,
            checked(c.TimeUs+c.Ability.FighterAbility!.BusyDurationUs),c.Ability.FighterJumpDirection!,c.Ability.FighterJump!.DistanceMeters);
    }
    public static Vec3 Destination(FighterJumpState j)=>j.Before!+j.Direction*j.DistanceMeters;
    public static IEnumerable<FighterJumpState> Preparing(WorldState world,string shipId)=>world.FighterJumps
        .Where(j=>j.SquadronId==shipId&&j.Status=="preparing"&&j.StartedAtUs<=world.TimeUs&&world.TimeUs<j.DueAtUs);
    public static void AddSignatureModifiers(AttributeDocument graph,WorldState world,ShipState ship){
        if(ship.Destroyed||ship.Fighter?.Status!="deployed")return;
        foreach(var jump in Preparing(world,ship.Id)){
            var percent=ship.Abilities.Single(a=>a.Id==jump.AbilityId).FighterJump!.SignatureBonusPercent;
            if(percent==0)continue;
            var id="microjump.signature."+jump.Id;
            graph.Objects.Add(new(){Id=id,Kind="fighterMicrojump"});
            graph.Modifiers.Add(new(){Id=id,SourceId=id,Target=new(){Ids=["target"]},Attribute="signatureRadius",Operation="percent",Value=new(){Value=percent}});
        }
    }
    public static bool InBounds(Vec3 p)=>double.IsFinite(p.X)&&double.IsFinite(p.Y)&&double.IsFinite(p.Z)&&Math.Abs(p.X)<=1e9&&Math.Abs(p.Y)<=1e9&&Math.Abs(p.Z)<=1e9;
    public static void Validate(WorldState w){
        void Need(bool ok){if(!ok)throw new EngineException("CHECKPOINT_FIGHTER_JUMP","Microjump plan, lifecycle or displacement differs.");}
        Need(w.FighterJumps is not null&&w.FighterJumps.Count<=50000&&w.FighterJumps.Select(j=>j.Id).Distinct().Count()==w.FighterJumps.Count);
        var activations=w.FighterActivations.Where(a=>IsJump(w.Ships.Single(s=>s.Id==a.SquadronId).Abilities.Single(b=>b.Id==a.AbilityId))).ToArray();
        Need(w.FighterJumps!.Count==activations.Length);
        foreach(var j in w.FighterJumps!){
            var activation=activations.SingleOrDefault(a=>a.Sequence==j.ActivationSequence);var ship=w.Ships.SingleOrDefault(s=>s.Id==j.SquadronId);var ability=ship?.Abilities.SingleOrDefault(a=>a.Id==j.AbilityId);
            Need(activation is not null&&ability is not null&&IsJump(ability)&&j.RuleVersion==RuleVersion&&j.Id=="fighter-jump-"+j.ActivationSequence
                &&j.SquadronId==activation.SquadronId&&j.AbilityId==activation.AbilityId&&j.StartedAtUs==activation.TimeUs&&j.DueAtUs==activation.BusyUntilUs&&j.DistanceMeters==ability.FighterJump!.DistanceMeters&&DirectionValid(j.Direction));
            Need(j.Status is "preparing" or "completed" or "cancelled" or "failed");
            if(j.RecallIntent is {} recall){
                var owner=w.Ships.Single(s=>s.Id==ship!.Fighter!.Settings.OwnerId);
                Need(j.Status=="cancelled"&&recall.Kind=="RecallFighter"&&recall.EntityId==owner.Id&&recall.TargetId==j.SquadronId
                    &&j.RecallAtUs==j.EndedAtUs&&j.RecallSequence>j.ActivationSequence&&j.RecallSequence<j.EndSequence
                    &&w.Commands.TryGetValue(CommandIdentity.Key(owner.Team,recall.CommandId),out var hash)&&hash==Wire.Hash(recall));
            }else Need(j.RecallAtUs is null&&j.RecallSequence is null);
            if(j.Status=="preparing")Need(j.DueAtUs>w.TimeUs&&j.EndedAtUs is null&&j.EndSequence is null&&j.Reason is null&&j.BlockerEffectId is null&&j.SourceStatus is null&&j.Before is null&&j.After is null&&ship!.Fighter!.Status=="deployed"&&!ship.Destroyed&&Blocker(w,ship.Id) is null);
            else{
                Need(j.EndSequence>j.ActivationSequence&&j.EndSequence<=w.EventSequence&&j.EndedAtUs>=j.StartedAtUs&&j.EndedAtUs<=w.TimeUs&&j.Before is not null&&InBounds(j.Before!));
                if(j.Status=="completed")Need(j.EndedAtUs==j.DueAtUs&&j.After==Destination(j)&&InBounds(j.After!)&&j.Reason is null&&j.BlockerEffectId is null&&j.SourceStatus=="deployed");
                else if(j.Status=="failed")Need(j.EndedAtUs==j.DueAtUs&&j.After is null&&j.Reason=="DESTINATION_OUT_OF_BOUNDS"&&!InBounds(Destination(j))&&j.BlockerEffectId is null&&j.SourceStatus=="deployed");
                else{
                    Need(j.EndedAtUs<=j.DueAtUs&&j.After is null&&j.Reason is "SOURCE_DESTROYED" or "CONTROL_STATE_CHANGED" or "MICROJUMP_INHIBITED");
                    if(j.Reason=="MICROJUMP_INHIBITED"){
                        var blocker=w.Effects.SingleOrDefault(e=>e.Id==j.BlockerEffectId);
                        Need(blocker is not null&&(blocker.Channel==EffectChannel.FighterJumpInhibit||WarpScrambler.Stops(blocker,6442))&&blocker.TargetId==j.SquadronId&&blocker.StartedAtUs<=j.EndedAtUs&&blocker.StartEventSequence<j.EndSequence
                            &&(blocker.EndEventSequence is null||blocker.EndEventSequence>j.EndSequence));
                    }else{
                        var owner=w.Ships.Single(s=>s.Id==ship!.Fighter!.Settings.OwnerId);
                        Need(j.BlockerEffectId is null&&(j.Reason=="SOURCE_DESTROYED"?ship!.Destroyed&&j.SourceStatus=="destroyed":
                            j.SourceStatus is "in_bay" or "servicing" or "returning" or "abandoned"&&(j.RecallIntent is not null||owner.Destroyed
                                ||j.SourceStatus=="abandoned"&&j.EndedAtUs is long ended&&CarriedEntities.AbandonedByDeparture(w,ship!,owner,ended,j.EndSequence))));
                    }
                }
            }
        }
    }
}
