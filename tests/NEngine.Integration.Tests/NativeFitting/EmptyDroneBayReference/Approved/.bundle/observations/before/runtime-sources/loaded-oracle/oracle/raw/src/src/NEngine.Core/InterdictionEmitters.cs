namespace NEngine.Core;

public sealed record EmitterMotion(long TimeUs,long Sequence,MotionAnchor Anchor);
public sealed record InterdictionEmitterState(string EffectId,string ShipId,string AbilityId)
{
    public List<EmitterMotion> Motion { get; init; }=[];
}
public sealed record InterdictionEmitterContact(string EffectId,string ShipId,Vec3 Center,double RadiusMeters,long ExpiresAtUs);
public static class InterdictionEmitters
{
    public const string MotionRuleVersion="emitter-continuous-motion-and-ship-jump-anchors-v2";
    public static void RecordJump(WorldState world,ShipMicroJumpPlan jump)=>RecordDisplacements(world,DiscreteDisplacements.FromJump(jump));
    internal static void RecordDisplacements(WorldState world,IReadOnlyList<DiscreteDisplacement> movements){
        foreach(var trace in world.InterdictionEmitters){
            var movement=movements.SingleOrDefault(d=>d.EntityKind is "ship" or "drone" or "fighter"&&d.EntityId==trace.ShipId);if(movement is null)continue;
            var effect=world.Effects.Single(e=>e.Id==trace.EffectId);
            if(!Exists(effect,movement.Origin.TimeUs,movement.Origin.EventSequence))continue;
            var anchor=world.Ships.Single(s=>s.Id==trace.ShipId).Motion
                ??throw new EngineException("HIC_FIELD_MOTION","A transported native field requires its actual motion anchor.");
            trace.Motion.Add(new(movement.Origin.TimeUs,movement.Origin.EventSequence,anchor));
        }
    }
    public static void Record(WorldState w,CombatEvent ev){
        if(ev.Kind=="EffectStarted"&&w.Effects.SingleOrDefault(e=>e.Id==ev.EntityId) is {Emitter:not null} e){
            var ship=w.Ships.Single(s=>s.Id==e.SourceId);
            w.InterdictionEmitters.Add(new(e.Id,ship.Id,e.AbilityId){Motion=[new(w.TimeUs,ev.Sequence,ship.Motion!)]});
        }
        if(ev.Motion is {} motion&&ev.SourceId is {} id&&w.Ships.Single(s=>s.Id==id) is {Destroyed:false,SpatialPresence:"local"})
            foreach(var trace in w.InterdictionEmitters.Where(t=>t.ShipId==id&&w.Effects.Single(e=>e.Id==t.EffectId).Status=="active"&&t.Motion[^1].Anchor!=motion))trace.Motion.Add(new(w.TimeUs,ev.Sequence,motion));
    }
    public static bool Exists(EffectState e,long time,long sequence)=>e.Emitter is not null&&e.StartedAtUs<=time&&time<e.ExpiresAtUs&&e.StartEventSequence<sequence
        &&(e.EndedAtUs is null||time<e.EndedAtUs||time==e.EndedAtUs&&e.EndEventSequence>=sequence);
    public static Vec3 Position(InterdictionEmitterState e,long time,long sequence){
        var anchor=e.Motion.Last(m=>m.TimeUs<=time&&m.Sequence<sequence).Anchor;
        return MotionSystem.Sample(anchor,anchor.ResponseSeconds!.Value,time).Position;
    }
    public static IReadOnlyList<string> Covering(WorldState w,Vec3 position,long time,long sequence)=>w.InterdictionEmitters.Where(t=>{
        var e=w.Effects.Single(e=>e.Id==t.EffectId);return Exists(e,time,sequence)&&(Position(t,time,sequence)-position).Length()<=e.Emitter!.RadiusMeters;
    }).Select(t=>t.EffectId).Order(StringComparer.Ordinal).ToArray();
    public static IReadOnlyList<InterdictionEmitterContact> Observe(WorldState w,string team)=>w.InterdictionEmitters.Select(t=>(t,e:w.Effects.Single(e=>e.Id==t.EffectId)))
        .Where(x=>Exists(x.e,w.TimeUs,w.EventSequence+1)).Select(x=>new InterdictionEmitterContact(x.e.Id,x.t.ShipId,Position(x.t,w.TimeUs,w.EventSequence+1),x.e.Emitter!.RadiusMeters,x.e.ExpiresAtUs))
        .Where(c=>SensorSystem.Detects(w,team,c.Center)).OrderBy(c=>c.EffectId,StringComparer.Ordinal).ToArray();
    public static void Validate(WorldState w){
        NativeHicModeVariants.ValidateHistory(w);
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool b){if(!b)throw new EngineException("CHECKPOINT_EMITTER","Emitter identity, paid lifecycle or continuous motion history differs.");}
        var effects=w.Effects.Where(e=>e.Emitter is not null).ToArray();
        Need(w.InterdictionEmitters is not null&&w.InterdictionEmitters.Count==effects.Length&&w.InterdictionEmitters.Select(t=>t.EffectId).Distinct().Count()==effects.Length);
        foreach(var t in w.InterdictionEmitters!){
            var e=effects.SingleOrDefault(e=>e.Id==t.EffectId);Need(e is not null&&e.SourceId==t.ShipId&&e.AbilityId==t.AbilityId&&t.Motion is {Count:>0});
            var first=t.Motion[0];Need(first.TimeUs==e!.StartedAtUs&&first.Sequence==e.StartEventSequence&&first.Anchor.TimeUs<=first.TimeUs);
            var jumps=DiscreteDisplacements.History(w).Where(d=>d.EntityKind is "ship" or "drone" or "fighter"&&d.EntityId==t.ShipId&&Exists(e,d.Origin.TimeUs,d.Origin.EventSequence)).ToDictionary(d=>d.Origin.EventSequence);
            // Expired effects must retain the same jump evidence as active ones.
            Need(jumps.Keys.All(sequence=>t.Motion.Count(m=>m.Sequence==sequence)==1));
            EmitterMotion? previous=null;
            foreach(var m in t.Motion){
                Need(m.Anchor is not null&&m.Anchor.RuleVersion==MotionSystem.RuleVersion&&m.Anchor.ResponseSeconds is not null&&m.Anchor.TimeUs>=0&&m.Anchor.TimeUs<=m.TimeUs
                    &&m.TimeUs<=w.TimeUs&&m.TimeUs<=e.EndedAtUs.GetValueOrDefault(w.TimeUs)&&m.Sequence>0&&m.Sequence<=w.EventSequence&&(e.EndEventSequence is null||m.Sequence<e.EndEventSequence));
                WorldFactory.CheckVector(m.Anchor.Position);WorldFactory.CheckVector(m.Anchor.Velocity);WorldFactory.CheckVector(m.Anchor.DesiredVelocity);MotionSystem.ValidateTime(m.Anchor.ResponseSeconds!.Value);
                if(previous is not null){
                    var p=MotionSystem.Sample(previous.Anchor,previous.Anchor.ResponseSeconds!.Value,m.TimeUs);
                    Need(m.TimeUs>=previous.TimeUs&&m.Anchor.TimeUs==m.TimeUs&&m.Sequence>previous.Sequence&&p.Velocity==m.Anchor.Velocity&&m.Anchor!=previous.Anchor);
                    if(jumps.TryGetValue(m.Sequence,out var d)){
                        Need(m.TimeUs==d.Origin.TimeUs&&p.Position==d.Before&&p.Velocity==d.Velocity&&m.Anchor.Position==d.After
                            &&m.Anchor.DesiredVelocity==previous.Anchor.DesiredVelocity&&m.Anchor.ResponseSeconds==previous.Anchor.ResponseSeconds);
                    }else Need(p.Position==m.Anchor.Position);
                }
                previous=m;
            }
            if(e.Status=="active")Need(t.Motion[^1].Anchor==w.Ships.Single(s=>s.Id==t.ShipId).Motion);
        }
        foreach(var ship in w.Ships.Where(s=>w.FittingGraphs.ContainsKey(s.Id)))
        foreach(var a in ship.Abilities.Where(a=>NativeInterdictionEmitter.Manages(w.FittingGraphs[ship.Id],a.Id)&&!NativeHicModeVariants.Manages(w.FittingGraphs[ship.Id],a.Id))){
            var paid=effects.Where(e=>e.SourceId==ship.Id&&e.AbilityId==a.Id).OrderBy(e=>e.ActivationOrdinal).ToArray();
            Need(paid.LongLength==a.Activations&&paid.Select((e,i)=>e.ActivationOrdinal==i+1).All(b=>b));
            for(var i=1;i<paid.Length;i++)Need(paid[i].StartedAtUs>=paid[i-1].ExpiresAtUs);
            if(paid.Length>0)Need(a.ReadyAtUs==paid[^1].ExpiresAtUs);
        }
    }
}
