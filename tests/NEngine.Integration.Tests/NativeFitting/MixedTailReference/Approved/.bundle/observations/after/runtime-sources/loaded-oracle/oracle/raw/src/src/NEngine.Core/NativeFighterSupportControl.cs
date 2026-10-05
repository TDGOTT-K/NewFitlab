using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Fixed fitted source, linear per-member web/point policy; existing receivers own target application.</summary>
public static class NativeFighterSupportControl
{
    public const string Policy="scripted-fitted-support-linear-web-and-point-v10";
    public static bool Is(WorldState world,ShipState source,AbilityState ability)=>ability.Id is "web" or "warp_disrupt"
        &&world.NativeFighters.TryGetValue(source.Id,out var b)&&b.Experiment.Policy==Policy;
    public static AbilityDefinition Build(NativeFighterBinding binding,Func<string,double,string,string> value){
        var slot=binding.AbilityMetadata.Abilities.Single(a=>a.Slot==0);
        if(slot.Duration?.EffectId is not (6435 or 6436))throw new EngineException("FIGHTER_SUPPORT_CONTROL_SOURCE","Web or warp disruptor primary required.");
        var effect=binding.Tackle.Records.Single(r=>r.Source.Table=="dogmaEffects"&&r.Source.Id==slot.Duration.EffectId).Row;
        var p=EveFighterSupport.Project(binding.Snapshot,binding.Roster,binding.AbilityMetadata,effect);
        var web=p.Role=="web";
        if(web?(p.SpeedPercent is null||p.FalloffMeters is null||p.ReceiverAttributeId!=2115||p.SpeedPercent*p.MaximumMembers<-100):
            p.Role!="warp_disrupt"||p.WarpStrength is null||(long)p.WarpStrength*p.MaximumMembers>1_000_000_000)
            throw new EngineException("FIGHTER_SUPPORT_CONTROL_SOURCE","Bounded source web or per-member integral strength required.");
        var duration=value(p.Role+".duration",p.CycleSeconds,"s");
        return new(){Id=p.Role,Mechanism="effect",Ammo=0,AmmoPerActivation=0,FighterAbility=new(0),
            Stats=new(){["cycle"]=duration,["range"]=value(p.Role+".optimal",p.OptimalMeters,"m"),["capacitorCost"]=value(p.Role+".cost",0,"gj")},
            EffectFalloffRef=web?value("web.falloff",p.FalloffMeters!.Value,"m"):null,
            Effects=[new(){Id=p.Role,Channel=web?EffectChannel.MaxSpeed:EffectChannel.WarpScrambleStatus,FighterSupportControl=true,
                DurationRef=duration,ChanceRef=value(p.Role+".chance",1,"scalar"),MaintainRange=true,
                PercentRef=web?value("web.perMember",p.SpeedPercent!.Value,"scalar"):null,StackingGroup=web?"webifier":null,
                WarpStrengthRef=web?null:value("warp_disrupt.perMember",p.WarpStrength!.Value,"scalar")} ]};
    }
    public static void ValidateDefinition(WorldState world,ShipState source,AbilityState ability){
        if(!ability.Effects.Any(p=>p.FighterSupportControl))return;
        if(!Is(world,source,ability)||ability.Mechanism!="effect"||ability.Effects.Count!=1||ability.Effects.Any(p=>
            !p.FighterSupportControl||p.FighterInterception||p.Chance!=1||!p.MaintainRange||p.DurationUs!=ability.CycleUs
            ||p.Channel!=(ability.Id=="web"?EffectChannel.MaxSpeed:EffectChannel.WarpScrambleStatus)))
            throw new EngineException("FIGHTER_SUPPORT_CONTROL_DEFINITION","Exactly one bound support control primary required.");
    }
    public static IReadOnlyList<EffectPayload>? Sample(WorldState world,ShipState source,AbilityState ability,int? members=null){
        if(!Is(world,source,ability))return null;
        var count=members??source.Fighter!.LivingMembers;
        if(count is <0 or >12)throw new EngineException("FIGHTER_SUPPORT_CONTROL_SAMPLE","Bounded member sample required.");
        return ability.Effects.Select(p=>p.Channel==EffectChannel.MaxSpeed?p with{Percent=AttributeEvaluator.Finite(p.Percent*count)}:
            p with{WarpStrength=checked(p.WarpStrength!.Value*count)}).ToArray();
    }
    public static string? TargetFailure(ShipState target,EffectPayload payload)=>payload.FighterSupportControl&&target.EffectImmunities.Contains(payload.Channel)?"IMMUNE":null;
    public static void ValidateHistory(WorldState world){
        foreach(var (id,binding) in world.NativeFighters.Where(p=>p.Value.Experiment.Policy==Policy)){
            var source=world.Ships.Single(s=>s.Id==id);var ability=source.Abilities.Single(a=>a.Id is "web" or "warp_disrupt");
            var activations=world.FighterActivations.Where(a=>a.SquadronId==id&&a.AbilityId==ability.Id).ToArray();
            var effects=world.Effects.Where(e=>e.SourceId==id&&e.AbilityId==ability.Id).ToArray();
            if(effects.Length!=activations.Length)throw new EngineException("CHECKPOINT_FIGHTER_SUPPORT_CONTROL","Each paid support control cycle requires one receipt.");
            foreach(var a in activations){
                var rows=effects.Where(e=>e.CauseId==a.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                if(rows.Length!=1||!rows[0].FighterSupportControl||rows[0].StartedAtUs!=a.TimeUs||rows[0].ExpiresAtUs!=a.TimeUs+ability.CycleUs)
                    throw new EngineException("CHECKPOINT_FIGHTER_SUPPORT_CONTROL","Missing or inconsistent support effect receipt.");
            }
        }
    }
}
