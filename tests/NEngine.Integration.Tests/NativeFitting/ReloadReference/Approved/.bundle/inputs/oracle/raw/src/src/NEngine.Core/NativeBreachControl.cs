using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeBreachControlBinding(string Policy,EveOnlineGraphInput Offline);

/// <summary>Single-use native pod protection with an explicit cycle-end burnout policy.</summary>
public static class NativeBreachControl
{
    public const string Policy="experimental-breach-control-paid-cycle-end-burnout-v1";
    public const long DurationUs=120_000_000;

    public static NativeBreachControlBinding Compile(SdeStore store,EveFitRequest fit,string id,string policy)
    {
        if(policy!=Policy)throw new EngineException("NATIVE_BREACH_CONTROL_POLICY","Explicit single-use cycle-end burnout experiment required.");
        var item=fit.Items.SingleOrDefault(i=>i.Id==id);
        if(item is null||!item.Online||item.Active||item.Overheated||item.ChargeTypeId is not null)
            throw new EngineException("NATIVE_BREACH_CONTROL_SELECTION","Inactive cold uncharged breach control required.");
        var graph=new EveFitting(store).Compile(fit).ExportGraph().Graph;
        EveBreachControl.Validate(graph,graph.Items.Single(i=>i.Id=="module."+id),store.Read("dogmaEffects",EveBreachControl.EffectId),true);
        var evaluator=new DogmaEvaluator(graph);
        if(evaluator.Evaluate("module."+id,73).Value*1000!=DurationUs)
            throw new EngineException("NATIVE_BREACH_CONTROL_DURATION","Source-bound 120-second protection required.");
        return new(policy,EveOnlineGraph.Compile(store,fit,id,false));
    }

    public static bool Is(WorldState world,ShipState ship,AbilityState ability)=>world.FittingGraphs.GetValueOrDefault(ship.Id)?.BreachControl.ContainsKey(ability.Id)==true;
    public static string? ActivationFailure(WorldState world,ShipState ship,AbilityState ability)=>Is(world,ship,ability)&&ability.Activations!=0?"BREACH_CONTROL_ALREADY_USED":null;

    public static void Evaluate(NativeMotionBinding native,DogmaEvaluator evaluator)
    {
        if(native.BreachControl.Count==0)return;
        evaluator.Evaluate("ship",6255);
        foreach(var id in native.BreachControl.Keys)
            foreach(var attribute in new[]{6,73,9,6257})evaluator.Evaluate("module."+id,attribute);
    }

