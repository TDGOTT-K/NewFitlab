namespace NEngine.Core;

public sealed record FighterAbilityStop(long TimeUs,long ActivationSequence,string BlockerEffectId)
{
    public long? Sequence { get; set; }
}
public static class FighterMwd
{
    public const string RuleVersion="fighter-mwd-duration-and-stop-experiment-v1";
    public static bool IsMwd(AbilityState a)=>a.FighterAbility?.MovementEffectId==6441;
    public static void ValidateAbility(ShipState ship,AbilityState a){
        if(a.FighterAbility?.MovementEffectId is null)return;
        if(FighterJump.IsJump(a)){FighterJump.ValidateAbility(ship,a);return;}
        if(!IsMwd(a)||ship.Fighter is null||a.Mechanism!="selfEffect"||ship.Abilities.Count(IsMwd)!=1||a.FighterAbility!.BusyDurationUs<=0||a.Effects.Count!=2
            ||a.Effects.Select(e=>e.Channel).Distinct().Count()!=2||a.Effects.Any(e=>e.Channel is not (EffectChannel.MaxSpeed or EffectChannel.SignatureRadius)
                ||e.DurationMode!="fighter_ability"||e.DurationUs!=a.FighterAbility.BusyDurationUs||e.Percent<0||e.StackingGroup is not null||e.MaintainRange||e.Chance!=1))
            throw new EngineException("FIGHTER_MWD","Dedicated fighter MWD speed/signature payload and independent duration required; other movement effects are unsupported.");
    }
    public static long BusyUntil(WorldState w,FighterActivation a,long? beforeSequence=null){
        var stop=w.FighterAbilityStops.FirstOrDefault(s=>s.ActivationSequence==a.Sequence&&(beforeSequence is null||s.Sequence<beforeSequence));
        var until=stop is null?a.BusyUntilUs:Math.Min(a.BusyUntilUs,stop.TimeUs);
        var jump=w.FighterJumps.FirstOrDefault(j=>j.ActivationSequence==a.Sequence&&j.EndedAtUs is not null&&(beforeSequence is null||j.EndSequence<beforeSequence));
        return jump is null?until:Math.Min(until,jump.EndedAtUs!.Value);
    }
    public static void Stop(WorldState w,ShipState ship,AbilityState ability,EffectState effect,EffectState blocker){
        if(!IsMwd(ability))return;
        var sequence=long.Parse(effect.CauseId,System.Globalization.CultureInfo.InvariantCulture);
        if(w.FighterAbilityStops.Any(s=>s.ActivationSequence==sequence))return;
        w.FighterAbilityStops.Add(new(w.TimeUs,sequence,blocker.Id));
    }
    public static void Validate(WorldState w){
        if(w.FighterAbilityStops is null||w.FighterAbilityStops.Count>50000||w.FighterAbilityStops.Select(s=>s.ActivationSequence).Distinct().Count()!=w.FighterAbilityStops.Count)
            throw new EngineException("CHECKPOINT_FIGHTER_STOP","Unique bounded interrupted activations required.");
        foreach(var stop in w.FighterAbilityStops){
            var activation=w.FighterActivations.SingleOrDefault(a=>a.Sequence==stop.ActivationSequence);var blocker=w.Effects.SingleOrDefault(e=>e.Id==stop.BlockerEffectId);
            var ship=activation is null?null:w.Ships.Single(s=>s.Id==activation.SquadronId);var ability=ship?.Abilities.Single(a=>a.Id==activation!.AbilityId);
            var effects=w.Effects.Where(e=>e.CauseId==stop.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            if(activation is null||ability is null||!IsMwd(ability)||stop.Sequence is null||stop.Sequence<=stop.ActivationSequence||stop.Sequence>w.EventSequence
                ||stop.TimeUs<activation.TimeUs||stop.TimeUs>=activation.BusyUntilUs||stop.TimeUs>w.TimeUs||blocker is null||!ActionConstraintSystem.StopsMwd(blocker,ability)||blocker.TargetId!=ship!.Id
                ||blocker.StartEventSequence>=stop.Sequence||blocker.EndEventSequence is long end&&end<stop.Sequence||effects.Length!=2
                ||effects.Any(e=>e.SourceId!=ship.Id||e.AbilityId!=ability.Id||e.Status!="ended"||e.EndedAtUs!=stop.TimeUs||e.EndReason!="PROPULSION_INHIBITED"
                    ||e.EndCauseEffectId!=blocker.Id||e.EndEventSequence is null||e.EndEventSequence>=stop.Sequence))
                throw new EngineException("CHECKPOINT_FIGHTER_STOP","Interrupted fighter movement lacks matching source, paid payloads or lifecycle.");
        }
        foreach(var e in w.Effects.Where(e=>e.EndReason=="PROPULSION_INHIBITED")){
            var a=w.Ships.Single(s=>s.Id==e.SourceId).Abilities.Single(a=>a.Id==e.AbilityId);
            if(IsMwd(a)&&!w.FighterAbilityStops.Any(s=>s.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture)==e.CauseId))
                throw new EngineException("CHECKPOINT_FIGHTER_STOP","Missing interrupted fighter activation.");
        }
    }
}
