using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeSpoolEntry(string ShipId,string AbilityId,string Kind,string TargetId,long TimeUs,long Sequence,long ActivationOrdinal,long PriorCycles,string? Reason);
public static class NativeEntropic
{
    public const string Policy="native-entropic-boundary-stop-v1";
    public static bool Manages(WorldState world,ShipState ship,AbilityState ability)=>world.FittingGraphs.TryGetValue(ship.Id,out var b)&&Manages(b,ability.Id);
    public static bool Manages(NativeMotionBinding binding,string id)=>binding.ActivationCosts.GetValueOrDefault(id)?.EffectId==6995;
    public static void Validate(NativeMotionBinding binding,ShipState ship)
    {
        if(ship.Abilities.Any(a=>binding.Snapshot.Graph.Items.Any(i=>i.Id=="module."+a.Id&&i.GroupId==1986)&&!Manages(binding,a.Id)))
            throw new EngineException("NATIVE_ENTROPIC_BINDING","A native disintegrator cannot be relabelled as an ordinary weapon activation.");
        var abilities=ship.Abilities.Where(a=>Manages(binding,a.Id)).ToArray();
        if(abilities.Length==0?binding.EntropicPolicy is not null:binding.EntropicPolicy!=Policy)
            throw new EngineException("NATIVE_ENTROPIC_POLICY","Native disintegrators require their explicit lifecycle policy.");
        if(ship.Abilities.Any(a=>a.SpoolSettings is not null&&!Manages(binding,a.Id)))throw new EngineException("NATIVE_ENTROPIC_BINDING","Synthetic spooling cannot be attached to another native weapon.");
        var evaluator=new DogmaEvaluator(binding.Snapshot.Graph);ValidateParameters(binding,ship,evaluator);
        foreach(var a in abilities)if(a.Mechanism!="spool"||a.Turret is null||a.Turret.FalloffMeters!=0||binding.Snapshot.Graph.Items.Single(i=>i.Id=="module."+a.Id).GroupId!=1986)
            throw new EngineException("NATIVE_ENTROPIC_BINDING","Native disintegrator requires its turret and spooling state.");
    }
    public static void ValidateParameters(NativeMotionBinding binding,ShipState ship,DogmaEvaluator evaluator)
    {
        foreach(var a in ship.Abilities.Where(a=>Manages(binding,a.Id)))if(a.SpoolSettings!=EveEntropic.Settings(evaluator,"module."+a.Id))
            throw new EngineException("NATIVE_ENTROPIC_TRANSITION","Dynamic ramp parameter changes require an explicit accumulated-progress policy.");
    }
    public static void Record(WorldState world,ShipState ship,AbilityState ability,string kind,string target,long prior,string? reason=null)
    {
        if(!Manages(world,ship,ability))return;
        if(world.NativeSpoolHistory.Count>=100000)throw new EngineException("NATIVE_ENTROPIC_BUDGET","Spool history budget reached.");
        world.NativeSpoolHistory.Add(new(ship.Id,ability.Id,kind,target,world.TimeUs,world.EventSequence,ability.Activations,prior,reason));
    }
    public static void ValidateHistory(WorldState world)
    {
        if(world.NativeSpoolHistory is null||world.NativeSpoolHistory.Count>100000||world.NativeSpoolHistory.Any(e=>e is null)
            ||world.NativeSpoolHistory.Select(e=>e.Sequence).Distinct().Count()!=world.NativeSpoolHistory.Count)
            throw new EngineException("CHECKPOINT_ENTROPIC","Invalid native spool history.");
        var remaining=world.NativeSpoolHistory.ToList();
        foreach(var ship in world.Ships)foreach(var a in ship.Abilities.Where(a=>Manages(world,ship,a))){
            long cycles=0,ordinal=0,sequence=0,time=0;string? target=null;long? firedAt=null;
            foreach(var e in world.NativeSpoolHistory.Where(e=>e.ShipId==ship.Id&&e.AbilityId==a.Id)){
                remaining.Remove(e);
                if(e.Sequence<=sequence||e.Sequence>world.EventSequence||e.TimeUs<time||e.TimeUs>world.TimeUs||!world.Ships.Any(s=>s.Id==e.TargetId)
                    ||e.PriorCycles!=cycles)throw new EngineException("CHECKPOINT_ENTROPIC","Spool clock, target or prior progress differs.");
                if(e.Kind=="fired"){
                    if(e.ActivationOrdinal!=ordinal+1||e.Reason is not null||target is not null&&e.TargetId!=target)throw new EngineException("CHECKPOINT_ENTROPIC","Spool shot skips an activation or target reset.");
                    cycles++;ordinal++;target=e.TargetId;firedAt=e.TimeUs;
                }else if(e.Kind=="reset"){
                    if(cycles==0||target!=e.TargetId||e.ActivationOrdinal!=ordinal||string.IsNullOrWhiteSpace(e.Reason)||e.Reason.Length>128)throw new EngineException("CHECKPOINT_ENTROPIC","Invalid native spool reset.");
                    cycles=0;target=null;firedAt=null;
                }else throw new EngineException("CHECKPOINT_ENTROPIC","Unknown native spool transition.");
                time=e.TimeUs;sequence=e.Sequence;
            }
            if(a.Activations!=ordinal||a.Spool.CompletedCycles!=cycles||a.Spool.TargetId!=target||a.Spool.LastShotAtUs!=firedAt)
                throw new EngineException("CHECKPOINT_ENTROPIC","Saved progress differs from native activation/reset history.");
        }
        if(remaining.Count!=0)throw new EngineException("CHECKPOINT_ENTROPIC","History names a non-native disintegrator.");
    }
}
