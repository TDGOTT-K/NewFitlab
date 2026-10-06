using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>Native burst adapter for the common charge registry and exchange lifecycle.</summary>
public static class NativeBurstChargeVariants
{
    public const string Policy="native-command-burst-shared-charge-exchange-experiment-v1";
    public static void Validate(NativeMotionBinding binding,ShipState ship,AbilityState current,NativeChargeRegistry registry,string key,NativeChargeVariant variant)
    {
        var input=variant?.CommandBurstInput;
        if(variant is null||variant.Input is not null||input is null||input.Before is null||input.After is null||input.Patch is null||variant.Template is null
            ||input.RuleVersion!=EveCommandBurstChargeGraph.RuleVersion||input.Scope!="source_preparation_only_no_runtime_charge_exchange"
            ||input.Source!=binding.Snapshot.Source||input.BaseFitHash!=binding.Snapshot.FitHash||input.ModuleId!=current.Id
            ||Wire.Hash(input.Before)!=Wire.Hash(binding.CommandBursts[current.Id])||input.BeforeTracesHash!=binding.Snapshot.BaseTracesHash
            ||input.DestinationChargeTypeId!=input.After.ChargeTypeId||input.Patch.After.TypeId!=input.DestinationChargeTypeId
            ||input.Patch.ChargeId!="charge."+current.Id||key!=EveAmmoCargo.PoolKey(input.DestinationChargeTypeId)||!ship.AmmoCargo.ContainsKey(key))
            throw new EngineException("NATIVE_BURST_CHARGE_REGISTRY","Burst source kind, identity, policy or baseline differs.");
        var template=variant.Template;var p=input.After.Parameters;
        if(p is null||template.ReloadSettings is not {} reload||reload.CargoKey!=key||reload.Automatic!=current.ReloadSettings!.Automatic)
            throw new EngineException("NATIVE_BURST_CHARGE_REGISTRY","Burst template requires its shared reload configuration.");
        // Only native source numbers and payloads may vary. No runtime state, targeting, or other mechanism is admitted.
        var normalized=template with{CycleUs=current.CycleUs,Range=current.Range,CapacitorCost=current.CapacitorCost,Effects=current.Effects,ReloadSettings=current.ReloadSettings};
        if(Wire.Hash(normalized)!=Wire.Hash(current with{Ammo=0})||key==registry.InitialPoolKey&&Wire.Hash(template)!=Wire.Hash(current with{Ammo=0}))
            throw new EngineException("NATIVE_BURST_CHARGE_REGISTRY","Variant changed unrelated ability state.");
        var graph=EveChargeGraph.Apply(binding.Snapshot.Graph,input.Patch);
        var evaluator=new DogmaEvaluator(graph);
        foreach(var attribute in binding.Snapshot.EvaluationKeys){var slash=attribute.LastIndexOf('/');evaluator.Evaluate(attribute[..slash],int.Parse(attribute[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
        var traces=evaluator.Traces();var baseline=binding.Snapshot.EvaluateBase(binding.Snapshot.Source);
        var changes=baseline.Keys.Union(traces.Keys).Where(k=>Wire.Hash(baseline.GetValueOrDefault(k))!=Wire.Hash(traces.GetValueOrDefault(k))).Order(StringComparer.Ordinal).ToArray();
        if(Wire.Hash(traces)!=input.AfterTracesHash||!changes.SequenceEqual(input.ChangedAttributes)
            ||changes.Any(k=>!k.StartsWith("module."+current.Id+"/",StringComparison.Ordinal)&&!k.StartsWith("charge."+current.Id+"/",StringComparison.Ordinal)))
            throw new EngineException("NATIVE_BURST_CHARGE_REGISTRY","Full fitted traces or substitution scope differ.");
        var inputs=new Dictionary<string,EveCommandBurstInput>(binding.CommandBursts,StringComparer.Ordinal){[current.Id]=input.After};
        var patched=binding with{Snapshot=binding.Snapshot with{Graph=graph},CommandBursts=inputs,ChargeVariants=[]};
        var projected=ship with{Abilities=ship.Abilities.Select(a=>a.Id==current.Id?template:a).ToList()};
        NativeCommandBurst.Validate(patched,projected);
    }
}
