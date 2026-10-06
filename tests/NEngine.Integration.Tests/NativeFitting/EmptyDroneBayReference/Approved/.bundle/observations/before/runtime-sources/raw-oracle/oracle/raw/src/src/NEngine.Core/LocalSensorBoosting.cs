using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class LocalSensorBoosting
{
    public const string RuleVersion="paid-local-sensor-boost-v2";
    public static void ValidatePayload(EffectPayload p){if(!p.LocalSensorBoost)return;
        if(!EveLocalSensorBoost.Mappings.Any(m=>m.Channel==p.Channel)||p.Percent<0||p.DurationMode!="paid_cycle"||p.Chance!=1||p.StackingGroup!="default"||p.MaintainRange||p.FalloffMeters is not null||p.Ecm is not null||p.RemoteSensorBoost||p.SensorDampening||p.Propulsion is not null)
            throw new EngineException("LOCAL_SENSOR_PAYLOAD","Local sensor boost requires intrinsic, deterministic paid sensor channels.");
    }
    public static double Percent(ShipState target,EffectPayload p)=>(p.LocalSensorBoost||p.LocalWeaponBoost)?p.Percent:p.Percent*(p.RemoteTrackingBoost?1:SensorDampening.StrengthMultiplier(target,p))*SensorBoosting.Multiplier(target,p);
    public static void ValidateNative(NativeMotionBinding binding,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        foreach(var a in ship.Abilities.Where(a=>a.Effects.Any(p=>p.LocalSensorBoost))){
            var module=binding.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="module."+a.Id);
            if(module is null||module.GroupId!=212||module.CategoryId!=7||module.ShipId!="ship"||!module.Online||module.Overheated||a.Mechanism!="selfEffect"||a.Range!=0||a.Effects.Any(p=>!p.LocalSensorBoost)
                ||binding.ActivationCosts is null||!binding.ActivationCosts.TryGetValue(a.Id,out var cost)||cost is not {EffectId:2670,AttributeId:6}
                ||binding.Snapshot.Graph.Modifiers.Any(m=>m.SourceId==module.Id&&m.EffectId==2670))throw new EngineException("NATIVE_LOCAL_SENSOR_BINDING","Local sensor base graph must retain an inactive cold module.");
            double Read(int id,int unit){if(!traces.TryGetValue(module.Id+"/"+id,out var t)||t.UnitId!=unit)throw new EngineException("NATIVE_LOCAL_SENSOR_BINDING","Missing local sensor source attribute.");return t.Value;}
            if(a.CycleUs!=checked((long)Math.Round(Read(73,101)*1000))||a.CapacitorCost!=Read(6,114))throw new EngineException("NATIVE_LOCAL_SENSOR_BINDING","Local sensor activation differs from fitted module.");
            var expected=EveLocalSensorBoost.Mappings.Where(m=>Read(m.Source,105)!=0).ToArray();
            if(a.Effects.Count!=expected.Length||expected.Any(m=>a.Effects.Count(p=>p.RuleId==m.Channel.ToString()&&p.Channel==m.Channel&&p.Percent==Read(m.Source,105))!=1))throw new EngineException("NATIVE_LOCAL_SENSOR_BINDING","Local sensor payload differs from six fitted source channels.");
        }
    }
    public static IReadOnlySet<string> Overlay(WorldState world,DogmaGraph graph,ShipState ship,IReadOnlyList<EffectState> effects,bool rangeOnly=false){
        var local=ship.Abilities.Where(a=>a.Effects.Any(p=>p.LocalSensorBoost)).ToDictionary(a=>a.Id,StringComparer.Ordinal);var ids=new HashSet<string>(StringComparer.Ordinal);
        if(local.Count==0)return ids;
        DogmaEvaluator? source=null;
        foreach(var e in effects.Where(e=>e.SourceId==ship.Id&&e.TargetId==ship.Id&&(!rangeOnly||e.Channel==EffectChannel.LockRange))){
            if(!local.TryGetValue(e.AbilityId,out var a))continue;
            var p=a.Effects.SingleOrDefault(p=>p.RuleId==e.RuleId&&p.Channel==e.Channel&&p.LocalSensorBoost);
            var module=graph.Items.Single(i=>i.Id=="module."+a.Id);
            if(p is null)throw new EngineException("NATIVE_LOCAL_SENSOR_BINDING","Unknown intrinsic sensor payload.");
            var attribute=EveLocalSensorBoost.Mappings.Single(m=>m.Channel==e.Channel).Source;
            if(e.Percent!=(source??=new DogmaEvaluator(graph)).Evaluate(module.Id,attribute).Value){
                // A retained cycle is sampled from its payment, while the real module has
                // already selected the next cycle's heat. Keep those two sources distinct.
                if(e.ExpiresAtUs!=world.TimeUs||!long.TryParse(e.CauseId,out var cause)
                    ||!world.WeaponHeatCycles.Any(c=>c.ShipId==ship.Id&&c.AbilityId==e.AbilityId&&c.ActivationSequence==cause&&c.Status=="completed"&&c.EndedAtUs==world.TimeUs))
                    throw new EngineException("NATIVE_LOCAL_SENSOR_BINDING","Active intrinsic sensor effect differs from selected native source parameters.");
                var paid=WeaponOverload.PaidContext(world,ship.Id,e.AbilityId,cause);
                var paidGraph=NativeModeRuntime.Graph(paid,paid.Ships.Single(s=>s.Id==ship.Id),world.FittingGraphs[ship.Id]);
                if(new DogmaEvaluator(paidGraph).Evaluate(module.Id,attribute).Value!=e.Percent)
                    throw new EngineException("NATIVE_LOCAL_SENSOR_BINDING","Retained intrinsic sensor effect differs from its paid heat sample.");
                module=module with{Id="paid."+e.Id,Attributes=new(){[attribute]=new(e.Percent,"paid_local_sensor")}};
                graph.Items.Add(module);
            }
            graph.Modifiers.Add(EveLocalSensorBoost.Modifier(module,e.Channel));ids.Add(e.Id);
        }
        return ids;
    }
    public static void ValidateHistory(WorldState world){
        foreach(var ship in world.Ships)foreach(var a in ship.Abilities.Where(a=>a.Effects.Any(p=>p.LocalSensorBoost))){
            var groups=world.Effects.Where(e=>e.SourceId==ship.Id&&e.AbilityId==a.Id).GroupBy(e=>e.ActivationOrdinal).OrderBy(g=>g.Key).ToArray();
            if(groups.LongLength!=a.Activations||groups.Where((g,i)=>g.Key!=i+1).Any())throw new EngineException("LOCAL_SENSOR_HISTORY","Every paid local sensor cycle requires a complete effect group.");
            foreach(var group in groups){var first=group.First();
                var template=ScriptSwitching.Template(world,ship,a,long.TryParse(first.CauseId,out var cause)?cause:0);
                if(group.Count()!=template.Effects.Count||!group.Select(e=>e.RuleId).Order(StringComparer.Ordinal).SequenceEqual(template.Effects.Select(p=>p.RuleId).Order(StringComparer.Ordinal))
                    ||group.Any(e=>e.TargetId!=ship.Id||e.StartedAtUs!=first.StartedAtUs||e.ExpiresAtUs!=first.ExpiresAtUs||e.CauseId!=first.CauseId||e.Status!=first.Status||e.EndedAtUs!=first.EndedAtUs||e.EndReason!=first.EndReason))
                    throw new EngineException("LOCAL_SENSOR_HISTORY","Local sensor channels must share their paid lifecycle.");
            }
        }
    }
}
