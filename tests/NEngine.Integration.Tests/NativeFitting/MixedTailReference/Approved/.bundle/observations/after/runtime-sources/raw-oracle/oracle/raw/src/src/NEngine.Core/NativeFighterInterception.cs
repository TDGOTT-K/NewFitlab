using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class NativeFighterInterception
{
    public const string Policy="scripted-fitted-missile-primary-linear-interception-v8";
    public static bool Is(WorldState world,ShipState source,AbilityState ability)=>ability.Id=="interception"&&world.NativeFighters.TryGetValue(source.Id,out var b)&&b.Experiment.Policy==Policy;
    public static void ValidateDefinition(WorldState world,ShipState source,AbilityState ability){
        if(!ability.Effects.Any(p=>p.FighterInterception))return;
        if(!Is(world,source,ability)||ability.Mechanism!="effect"||ability.Effects.Count!=3
            ||!ability.Effects.Select(p=>p.Channel).Order().SequenceEqual(new[]{EffectChannel.MaxSpeed,EffectChannel.WarpScrambleStatus,EffectChannel.MwdInhibit}.Order())
            ||ability.Effects.Any(p=>!p.FighterInterception||p.Chance!=1||!p.MaintainRange||p.DurationUs!=ability.CycleUs))
            throw new EngineException("FIGHTER_INTERCEPTION_DEFINITION","Interception requires the complete sourced native three-effect bundle.");
    }
    public static AbilityDefinition Build(NativeFighterBinding binding,Func<string,double,string,string> value){
        var effect=binding.Tackle.Records.Single(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id==6464).Row;
        var p=EveFighterInterception.Project(binding.Snapshot,binding.Roster,binding.AbilityMetadata,effect);
        if(p.PerMemberSpeedPercent*p.MaximumMembers<-100)throw new EngineException("FIGHTER_INTERCEPTION_WEB_POLICY","Linear member aggregation cannot produce a negative speed multiplier.");
        var duration=value("interception.duration",p.CycleSeconds,"s");var chance=value("interception.chance",1,"scalar");
        return new(){Id="interception",Mechanism="effect",Ammo=0,AmmoPerActivation=0,FighterAbility=new(0),
            Stats=new(){["cycle"]=duration,["range"]=value("interception.range",p.RangeMeters,"m"),["capacitorCost"]=value("interception.cost",0,"gj")},
            Effects=[new(){Id="interception.web",Channel=EffectChannel.MaxSpeed,FighterInterception=true,DurationRef=duration,ChanceRef=chance,PercentRef=value("interception.perMemberWeb",p.PerMemberSpeedPercent,"scalar"),StackingGroup="webifier",MaintainRange=true},
                new(){Id="interception.warp",Channel=EffectChannel.WarpScrambleStatus,FighterInterception=true,DurationRef=duration,ChanceRef=chance,WarpStrengthRef=value("interception.strength",p.WarpDisruptionStrength,"scalar"),MaintainRange=true},
                new(){Id="interception.mwd",Channel=EffectChannel.MwdInhibit,FighterInterception=true,DurationRef=duration,ChanceRef=chance,MaintainRange=true}]};
    }
    public static IReadOnlyList<EffectPayload>? Sample(WorldState world,ShipState source,AbilityState ability,int? members=null){
        if(!Is(world,source,ability))return null;
        var count=members??source.Fighter!.LivingMembers;
        if(count is <0 or >12)throw new EngineException("FIGHTER_INTERCEPTION_MEMBERS","Bounded member snapshot required.");
        return ability.Effects.Select(p=>p.Channel==EffectChannel.MaxSpeed?p with{Percent=AttributeEvaluator.Finite(p.Percent*count)}:p).ToArray();
    }
    public static string? TargetFailure(WorldState world,ShipState target,EffectPayload p){
        if(!p.FighterInterception)return null;
        if(target.Fighter is null&&target.Drone is null)return "FIGHTER_INTERCEPTION_TARGET_CLASS";
        if(target.Fighter is not null&&FighterTackle.TargetFailure(target) is string reason)return reason;
        if(target.Drone is not null&&!world.NativeDrones.ContainsKey(target.Id))return "WARP_NATIVE_RECEIVER_REQUIRED";
        if(new[]{EffectChannel.MaxSpeed,EffectChannel.WarpScrambleStatus,EffectChannel.MwdInhibit}.Any(c=>target.EffectImmunities.Contains(c)))return "FIGHTER_INTERCEPTION_IMMUNE";
        if(new[]{EffectChannel.MaxSpeed,EffectChannel.WarpScrambleStatus,EffectChannel.MwdInhibit}.Any(c=>target.EffectResistances.GetValueOrDefault(c)!=0))return "FIGHTER_INTERCEPTION_RECEIVER_POLICY_REQUIRED";
        return null;
    }
    public static void ValidateHistory(WorldState world){
        foreach(var (id,binding) in world.NativeFighters.Where(p=>p.Value.Experiment.Policy==Policy)){
            var source=world.Ships.Single(s=>s.Id==id);var ability=source.Abilities.Single(a=>a.Id=="interception");
            var activations=world.FighterActivations.Where(a=>a.SquadronId==id&&a.AbilityId==ability.Id).OrderBy(a=>a.Sequence).ToArray();
            var effects=world.Effects.Where(e=>e.SourceId==id&&e.AbilityId==ability.Id).ToArray();
            if(effects.Length!=activations.Length*3)throw new EngineException("CHECKPOINT_FIGHTER_INTERCEPTION","Each paid interception requires its complete three-effect receipt.");
            foreach(var a in activations){
                var rows=effects.Where(e=>e.CauseId==a.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();var expected=Sample(world,source,ability,a.Members.Count)!;
                if(rows.Length!=3||rows.Select(e=>e.TargetId).Distinct().Count()!=1||rows.Select(e=>e.RuleId).Distinct().Count()!=3
                    ||rows.Any(e=>!e.FighterInterception||e.StartedAtUs!=a.TimeUs||!expected.Any(p=>p.RuleId==e.RuleId&&p.Channel==e.Channel&&p.Percent==e.Percent&&p.WarpStrength==e.WarpStrength&&e.ExpiresAtUs==a.TimeUs+p.DurationUs))
                    ||rows.Select(e=>(e.Status,e.EndedAtUs,e.EndReason)).Distinct().Count()!=1)
                    throw new EngineException("CHECKPOINT_FIGHTER_INTERCEPTION","Interception target, member sample or unified lifetime differs from history.");
            }
        }
    }
}
