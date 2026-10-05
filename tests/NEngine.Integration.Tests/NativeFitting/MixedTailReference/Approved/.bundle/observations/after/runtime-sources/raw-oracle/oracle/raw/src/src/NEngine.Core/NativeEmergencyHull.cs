using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeEmergencyHullBinding(string Policy,EveOnlineGraphInput Offline);

/// <summary>Single-use native hull protection; the exact burnout deadline is an explicit experiment.</summary>
public static class NativeEmergencyHull
{
    public const string Policy="experimental-ehe-paid-cycle-end-burnout-v1";
    public static readonly (EffectChannel Channel,int Attribute)[] Channels=[
        (EffectChannel.HullEm,974),(EffectChannel.HullExplosive,975),
        (EffectChannel.HullKinetic,976),(EffectChannel.HullThermal,977)];

    public static NativeEmergencyHullBinding Compile(SdeStore store,EveFitRequest fit,string id,string policy)
    {
        if(policy!=Policy)throw new EngineException("NATIVE_EMERGENCY_HULL_POLICY","Explicit single-use cycle-end burnout experiment required.");
        var item=fit.Items.Single(i=>i.Id==id);
        if(!item.Online||item.Active||item.Overheated||item.ChargeTypeId is not null)
            throw new EngineException("NATIVE_EMERGENCY_HULL_SELECTION","Inactive cold uncharged energizer required.");
        var compiled=new EveFitting(store).Compile(fit);
        var graph=compiled.ExportGraph().Graph;
        EveEmergencyHullEnergizer.Validate(graph,graph.Items.Single(i=>i.Id=="module."+id),store.Read("dogmaEffects",EveEmergencyHullEnergizer.EffectId),true);
        return new(policy,EveOnlineGraph.Compile(store,fit,id,false));
    }

    public static bool Is(WorldState w,ShipState s,AbilityState a)=>w.FittingGraphs.GetValueOrDefault(s.Id)?.EmergencyHull.ContainsKey(a.Id)==true;
    public static string? ActivationFailure(WorldState w,ShipState s,AbilityState a)=>Is(w,s,a)&&a.Activations!=0?"EMERGENCY_HULL_ALREADY_USED":null;

    public static void Validate(NativeMotionBinding native,ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        if(native.EmergencyHull is null||!native.EmergencyHull.Keys.Order(StringComparer.Ordinal).SequenceEqual(native.ActivationCosts.Where(p=>p.Value.EffectId==EveEmergencyHullEnergizer.EffectId).Select(p=>p.Key).Order(StringComparer.Ordinal)))
            throw new EngineException("NATIVE_EMERGENCY_HULL_BINDING","Exactly the native energizer abilities require single-use bindings.");
        foreach(var (id,b) in native.EmergencyHull){
            var p=b?.Offline;var a=ship.Abilities.SingleOrDefault(a=>a.Id==id);
            if(b is null||b.Policy!=Policy||p is null||a is null||p.RuleVersion!=EveOnlineGraph.RuleVersion||p.Source!=native.Snapshot.Source||p.ModuleId!=id||p.Online
                ||p.BaseFitHash!=native.Snapshot.FitHash||Wire.Hash(p.Request)!=p.BaseFitHash||p.Before.FitHash!=p.BaseFitHash||p.After.FitHash!=p.ChangedFitHash
                ||p.Before.TargetCountLimits!=p.After.TargetCountLimits||p.Patch.ModuleId!="module."+id||p.Patch.Nodes.Any(n=>n.After.Online)
                ||p.Request.Items.Single(i=>i.Id==id) is not {Online:true,Active:false,Overheated:false,ChargeTypeId:null}
                ||a.Effects.Count!=4||!a.Effects.Select(e=>e.Channel).Order().SequenceEqual(Channels.Select(c=>c.Channel).Order())
                ||native.ChargeVariants.ContainsKey(id)||native.ScriptVariants.ContainsKey(id)||native.Propulsion.ContainsKey(id))
                throw new EngineException("NATIVE_EMERGENCY_HULL_BINDING","Source-bound four-channel single-use module and offline transition required.");
            foreach(var key in new[]{6,73,9,1014,974,975,976,977}){
                var trace=new DogmaEvaluator(native.Snapshot.Graph).Evaluate("module."+id,key);
                if(!p.Before.Attributes.TryGetValue(trace.Key,out var before)||!DogmaTraceComparison.Exact(trace,before)||!double.IsFinite(trace.Value)
                    ||key==9&&(trace.UnitId!=113||trace.Value<=0)||key==1014&&trace.Value!=1||key>=974&&trace.Value is <0 or >1)
                    throw new EngineException("NATIVE_EMERGENCY_HULL_BINDING","Explicit native energizer source values and durability required.");
            }
            var off=EveOnlineGraph.ApplyAll(native.Snapshot.Graph,[p.Patch]);var eval=new DogmaEvaluator(off);
            foreach(var t in p.After.Attributes.Values)
                if(!DogmaTraceComparison.Exact(eval.Evaluate(t.Key[..t.Key.LastIndexOf('/')],t.AttributeId),t))
                    throw new EngineException("NATIVE_EMERGENCY_HULL_BINDING","Offline graph differs from source-bound traces.");
        }
    }

