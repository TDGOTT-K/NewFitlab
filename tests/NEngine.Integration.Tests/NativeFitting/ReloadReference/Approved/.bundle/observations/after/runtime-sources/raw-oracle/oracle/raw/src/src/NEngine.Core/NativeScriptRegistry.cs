using NEngine.Core.Dogma;
using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record NativeScriptVariant(EveScriptGraphInput? Input,AbilityState Template)
{
    public EveFocusedScriptGraphInput? FocusedInput {get;init;}
    public EveHicModeGraphInput? HicModeInput {get;init;}
    [JsonIgnore] public EveScriptGraphPatch Patch=>Input is not null&&FocusedInput is null&&HicModeInput is null?Input.Patch:Input is null&&FocusedInput is not null&&HicModeInput is null?FocusedInput.Patch:Input is null&&FocusedInput is null&&HicModeInput is not null?HicModeInput.Patch:throw new EngineException("NATIVE_SCRIPT_REGISTRY","Exactly one typed script source required.");
    [JsonIgnore] public int? ScriptTypeId=>Input is not null?Input.After.ScriptTypeId:FocusedInput is not null?FocusedInput.DestinationScriptTypeId:HicModeInput!.DestinationScriptTypeId;
    [JsonIgnore] public DogmaTrace ReloadMilliseconds=>Input is not null?Input.After.ReloadMilliseconds:FocusedInput is not null?FocusedInput.ReloadMilliseconds:HicModeInput!.ReloadMillisecondsAfter;
    public DogmaGraph Apply(DogmaGraph graph)=>HicModeInput is null?EveScriptGraph.ApplyAll(graph,[Patch]):EveHicModeGraph.ApplyAll(graph,[Patch]);
}
public sealed record NativeScriptRegistry(string InitialKey,Dictionary<string,NativeScriptVariant> Variants) { public string Policy {get;init;}=NativeScriptRegistries.RuleVersion; }
public static class NativeScriptRegistries
{
    public const string RuleVersion="native-script-registry-v1";
    public static string Key(int? type)=>type is int id?EveAmmoCargo.PoolKey(id):"none";
    // Numerical equality admits signed-zero JSON normalization, but never rounds nonzero values or drops metadata.
    static bool SameProjection(EveScriptProjection expected,EveScriptProjection supplied)=>supplied is not null&&supplied.Strengths is not null
        &&(expected with{Strengths=supplied.Strengths,ReloadMilliseconds=supplied.ReloadMilliseconds,CapacityCubicMeters=supplied.CapacityCubicMeters,ScriptVolumeCubicMeters=supplied.ScriptVolumeCubicMeters})==supplied
        &&expected.Strengths.Count==supplied.Strengths.Count&&expected.Strengths.All(p=>supplied.Strengths.TryGetValue(p.Key,out var value)&&value==p.Value)
        &&DogmaTraceComparison.Exact(expected.ReloadMilliseconds,supplied.ReloadMilliseconds)&&DogmaTraceComparison.Exact(expected.CapacityCubicMeters,supplied.CapacityCubicMeters)
        &&(expected.ScriptVolumeCubicMeters is null?supplied.ScriptVolumeCubicMeters is null:supplied.ScriptVolumeCubicMeters is not null&&DogmaTraceComparison.Exact(expected.ScriptVolumeCubicMeters,supplied.ScriptVolumeCubicMeters));
    public static void Validate(NativeMotionBinding binding,ShipState ship){
        if(binding.ScriptVariants is null||binding.ScriptVariants.Count>32)throw new EngineException("NATIVE_SCRIPT_REGISTRY","Bounded script registry required.");
        foreach(var (id,registry) in binding.ScriptVariants){
            var current=ship.Abilities.SingleOrDefault(a=>a.Id==id);
            if(current is null||registry?.Variants is null||registry.Variants.Count is <1 or >16||!registry.Variants.ContainsKey(registry.InitialKey)||binding.AmmoCargo is null||binding.ChargeVariants.ContainsKey(id))throw new EngineException("NATIVE_SCRIPT_REGISTRY","Script ability, initial selection and typed cargo required.");
            var cost=binding.ActivationCosts.GetValueOrDefault(id)??throw new EngineException("NATIVE_SCRIPT_REGISTRY","Activation metadata required.");
            var focused=binding.FocusedInterdiction.ContainsKey(id);
            var hicMode=registry.Policy==NativeHicModeVariants.Policy;
            if(!hicMode&&registry.Policy!=(focused?NativeFocusedScriptVariants.Policy:RuleVersion))throw new EngineException("NATIVE_SCRIPT_REGISTRY","Script registry policy differs from source kind.");
            foreach(var (key,v) in registry.Variants){
                if(v is null)throw new EngineException("NATIVE_SCRIPT_REGISTRY","Null script variant.");
                if(hicMode){NativeHicModeVariants.Validate(binding,ship,current,registry,key,v);continue;}
                if(v.HicModeInput is not null)throw new EngineException("NATIVE_SCRIPT_REGISTRY","Unexpected HIC mode source on another registry policy.");
                if(focused){NativeFocusedScriptVariants.Validate(binding,ship,current,registry,key,v);continue;}
                if(v?.FocusedInput is not null)throw new EngineException("NATIVE_SCRIPT_REGISTRY","Unexpected focused source on ordinary script.");
                if(v?.Input?.Patch is null||v.Template is null||v.Input.RuleVersion!=EveScriptGraph.RuleVersion||v.Input.Source!=binding.Snapshot.Source||v.Input.BaseFitHash!=binding.Snapshot.FitHash||Wire.Hash(v.Input.Request)!=v.Input.BaseFitHash
                    ||v.Input.ModuleId!=id||key!=Key(v.Input.After.ScriptTypeId)||v.Input.RequestedScriptTypeId!=v.Input.After.ScriptTypeId||registry.InitialKey!=Key(v.Input.Before.ScriptTypeId)||v.Input.After.EffectId!=cost.EffectId||cost.AttributeId!=6)
                    throw new EngineException("NATIVE_SCRIPT_REGISTRY","Script variant source or identity differs.");
                var graph=EveScriptGraph.ApplyAll(binding.Snapshot.Graph,[v.Input.Patch]);var item=v.Input.Request.Items.Single(i=>i.Id==id);
                var projected=EveScriptGraph.ProjectNative(graph,item with{ChargeTypeId=v.Input.RequestedScriptTypeId},cost.EffectId);
                var before=EveScriptGraph.ProjectNative(binding.Snapshot.Graph,item,cost.EffectId);
                if(!SameProjection(projected,v.Input.After)||!SameProjection(before,v.Input.Before)||projected.CycleSeconds!=before.CycleSeconds||projected.CapacitorPerCycle!=before.CapacitorPerCycle||projected.OptimalMeters!=before.OptimalMeters||projected.FalloffMeters!=before.FalloffMeters)
                    throw new EngineException("NATIVE_SCRIPT_REGISTRY","Script projections or fixed activation/range inputs differ.");
                if(key!="none"&&(!ship.AmmoCargo.ContainsKey(key)||binding.AmmoCargo.Entries.Single(e=>e.PoolKey==key).UnitCubicMeters!=projected.ScriptVolumeCubicMeters!.Value))throw new EngineException("NATIVE_SCRIPT_REGISTRY","Script cargo pool/volume missing.");
                var t=v.Template;var computer=EveWeaponComputer.Recognized(cost.EffectId);var local=cost.EffectId==2670||computer;
                var expected=projected.Strengths.Where(p=>computer||cost.EffectId is 6423 or 6424||p.Value!=0).Select(p=>new EffectPayload(p.Key.ToString(),p.Key,t.CycleUs,1,p.Value,"default",!local,local?"paid_cycle":"fixed",null,local?null:projected.FalloffMeters){LocalWeaponBoost=computer,LocalSensorBoost=local&&!computer,RemoteSensorBoost=cost.EffectId==6427,RemoteTrackingBoost=cost.EffectId==6428,SensorDampening=cost.EffectId==6422}).OrderBy(p=>p.RuleId,StringComparer.Ordinal).ToArray();
                if(t.Mechanism!=(local?"selfEffect":"effect")||t.Ammo!=0||t.AmmoPerActivation!=0||t.ReloadSettings is not null||t.CycleUs!=checked((long)Math.Round(projected.CycleSeconds*1e6))||t.CapacitorCost!=projected.CapacitorPerCycle||t.Range!=projected.OptimalMeters
                    ||!t.Effects.OrderBy(p=>p.RuleId,StringComparer.Ordinal).SequenceEqual(expected)||Wire.Hash(t with{Effects=current.Effects})!=Wire.Hash(current))throw new EngineException("NATIVE_SCRIPT_REGISTRY","Script ability template differs from native inputs or changes unrelated state.");
                var baseline=new DogmaEvaluator(binding.Snapshot.Graph);baseline.EvaluateAll();var evaluated=new DogmaEvaluator(graph);evaluated.EvaluateAll();var original=baseline.Traces();var changed=evaluated.Traces();
                if(original.Keys.Union(changed.Keys).Where(k=>!k.StartsWith("module."+id+"/",StringComparison.Ordinal)&&!k.StartsWith("charge."+id+"/",StringComparison.Ordinal)).Any(k=>Wire.Hash(original.GetValueOrDefault(k))!=Wire.Hash(changed.GetValueOrDefault(k))))throw new EngineException("NATIVE_SCRIPT_REGISTRY","Script variant changes another item in inactive baseline.");
                if(key==registry.InitialKey&&Wire.Hash(t)!=Wire.Hash(current))throw new EngineException("NATIVE_SCRIPT_REGISTRY","Initial script template differs from ability.");
            }
            ship.ScriptSelections.Add(id,registry.InitialKey);
        }
    }
}
