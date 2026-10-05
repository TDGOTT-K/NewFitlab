using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record FighterShieldAmount(string MemberId,double Before,double After,double BeforeCapacity,double BeforeSeconds);
public sealed record FighterShieldChange(string SquadronId,long TimeUs,long Sequence,RechargeTiming Timing,List<FighterShieldAmount> Members);

/// <summary>Independent member shield anchors, sharing the engine recharge and capacity rules.</summary>
public static class FighterShieldSystem
{
    public const string Policy="continuous_member_shield_experiment_v1";
    public const string CarrierPolicy="live_carrier_weapons_motion_and_shields_v4";
    public static bool Enabled(ShipState ship)=>ship.Fighter?.Settings.MemberShieldRecharge is not null;
    public static List<FighterMember> Materialize(List<FighterMember> members,long timeUs)=>members.Select(m=>m.ShieldRecharge is {} r
        ?m with{Defense=m.Defense with{Layers=m.Defense.Layers.Select((l,i)=>i==0?l with{Hitpoints=r.At(timeUs)}:l).ToList()}}:m).ToList();
    public static void Materialize(ShipState ship,long timeUs){
        if(!Enabled(ship))return;
        ship.Fighter=ship.Fighter! with{Members=Materialize(ship.Fighter.Members,timeUs)};ship.Hitpoints=ship.Fighter.Hitpoints;
    }
    public static FighterMember Changed(FighterMember member,double before,long timeUs){
        if(member.ShieldRecharge is not {} r)return member;
        var amount=member.Defense.Layers[0].Hitpoints;
        if(amount!=before)r=r with{AnchorAmount=amount,AnchorUs=timeUs};
        if(member.Defense.Destroyed)r=r with{StoppedAtUs=r.StoppedAtUs??timeUs};
        return member with{ShieldRecharge=r};
    }
    public static void Stop(ShipState ship,long timeUs){
        if(!Enabled(ship))return;
        ship.Fighter=ship.Fighter! with{Members=ship.Fighter.Members.Select(m=>Changed(m,m.ShieldRecharge!.At(timeUs),timeUs)).ToList()};
    }
    public static void Overlay(WorldState world,ShipState ship,AttributeDocument graph){
        if(ship.Fighter?.Settings.MemberShieldRecharge is not {} baseline)return;
        var capacity=baseline.Capacity;var seconds=baseline.RechargeSeconds;
        if(world.NativeFighters.TryGetValue(ship.Id,out var binding)&&binding.Experiment.CarrierUpdates==CarrierPolicy){
            var owner=world.Ships.Single(s=>s.Id==binding.OwnerId);var e=new DogmaEvaluator(NativeDroneRuntime.CarrierGraph(world,owner));
            var c=e.Evaluate("fighter."+binding.Roster.Id,263);var t=e.Evaluate("fighter."+binding.Roster.Id,479);
            if(c.UnitId!=113||t.UnitId!=101)throw new EngineException("NATIVE_FIGHTER_SHIELD","Member shield units differ from source contract.");
            capacity=c.Value;seconds=t.Value/1000;
        }
        RechargeTimingSystem.ValidateCapacity(capacity);RechargeTimingSystem.ValidateSeconds(seconds);
        var target=graph.Objects.Single(o=>o.Id=="target");
        target.Attributes["shieldCapacity"]=new("hp",new(){Value=capacity,Unit="hp"});
        target.Attributes["shieldRechargeTime"]=new("s",new(){Value=seconds,Unit="s"});
    }
    static (double Capacity,double Seconds) Parameters(CapabilitySnapshot view){
        var capacity=view.Attributes["target/shieldCapacity"].Final.Value;var seconds=view.Attributes["target/shieldRechargeTime"].Final.Value;
        RechargeTimingSystem.ValidateCapacity(capacity);RechargeTimingSystem.ValidateSeconds(seconds);return(capacity,seconds);
    }
    static List<string> Effects(WorldState world,string id)=>world.Effects.Where(e=>e.TargetId==id&&e.Status=="active"&&e.Channel is EffectChannel.ShieldCapacity or EffectChannel.ShieldRechargeTime)
        .Select(e=>e.Id).Order(StringComparer.Ordinal).ToList();
    static List<FighterShieldAmount> Amounts(List<FighterMember> members,double capacity)=>members.Where(m=>!m.Defense.Destroyed).Select(m=>{
        var r=m.ShieldRecharge!;var before=m.Defense.Layers[0].Hitpoints;
        return new FighterShieldAmount(m.Id,before,RechargeTimingSystem.TransitionAmount(before,r.Capacity,capacity),r.Capacity,r.RechargeSeconds);
    }).ToList();
    static List<FighterMember> Apply(List<FighterMember> members,FighterShieldChange change)=>members.Select(m=>{
        var amount=change.Members.SingleOrDefault(a=>a.MemberId==m.Id);if(amount is null)return m;
        return m with{ShieldRecharge=m.ShieldRecharge! with{AnchorUs=change.TimeUs,AnchorAmount=amount.After,Timing=change.Timing},
            Defense=m.Defense with{Layers=m.Defense.Layers.Select((l,i)=>i==0?l with{Capacity=change.Timing.Capacity,Hitpoints=amount.After}:l).ToList()}};
    }).ToList();
    public static FighterShieldChange? Reconcile(WorldState world,ShipState ship){
        if(!Enabled(ship)||ship.Destroyed)return null;
        var (capacity,seconds)=Parameters(ship.Capabilities!);
        if(ship.Fighter!.Members.Where(m=>!m.Defense.Destroyed).All(m=>m.ShieldRecharge!.Capacity==capacity&&m.ShieldRecharge.RechargeSeconds==seconds))return null;
        if(world.FighterShieldChanges.Count>=50000)throw new EngineException("FIGHTER_SHIELD_BUDGET","Member resource history budget exceeded.");
        Materialize(ship,world.TimeUs);
        var timing=new RechargeTiming(world.TimeUs,seconds,capacity,Effects(world,ship.Id),world.EventSequence+1);
        var change=new FighterShieldChange(ship.Id,world.TimeUs,world.EventSequence+1,timing,Amounts(ship.Fighter.Members,capacity));
        ship.Fighter=ship.Fighter with{Members=Apply(ship.Fighter.Members,change)};ship.Hitpoints=ship.Fighter.Hitpoints;
        world.FighterShieldChanges.Add(change);return change;
    }
    public static List<FighterMember> ValidateChange(WorldState world,ShipState ship,List<FighterMember> members,FighterShieldChange change){
        RechargeTimingSystem.ValidateSample(change.Timing,change.TimeUs,world.TimeUs,world.EventSequence);
        var history=NativeDroneRuntime.Historical(world,change.Sequence) with{TimeUs=change.TimeUs,
            Effects=world.Effects.Where(e=>e.StartEventSequence<change.Sequence&&(e.EndEventSequence is null||e.EndEventSequence>change.Sequence)).Select(e=>e with{Status="active"}).ToList()};
        var (capacity,seconds)=Parameters(EffectSystem.Query(history,ship.Id));
        if(change.TimeUs!=change.Timing.TimeUs||change.Sequence!=change.Timing.EventSequence||capacity!=change.Timing.Capacity||seconds!=change.Timing.Seconds
            ||!change.Timing.EffectIds.SequenceEqual(Effects(history,ship.Id))||Wire.Hash(Amounts(members,capacity))!=Wire.Hash(change.Members)
            ||members.Where(m=>!m.Defense.Destroyed).All(m=>m.ShieldRecharge!.Capacity==capacity&&m.ShieldRecharge.RechargeSeconds==seconds))
            throw new EngineException("CHECKPOINT_FIGHTER_SHIELD","Member shield transition differs from historical graph or absolute resource amount.");
        return Apply(members,change);
    }
    public static void ValidateHistory(WorldState world){
        var changes=world.FighterShieldChanges;
        if(changes.Count>50000||changes.Select(c=>c.Sequence).Distinct().Count()!=changes.Count||changes.Any(c=>c.TimeUs<0||c.TimeUs>world.TimeUs||c.Sequence<=0||c.Sequence>world.EventSequence
            ||c.Timing is null||c.Members is null||c.Members.Count is <1 or >12||c.Members.Any(m=>m is null)
            ||!world.Ships.Any(s=>s.Id==c.SquadronId&&Enabled(s))||world.FighterDamageHistory.Any(d=>d.Sequence==c.Sequence)
            ||world.FighterServices.Any(s=>s.StartSequence==c.Sequence||s.EndSequence==c.Sequence)))
            throw new EngineException("CHECKPOINT_FIGHTER_SHIELD","Invalid member resource identities, times or budget.");
        foreach(var ship in world.Ships.Where(Enabled))ValidateCoverage(world,ship);
    }
    // A self-consistent forged member state must not erase an entire temporary curve.
    // Compare the final parameters at every source boundary, including changes that
    // expired before the checkpoint. Simultaneous source effects reconcile atomically.
    static void ValidateCoverage(WorldState world,ShipState ship){
        var points=new List<(long Time,long Sequence)>();
        foreach(var e in world.Effects.Where(e=>e.TargetId==ship.Id&&e.Channel is EffectChannel.ShieldCapacity or EffectChannel.ShieldRechargeTime)){
            points.Add((e.StartedAtUs,e.StartEventSequence??throw new EngineException("CHECKPOINT_FIGHTER_SHIELD","Shield effect start event missing.")));
            if(e.EndEventSequence is long end)points.Add((e.EndedAtUs!.Value,end));
        }
        if(world.NativeFighters.TryGetValue(ship.Id,out var binding)&&binding.Experiment.CarrierUpdates==CarrierPolicy){
            var owner=binding.OwnerId;
            points.AddRange(world.ModuleBurnouts.Where(x=>x.ShipId==owner).Select(x=>(x.TimeUs,x.Sequence)));
            points.AddRange(world.ModeHistory.Where(x=>x.ShipId==owner).Select(x=>(x.TimeUs,x.EffectSequence)));
            points.AddRange(world.OverloadRequests.Where(x=>x.ShipId==owner).Select(x=>(x.TimeUs,x.Sequence)));
            foreach(var c in world.WeaponHeatCycles.Where(x=>x.ShipId==owner)){
                points.Add((c.StartedAtUs,c.ActivationSequence));if(c.EndSequence is long end)points.Add((c.EndedAtUs!.Value,end));
            }
            points.AddRange(world.ScriptChanges.Where(x=>x.ShipId==owner&&x.Status=="completed").Select(x=>(x.ResolvedAtUs!.Value,x.EndSequence!.Value)));
            points.AddRange(world.ChargeChanges.Where(x=>x.ShipId==owner&&x.Status=="completed").Select(x=>(x.ResolvedAtUs!.Value,x.EndSequence!.Value)));
        }
        foreach(var group in points.GroupBy(p=>p.Time).OrderBy(g=>g.Key)){
            var time=group.Key;
            if(ship.Destroyed&&ship.Fighter!.ChangedAtUs<=time)continue;
            var sequence=group.Max(p=>p.Sequence)+1;
            var historical=NativeDroneRuntime.Historical(world,sequence) with{TimeUs=time,Effects=world.Effects.Where(e=>e.StartedAtUs<=time&&(e.EndedAtUs is null||e.EndedAtUs>time)).Select(e=>e with{Status="active"}).ToList()};
            var (capacity,seconds)=Parameters(EffectSystem.Query(historical,ship.Id));
            var sample=world.FighterShieldChanges.Where(c=>c.SquadronId==ship.Id&&c.TimeUs<=time).OrderBy(c=>c.Sequence).LastOrDefault();
            var baseline=ship.Fighter!.Settings.MemberShieldRecharge!;
            if(capacity!=(sample?.Timing.Capacity??baseline.Capacity)||seconds!=(sample?.Timing.Seconds??baseline.RechargeSeconds))
                throw new EngineException("CHECKPOINT_FIGHTER_SHIELD","Member parameter history omits a source transition.");
        }
    }
    public static void ValidateCurrent(WorldState world,ShipState ship){
        if(!Enabled(ship)){
            if(ship.Fighter!.Members.Any(m=>m.ShieldRecharge is not null))throw new EngineException("CHECKPOINT_FIGHTER_SHIELD","Unconfigured member recharge.");
            return;
        }
        var (capacity,seconds)=Parameters(EffectSystem.Query(world,ship.Id));
        foreach(var m in ship.Fighter!.Members){
            var r=m.ShieldRecharge;
            if(r is null||r.Definition!=ship.Fighter.Settings.MemberShieldRecharge||r.Capacity!=m.Defense.Layers[0].Capacity||r.At(world.TimeUs)!=m.Defense.Layers[0].Hitpoints
                ||m.Defense.Destroyed!=(r.StoppedAtUs is not null)||!m.Defense.Destroyed&&(r.Capacity!=capacity||r.RechargeSeconds!=seconds))
                throw new EngineException("CHECKPOINT_FIGHTER_SHIELD","Member recharge state differs from current parameters or life state.");
        }
    }
}
