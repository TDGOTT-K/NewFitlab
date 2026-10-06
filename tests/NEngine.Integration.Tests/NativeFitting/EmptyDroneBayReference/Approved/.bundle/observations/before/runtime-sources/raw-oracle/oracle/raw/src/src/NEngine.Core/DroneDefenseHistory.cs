using System.Diagnostics.CodeAnalysis;
using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Replays all defense layers and shield curves against source-bound capacity changes. Sampled damage provenance remains a separate validation obligation.</summary>
public static class DroneDefenseHistory
{
    public const string Version="native-drone-defense-history-v3";
    static void Need([DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("CHECKPOINT_DRONE_DEFENSE_HISTORY","Drone defense history differs from its source graph, recorded writes or final state.");}
    sealed class Cursor(ShipState initial){
        public ShipState Ship=Wire.Clone(initial);
        public LayeredDefense Defense {get=>Ship.Defense!;set=>Ship.Defense=value;}
        public bool Destroyed {get=>Ship.Destroyed;set=>Ship.Destroyed=value;}
        public string Status=initial.Drone!.Status;
        public readonly string Owner=initial.Drone!.Settings.OwnerId;
    }
    public static void Validate(WorldState initial,WorldState world){
        var ids=initial.NativeDrones.Where(p=>p.Value.Experiment.DefenseCapacityPolicy==DefenseCapacitySystem.Policy).Select(p=>p.Key).ToHashSet(StringComparer.Ordinal);
        if(ids.Count==0){Need(world.ModeEventJournal?.Events.All(e=>e.DefenseCapacity is null&&e.Kind!="DefenseCapacityChanged"||e.SourceId is not null&&CommandBursts.CapacityReceiver(initial,e.SourceId)) is not false);return;}
        Need(world.ModeEventJournal is {});
        var events=world.ModeEventJournal!.Events;Need(events is not null&&events.Count==world.EventSequence);
        RepairSystem.Validate(world);
        var cursors=initial.Ships.Where(s=>ids.Contains(s.Id)).ToDictionary(s=>s.Id,s=>new Cursor(s),StringComparer.Ordinal);
        Dictionary<string,double> Capacities(string id,long sequence){
            var history=NativeDroneRuntime.Historical(world,sequence);var owner=history.Ships.Single(s=>s.Id==cursors[id].Owner);
            var binding=initial.NativeDrones[id];var evaluator=new DogmaEvaluator(NativeDroneRuntime.CarrierGraph(history,owner));
            var result=new Dictionary<string,double>{{"armor",evaluator.Evaluate(binding.Body.GraphItemId,265).Value},{"hull",evaluator.Evaluate(binding.Body.GraphItemId,9).Value}};
            foreach(var v in result.Values)RechargeTimingSystem.ValidateCapacity(v);return result;
        }
        void CurrentSource(string id,long sequence,long time){
            var c=cursors[id];if(c.Destroyed)return;var expected=Capacities(id,sequence);
            Need(c.Defense.Layers.Where(l=>l.Name is "armor" or "hull").All(l=>l.Capacity==expected[l.Name]));
            if(c.Ship.ShieldRecharge is {} shield){
                var history=NativeDroneRuntime.Historical(world,sequence) with{TimeUs=time,Effects=world.Effects.Where(e=>e.StartEventSequence<sequence&&(e.EndEventSequence is null||e.EndEventSequence>=sequence)).Select(e=>e with{Status="active"}).ToList()};
                var view=EffectSystem.Query(history,id).Attributes;
                Need(shield.Capacity==view["target/shieldCapacity"].Final.Value&&shield.RechargeSeconds==view["target/shieldRechargeTime"].Final.Value);
            }
        }
        long lastSequence=0,lastTime=0;
        foreach(var group in events.GroupBy(e=>e.TimeUs)){
            Need(group.Key>=lastTime&&group.Key<=world.TimeUs);lastTime=group.Key;
            foreach(var e in group){
                Need(e.Sequence==++lastSequence);
                Need((e.Kind=="DefenseCapacityChanged")==(e.DefenseCapacity is not null));
                Need((e.Kind=="RechargeTimingChanged")==(e.RechargeTiming is not null));
                if(e.TargetId is not null&&cursors.TryGetValue(e.TargetId,out var advancing))ResourceSystem.Materialize(advancing.Ship,e.TimeUs);
                if(e.Repair is {} header&&ids.Contains(header.TargetId))
                    Need(e.Kind is "RepairApplied" or "RepairCancelled"&&e.SourceId==header.SourceId&&e.TargetId==header.TargetId&&e.EntityId==header.RepairId&&e.CauseId==header.CauseId);
                // Native ship burst transitions belong to mandatory WorldReplay; keep all drone checks here.
                if(e.DefenseCapacity is {} change&&!(e.SourceId is not null&&CommandBursts.CapacityReceiver(initial,e.SourceId))){
                    Need(e.SourceId is not null&&cursors.ContainsKey(e.SourceId)&&e.TargetId==e.SourceId&&e.EntityId is null&&e.CauseId is null&&e.Amount is null&&e.Reason==DefenseCapacitySystem.Policy);
                    var c=cursors[e.SourceId];Need(!c.Destroyed&&change.Policy==DefenseCapacitySystem.Policy&&change.Layers is not null);
                    var capacity=Capacities(e.SourceId,e.Sequence);
                    var expected=c.Defense.Layers.Where(l=>l.Name is "armor" or "hull").Where(l=>l.Capacity!=capacity[l.Name])
                        .Select(l=>new DefenseCapacityLayerChange(l.Name,l.Capacity,capacity[l.Name],l.Hitpoints,RechargeTimingSystem.TransitionAmount(l.Hitpoints,l.Capacity,capacity[l.Name]))).ToArray();
                    Need(expected.Length>0&&change.Layers.SequenceEqual(expected));
                    c.Defense=c.Defense with{Layers=c.Defense.Layers.Select(l=>expected.FirstOrDefault(x=>x.Layer==l.Name) is {} x?l with{Capacity=x.Capacity,Hitpoints=x.Hitpoints}:l).ToList()};
                }
                if(e.TargetId is not null&&cursors.TryGetValue(e.TargetId,out var target)){
                    if(e.Kind=="RechargeTimingChanged"&&e.RechargeTiming is {Resource:"shield"} timingChange){
                        var r=target.Ship.ShieldRecharge;var timing=timingChange.Timing;
                        Need(!target.Destroyed&&r is not null&&e.SourceId==e.TargetId&&e.EntityId=="shield"&&e.Reason==ResourceSystem.RuleVersion);
                        RechargeTimingSystem.ValidateSample(timing,e.TimeUs,world.TimeUs,world.EventSequence);
                        RechargeTimingSystem.ValidateHistoricalSample(world,target.Ship,EffectChannel.ShieldRechargeTime,timing);
                        Need(timing.TimeUs==e.TimeUs&&timing.EventSequence==e.Sequence&&timingChange.BeforeCapacity==r.Capacity&&timingChange.BeforeSeconds==r.RechargeSeconds
                            &&timingChange.BeforeAmount==target.Defense.Layers[0].Hitpoints&&(timing.Seconds!=r.RechargeSeconds||timing.Capacity!=r.Capacity));
                        var after=RechargeTimingSystem.TransitionAmount(timingChange.BeforeAmount,r.Capacity,timing.Capacity);
                        Need(timingChange.Amount==after&&e.Amount==after);
                        target.Ship.ShieldRecharge=r with{AnchorUs=e.TimeUs,AnchorAmount=after,Timing=Wire.Clone(timing)};
                        target.Defense=target.Defense with{Layers=target.Defense.Layers.Select((l,i)=>i==0?l with{Capacity=timing.Capacity,Hitpoints=after}:l).ToList()};
                    }else if(e.Kind=="LayeredDamageResolved"){
                        Need(!target.Destroyed&&e.LayeredDamage is {});
                        var damage=e.LayeredDamage!;Need(damage.Layers is {Count:3}&&damage.Defense is {});LayeredDamage.Validate(damage.Defense);
                        DroneDamageHistory.Validate(world,e);
                        Need(damage.Contributions is not null);var incoming=DamageVector.Zero;
                        foreach(var contribution in damage.Contributions){Need(contribution is not null&&contribution.Damage is not null);contribution.Damage.Validate();incoming+=contribution.Damage;}
                        Need(incoming==damage.Incoming);
                        Need(damage.Layers.Select(l=>l.Layer).SequenceEqual(new[]{"shield","armor","hull"}));
                        var before=damage.Defense with{Layers=damage.Defense.Layers.Select((l,i)=>l with{Hitpoints=target.Defense.Layers[i].Hitpoints}).ToList()};
                        Need(before.Layers.Select(l=>l.Capacity).SequenceEqual(target.Defense.Layers.Select(l=>l.Capacity)));
                        var calculated=LayeredDamage.Apply(before,damage.Incoming) with{Contributions=damage.Contributions,DefenseEffects=damage.DefenseEffects};
                        Need(Wire.Hash(calculated)==Wire.Hash(damage)&&e.Amount==calculated.AppliedHitpoints);
                        var previousShield=target.Defense.Layers[0].Hitpoints;
                        target.Defense=target.Defense with{Layers=target.Defense.Layers.Select((l,i)=>l with{Hitpoints=calculated.Defense.Layers[i].Hitpoints}).ToList()};
                        ResourceSystem.ShieldChanged(target.Ship,previousShield,e.TimeUs);
                    }else if(e.Kind=="RepairApplied"&&e.Repair is {} repair&&repair.Layer is "shield" or "armor" or "hull"){
                        Need(!target.Destroyed&&repair.Status=="applied"&&repair.Requested is double&&double.IsFinite(repair.Requested.Value)&&repair.Requested.Value>=0);
                        var stored=world.Repairs.Where(r=>r.Id==repair.RepairId).ToArray();Need(stored.Length==1);
                        var r=stored[0];Need(r.SourceId==e.SourceId&&r.TargetId==e.TargetId&&r.AbilityId==repair.AbilityId&&r.CauseId==e.CauseId&&r.Payload.Layer==repair.Layer&&r.Status=="applied"&&r.ResolvedAtUs==e.TimeUs);
                        Need(repair.SourceId==e.SourceId&&repair.TargetId==e.TargetId&&repair.CauseId==e.CauseId&&repair.RepairId==e.EntityId&&repair.Reason is null&&e.Reason is null
                            &&Wire.Hash(repair.Sample)==Wire.Hash(r.ResolutionSample)&&Wire.Hash(repair.ApplicationSample)==Wire.Hash(r.ApplicationSample)
                            &&repair.Requested==(r.ApplicationSample?.Application.EffectiveAmount??r.ResolutionSample?.Amount));
                        var layer=target.Defense.Layers.Single(l=>l.Name==repair.Layer);var applied=Math.Min(repair.Requested.Value,layer.Capacity-layer.Hitpoints);
                        Need(repair.Before==layer.Hitpoints&&repair.Applied==applied&&repair.After==layer.Hitpoints+applied&&repair.Wasted==repair.Requested.Value-applied&&e.Amount==applied);
                        var previousShield=target.Defense.Layers[0].Hitpoints;
                        target.Defense=target.Defense with{Layers=target.Defense.Layers.Select(l=>l.Name==layer.Name?l with{Hitpoints=repair.After!.Value}:l).ToList()};
                        ResourceSystem.ShieldChanged(target.Ship,previousShield,e.TimeUs);
                    }else if(e.Kind=="ShipDestroyed"){
                        Need(!target.Destroyed&&target.Defense.Layers[2].Hitpoints==0);target.Destroyed=true;ResourceSystem.Stop(target.Ship,e.TimeUs);
                    }
                }
                if(e.Kind=="DroneStateChanged"&&e.Drone is {} transition&&cursors.TryGetValue(transition.DroneId,out var drone)){
                    Need(e.SourceId==transition.OwnerId&&e.TargetId==transition.DroneId&&e.EntityId is null&&e.Amount is null&&e.Reason==transition.Reason);
                    Need(transition.OwnerId==drone.Owner&&transition.Previous==drone.Status);drone.Status=transition.Current;
                    if(transition.Reason=="CARRIER_LOST_IN_BAY"){
                        Need(!drone.Destroyed&&transition.Previous=="in_bay"&&transition.Current=="destroyed"&&events.Any(d=>d.Kind=="ShipDestroyed"&&d.TargetId==drone.Owner&&d.TimeUs==e.TimeUs&&d.Sequence<e.Sequence));
                        var previousShield=drone.Defense.Layers[0].Hitpoints;
                        drone.Destroyed=true;drone.Defense=drone.Defense with{Layers=drone.Defense.Layers.Select(l=>l with{Hitpoints=0}).ToList()};
                        ResourceSystem.ShieldChanged(drone.Ship,previousShield,e.TimeUs);ResourceSystem.Stop(drone.Ship,e.TimeUs);
                    }
                }
            }
            foreach(var (id,c) in cursors)if(group.Any(e=>e.SourceId==c.Owner&&e.Kind is "CycleModeStarted" or "CycleModeEnded" or "BastionCycleStarted" or "BastionCycleEnded"))CurrentSource(id,lastSequence+1,group.Key);
        }
        foreach(var (id,c) in cursors){
            ResourceSystem.Materialize(c.Ship,world.TimeUs);CurrentSource(id,world.EventSequence+1,world.TimeUs);var saved=world.Ships.Single(s=>s.Id==id);Need(saved.Defense is {}&&saved.Destroyed==c.Destroyed&&saved.Drone?.Status==c.Status);
            Need(saved.Defense.Layers.SequenceEqual(c.Defense.Layers)&&saved.Hitpoints==c.Defense.TotalHitpoints&&Wire.Hash(saved.ShieldRecharge)==Wire.Hash(c.Ship.ShieldRecharge));
        }
        DirectDamageHistory.ValidateDroneCompleteness(world,ids);
        MissileDeliveryHistory.Validate(world,ids);
        foreach(var repair in world.Repairs.Where(r=>ids.Contains(r.TargetId)&&r.Status=="applied"&&r.Payload.Layer is "shield" or "armor" or "hull"))
            Need(events.Count(e=>e.Kind=="RepairApplied"&&e.Repair?.RepairId==repair.Id)==1);
    }
}