    public static void Initialize(NativeMotionBinding native,ShipState ship)
    {
        foreach(var id in native.EmergencyHull.Keys){
            var capacity=new DogmaEvaluator(native.Snapshot.Graph).Evaluate("module."+id,9).Value;
            if(ship.ModuleThermal.TryGetValue(id,out var thermal)){
                if(thermal.Capacity!=capacity)throw new EngineException("NATIVE_EMERGENCY_HULL_BINDING","Thermal and single-use durability capacities differ.");
            }else ship.ModuleThermal.Add(id,new(capacity,capacity,capacity));
        }
    }

    public static IEnumerable<(ShipState Ship,AbilityState Ability)> Pending(WorldState w)=>w.Ships.OrderBy(s=>s.Id,StringComparer.Ordinal)
        .SelectMany(s=>s.Abilities.Where(a=>Is(w,s,a)&&a.Activations==1&&!ModuleThermal.IsBurned(s,a.Id)).OrderBy(a=>a.Id,StringComparer.Ordinal).Select(a=>(s,a)));

    public static void ApplyBurnout(WorldState w,ModuleBurnout record)
    {
        var ship=w.Ships.Single(s=>s.Id==record.ShipId);
        ship.ModuleThermal[record.ModuleId]=ship.ModuleThermal[record.ModuleId] with{Hitpoints=0};
        ModuleThermal.Burn(w,record);
    }

    public static void ValidateHistory(WorldState w)
    {
        void Check(bool valid){if(!valid)throw new EngineException("CHECKPOINT_EMERGENCY_HULL","Single-use payment, protection deadline or burnout differs from retained history.");}
        foreach(var s in w.Ships)foreach(var a in s.Abilities.Where(a=>Is(w,s,a))){
            Check(a.Activations is 0 or 1&&(!a.Active||a.Activations==0)&&s.ModuleThermal.ContainsKey(a.Id));
            var effects=w.Effects.Where(e=>e.SourceId==s.Id&&e.AbilityId==a.Id).ToArray();
            var burn=w.ModuleBurnouts.SingleOrDefault(b=>b.ShipId==s.Id&&b.ModuleId==a.Id);
            if(a.Activations==0){Check(effects.Length==0&&burn?.RuleVersion!=Policy);continue;}
            Check(a.ReadyAtUs>0);
            Check(effects.All(e=>e.ActivationOrdinal==1&&e.ExpiresAtUs==a.ReadyAtUs&&e.TargetId==s.Id));
            if(burn is null)Check(a.ReadyAtUs>w.TimeUs&&!ModuleThermal.IsBurned(s,a.Id));
            else if(burn.RuleVersion==Policy)Check(burn.TimeUs==a.ReadyAtUs&&burn.TimeUs<=w.TimeUs&&burn.ActivationCount==1&&burn.PaidReadyAtUs==a.ReadyAtUs);
            else Check(burn.RuleVersion==ModuleThermal.RuleVersion&&burn.TimeUs<=a.ReadyAtUs);
        }
        foreach(var b in w.ModuleBurnouts.Where(b=>b.RuleVersion==Policy)){
            var s=w.Ships.SingleOrDefault(s=>s.Id==b.ShipId);var a=s?.Abilities.SingleOrDefault(a=>a.Id==b.ModuleId);
            Check(s is not null&&a is not null&&Is(w,s,a)&&a.Activations==1&&a.ReadyAtUs==b.TimeUs);
        }
    }
}