    public static void Validate(NativeMotionBinding native,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool value){if(!value)throw new EngineException("NATIVE_BREACH_CONTROL_BINDING","Source-bound single-use pod protection and offline transition required.");}
        Need(native.BreachControl is not null&&native.ActivationCosts is not null);
        Need(native.BreachControl!.Keys.Order(StringComparer.Ordinal).SequenceEqual(native.ActivationCosts!
            .Where(p=>p.Value.EffectId==EveBreachControl.EffectId).Select(p=>p.Key).Order(StringComparer.Ordinal)));
        foreach(var (id,binding) in native.BreachControl){
            var offline=binding?.Offline;var ability=ship.Abilities.SingleOrDefault(a=>a.Id==id);
            Need(binding is not null&&binding.Policy==Policy&&offline is not null&&ability is not null);
            Need(offline!.RuleVersion==EveOnlineGraph.RuleVersion&&offline.Source==native.Snapshot.Source
                &&offline.ModuleId==id&&!offline.Online&&offline.BaseFitHash==native.Snapshot.FitHash
                &&Wire.Hash(offline.Request)==offline.BaseFitHash&&offline.Before.FitHash==offline.BaseFitHash
                &&offline.After.FitHash==offline.ChangedFitHash&&offline.Before.TargetCountLimits==offline.After.TargetCountLimits
                &&offline.Patch.ModuleId=="module."+id&&offline.Patch.Nodes.All(n=>!n.After.Online)
                &&offline.Request.Items.SingleOrDefault(i=>i.Id==id) is {Online:true,Active:false,Overheated:false,ChargeTypeId:null}
                &&ability!.Mechanism=="selfEffect"&&ability.Range==0&&ability.CycleUs==DurationUs
                &&ability.Effects.Count==1&&!native.ChargeVariants.ContainsKey(id)&&!native.ScriptVariants.ContainsKey(id)
                &&!native.Propulsion.ContainsKey(id));
            var payload=ability!.Effects.Single();
            Need(payload.Channel==EffectChannel.BreacherReceived&&payload.DurationMode=="paid_cycle"&&payload.DurationUs==DurationUs
                &&payload.Chance==1&&payload.StackingGroup=="default"&&!payload.MaintainRange&&payload.FalloffMeters is null&&payload.CommandBurst is null
                &&payload.Propulsion is null&&payload.Ecm is null&&!payload.LocalSensorBoost&&!payload.LocalWeaponBoost
                &&!payload.RemoteSensorBoost&&!payload.SensorDampening&&!payload.RemoteTrackingBoost);
            var evaluator=new DogmaEvaluator(native.Snapshot.Graph);
            foreach(var (attribute,unit) in new[]{(6,114),(73,101),(9,113),(6257,105)}){
                var trace=evaluator.Evaluate("module."+id,attribute);
                Need(trace.UnitId==unit&&double.IsFinite(trace.Value)&&trace.Origin!="declared_dogma_default"
                    &&offline.Before.Attributes.TryGetValue(trace.Key,out var before)&&DogmaTraceComparison.Exact(trace,before)
                    &&traces.TryGetValue(trace.Key,out var retained)&&DogmaTraceComparison.Exact(trace,retained));
                Need(attribute switch{
                    6=>trace.Value>=0&&trace.Value==ability.CapacitorCost,
                    73=>trace.Value*1000==DurationUs,
                    9=>trace.Value>0,
                    6257=>trace.Value is >=-100 and <=0&&trace.Value==payload.Percent,
                    _=>false});
            }
            var receiver=evaluator.Evaluate("ship",6255);
            Need(receiver.UnitId==108&&double.IsFinite(receiver.Value)&&receiver.Value is >=0 and <=1
                &&traces.TryGetValue(receiver.Key,out var retainedReceiver)&&DogmaTraceComparison.Exact(receiver,retainedReceiver)
                &&native.Snapshot.Graph.Definitions.TryGetValue(6255,out var definition)&&definition.DefaultValue==1&&definition.Stackable
                &&!native.Snapshot.Graph.Modifiers.Any(m=>m.EffectId==EveBreachControl.EffectId&&m.SourceId=="module."+id&&m.TargetAttribute==6255));
            var graph=EveOnlineGraph.ApplyAll(native.Snapshot.Graph,[offline.Patch]);var after=new DogmaEvaluator(graph);
            foreach(var trace in offline.After.Attributes.Values)
                Need(DogmaTraceComparison.Exact(after.Evaluate(trace.Key[..trace.Key.LastIndexOf('/')],trace.AttributeId),trace));
        }
    }

    public static void Initialize(NativeMotionBinding native,ShipState ship)
    {
        var evaluator=new DogmaEvaluator(native.Snapshot.Graph);
        foreach(var id in native.BreachControl.Keys){
            var trace=evaluator.Evaluate("module."+id,9);
            if(trace.UnitId!=113||!double.IsFinite(trace.Value)||trace.Value<=0||trace.Origin=="declared_dogma_default")
                throw new EngineException("NATIVE_BREACH_CONTROL_BINDING","Explicit native module durability required.");
            if(ship.ModuleThermal.TryGetValue(id,out var thermal)){
                if(thermal.Capacity!=trace.Value)throw new EngineException("NATIVE_BREACH_CONTROL_BINDING","Thermal and single-use durability capacities differ.");
            }else ship.ModuleThermal.Add(id,new(trace.Value,trace.Value,trace.Value));
        }
    }

    public static void Overlay(DogmaGraph graph,IReadOnlyList<EffectState> effects)
    {
        foreach(var effect in effects.Where(e=>e.Channel==EffectChannel.BreacherReceived&&e.Status=="active").OrderBy(e=>e.Id,StringComparer.Ordinal)){
            var module="module."+effect.AbilityId;var source=graph.Items.SingleOrDefault(i=>i.Id==module);
            if(source is null||!source.Online||effect.SourceId!=effect.TargetId||!double.IsFinite(effect.Percent)||effect.Percent is < -100 or >0
                ||!graph.Definitions.TryGetValue(6255,out var receiver)||receiver.UnitId!=108||receiver.DefaultValue!=1||!receiver.Stackable
                ||!graph.Definitions.TryGetValue(6257,out var bonus)||bonus.UnitId!=105
                ||graph.Modifiers.Any(m=>m.EffectId==EveBreachControl.EffectId&&m.SourceId==module&&m.TargetAttribute==6255))
                throw new EngineException("NATIVE_BREACH_CONTROL_BINDING","Active source-bound self receiver and nonduplicated native modifier required.");
            var sample=new DogmaEvaluator(graph).Evaluate(module,6257);
            if(sample.Value!=effect.Percent)throw new EngineException("NATIVE_BREACH_CONTROL_BINDING","Paid receiver strength differs from the native module graph.");
            graph.Modifiers.Add(EveBreachControl.Modifier(module) with{Id="external."+effect.Id+".breachControl"});
        }
    }

    public static IEnumerable<(ShipState Ship,AbilityState Ability)> Pending(WorldState world)=>world.Ships.OrderBy(s=>s.Id,StringComparer.Ordinal)
        .SelectMany(s=>s.Abilities.Where(a=>Is(world,s,a)&&a.Activations==1&&!ModuleThermal.IsBurned(s,a.Id))
            .OrderBy(a=>a.Id,StringComparer.Ordinal).Select(a=>(s,a)));

    public static void ApplyBurnout(WorldState world,ModuleBurnout record)
    {
        var ship=world.Ships.Single(s=>s.Id==record.ShipId);
        ship.ModuleThermal[record.ModuleId]=ship.ModuleThermal[record.ModuleId] with{Hitpoints=0};
        ModuleThermal.Burn(world,record);
    }

    public static void ValidateHistory(WorldState world)
    {
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool value){if(!value)throw new EngineException("CHECKPOINT_BREACH_CONTROL","Single-use payment, protection deadline or burnout differs from retained history.");}
        foreach(var ship in world.Ships)foreach(var ability in ship.Abilities.Where(a=>Is(world,ship,a))){
            Need(ability.Activations is 0 or 1&&(!ability.Active||ability.Activations==0)&&ship.ModuleThermal.ContainsKey(ability.Id));
            var effects=world.Effects.Where(e=>e.SourceId==ship.Id&&e.AbilityId==ability.Id).ToArray();
            var burns=world.ModuleBurnouts.Where(b=>b.ShipId==ship.Id&&b.ModuleId==ability.Id).ToArray();
            Need(burns.Length<=1);var burn=burns.SingleOrDefault();
            if(ability.Activations==0){Need(effects.Length==0&&burn?.RuleVersion!=Policy);continue;}
            Need(ability.ReadyAtUs>0&&effects.Length==1&&effects[0].Channel==EffectChannel.BreacherReceived
                &&effects[0].ActivationOrdinal==1&&effects[0].TargetId==ship.Id&&effects[0].ExpiresAtUs==ability.ReadyAtUs
                &&effects[0].StartedAtUs>=0&&effects[0].StartedAtUs<=long.MaxValue-DurationUs
                &&effects[0].StartedAtUs+DurationUs==ability.ReadyAtUs);
            if(burn is null)Need(ability.ReadyAtUs>world.TimeUs&&!ModuleThermal.IsBurned(ship,ability.Id));
            else if(burn.RuleVersion==Policy)Need(burn.TimeUs==ability.ReadyAtUs&&burn.TimeUs<=world.TimeUs
                &&burn.ActivationCount==1&&burn.PaidReadyAtUs==ability.ReadyAtUs);
            else Need(burn.RuleVersion==ModuleThermal.RuleVersion&&burn.TimeUs<=ability.ReadyAtUs);
            if(burn is not null)Need(effects[0].Status=="ended"
                &&(effects[0].EndReason=="SOURCE_UNAVAILABLE"&&effects[0].EndedAtUs<=burn.TimeUs
                    ||effects[0].EndReason=="MODULE_BURNED_OUT"&&effects[0].EndedAtUs==burn.TimeUs&&effects[0].EndEventSequence>burn.Sequence));
        }
        foreach(var burn in world.ModuleBurnouts.Where(b=>b.RuleVersion==Policy)){
            var ship=world.Ships.SingleOrDefault(s=>s.Id==burn.ShipId);var ability=ship?.Abilities.SingleOrDefault(a=>a.Id==burn.ModuleId);
            Need(ship is not null&&ability is not null&&Is(world,ship!,ability!)&&ability!.Activations==1&&ability.ReadyAtUs==burn.TimeUs);
        }
    }
}
