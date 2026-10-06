using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class NativeFocusedScriptVariants
{
    public const string Policy="focused-hic-shared-script-exchange-experiment-v1";
    static string Canonical(DogmaGraph graph)=>Wire.Hash(graph with{Items=graph.Items.OrderBy(i=>i.Id,StringComparer.Ordinal).ToList(),Modifiers=graph.Modifiers.OrderBy(m=>m.Id,StringComparer.Ordinal).ToList()});
    public static void Validate(NativeMotionBinding binding,ShipState ship,AbilityState current,NativeScriptRegistry registry,string key,NativeScriptVariant variant)
    {
        var input=variant?.FocusedInput;
        if(variant is null||variant.Input is not null||variant.Template is null||input?.Before is null||input.After is null||input.Patch is null
            ||input.ReloadMilliseconds is null||input.CapacityCubicMeters is null||input.ScriptVolumeCubicMeters is null
            ||input.RuleVersion!=EveFocusedScriptGraph.RuleVersion||input.Scope!="focused_script_substitution_source_only_no_runtime_exchange"
            ||input.Source!=binding.Snapshot.Source||input.After.Source!=input.Source||input.ModuleId!=current.Id
            ||Wire.Hash(input.Before)!=Wire.Hash(binding.FocusedInterdiction[current.Id])||input.BeforeTracesHash!=binding.Snapshot.BaseTracesHash
            ||input.DestinationScriptTypeId!=input.After.ScriptTypeId||input.Patch.ScriptAfter?.TypeId!=input.DestinationScriptTypeId
            ||input.Patch.ModuleBefore.Id!="module."+current.Id||key!=NativeScriptRegistries.Key(input.DestinationScriptTypeId)
            ||registry.InitialKey!=NativeScriptRegistries.Key(input.Before.ScriptTypeId)||!ship.AmmoCargo.ContainsKey(key))
            throw new EngineException("NATIVE_HIC_SCRIPT_REGISTRY","Focused script source, identity, policy or initial binding differs.");
        var template=variant.Template;
        if(Wire.Hash(template with{CycleUs=current.CycleUs,Range=current.Range,CapacitorCost=current.CapacitorCost,Effects=current.Effects})!=Wire.Hash(current)
            ||key==registry.InitialKey&&Wire.Hash(template)!=Wire.Hash(current))
            throw new EngineException("NATIVE_HIC_SCRIPT_REGISTRY","Script template changes unrelated ability state.");
        var graph=EveScriptGraph.ApplyAll(binding.Snapshot.Graph,[input.Patch]);
        if(Canonical(graph)!=Canonical(input.After.Inactive.Graph))throw new EngineException("NATIVE_HIC_SCRIPT_REGISTRY","Patched graph differs from retained destination source.");
        var evaluator=new DogmaEvaluator(graph);
        foreach(var attribute in input.After.Inactive.EvaluationKeys){var slash=attribute.LastIndexOf('/');evaluator.Evaluate(attribute[..slash],int.Parse(attribute[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
        var traces=evaluator.Traces();var baseline=binding.Snapshot.EvaluateBase(binding.Snapshot.Source);
        var changes=baseline.Keys.Union(traces.Keys).Where(k=>Wire.Hash(baseline.GetValueOrDefault(k))!=Wire.Hash(traces.GetValueOrDefault(k))).Order(StringComparer.Ordinal).ToArray();
        if(Wire.Hash(traces)!=input.AfterTracesHash||input.AfterTracesHash!=input.After.Inactive.BaseTracesHash||!changes.SequenceEqual(input.ChangedAttributes)
            ||changes.Any(k=>!k.StartsWith("module."+current.Id+"/",StringComparison.Ordinal)&&!k.StartsWith("charge."+current.Id+"/",StringComparison.Ordinal)))
            throw new EngineException("NATIVE_HIC_SCRIPT_REGISTRY","Complete traces or substitution scope differs.");
        var reload=evaluator.Evaluate("module."+current.Id,1795);var capacity=evaluator.Evaluate("module."+current.Id,38);var volume=evaluator.Evaluate("charge."+current.Id,161);
        if(!DogmaTraceComparison.Exact(reload,input.ReloadMilliseconds)||reload.UnitId!=101||!double.IsFinite(reload.Value)||reload.Value is <0 or >3600000
            ||!DogmaTraceComparison.Exact(capacity,input.CapacityCubicMeters)||capacity.UnitId!=9||capacity.Value<=0
            ||!DogmaTraceComparison.Exact(volume,input.ScriptVolumeCubicMeters)||volume.UnitId!=9||volume.Value<=0||volume.Value>capacity.Value
            ||binding.AmmoCargo!.Entries.Single(e=>e.PoolKey==key).UnitCubicMeters!=volume.Value)
            throw new EngineException("NATIVE_HIC_SCRIPT_REGISTRY","Native script clock or cargo volume differs.");
        var inputs=new Dictionary<string,EveFocusedInterdictionInput>(binding.FocusedInterdiction,StringComparer.Ordinal){[current.Id]=input.After};
        var costs=new Dictionary<string,NativeActivationCost>(binding.ActivationCosts,StringComparer.Ordinal){[current.Id]=new(input.After.TargetEffectId,6)};
        var patched=binding with{Snapshot=input.After.Inactive,FocusedInterdiction=inputs,ActivationCosts=costs,ScriptVariants=[]};
        NativeFocusedInterdiction.Evaluate(patched,evaluator);
        if(template.CapacitorCost!=NativeActivationCostGraph.Read(current.Id,costs[current.Id],evaluator.Traces()))
            throw new EngineException("NATIVE_HIC_SCRIPT_REGISTRY","Variant payment differs from its native discharge trace.");
        NativeFocusedInterdiction.ValidateSource(patched,ship with{Abilities=ship.Abilities.Select(a=>a.Id==current.Id?template:a).ToList()},current.Id,input.After,evaluator.Traces());
    }
}
