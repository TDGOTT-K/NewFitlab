using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveCrystalExchangeGraphInput(EveDataBinding Source,string BaseFitHash,string SelectedFitHash,
    Dictionary<string,int> Selections,List<EveChargeGraphPatch> Patches,Dictionary<string,long> ExchangeDurationUs,
    Dictionary<string,EveWeaponProjection> BeforeWeapons,Dictionary<string,EveWeaponProjection> SelectedWeapons,
    string SelectedTracesHash)
{
    public List<string> SelectedEvaluationKeys { get; init; } = [];
    public string RuleVersion=>EveCrystalExchangeGraph.RuleVersion;
    public string Scope=>"atomic_selected_crystal_type_graphs_physical_inventory_and_runtime_availability_are_separate";
}

public static class EveCrystalExchangeGraph
{
    public const string RuleVersion="eve-crystal-exchange-graph-v1";
    public static EveCrystalExchangeGraphInput Compile(SdeStore store,EveFitRequest request,IReadOnlyDictionary<string,int> selections)
    {
        if(selections is null||selections.Count is <1 or >32)throw new EngineException("EVE_CRYSTAL_SELECTIONS","Select 1..32 laser crystal types.");
        var fit=Wire.Clone(request);var selected=selections.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        var calculator=new EveFitting(store);var baseline=calculator.Compile(fit);var original=baseline.Analysis;
        var patches=new List<EveChargeGraphPatch>();var duration=new Dictionary<string,long>();
        foreach(var (module,type) in selected.OrderBy(p=>p.Key,StringComparer.Ordinal)){
            if(!original.Weapons.TryGetValue(module,out var weapon)||weapon.Crystal is null)
                throw new EngineException("EVE_CRYSTAL_MODULE","A loaded online laser is required.");
            var input=EveChargeGraph.Compile(store,fit,module,type);
            if(input.AfterWeapon.Crystal is null)throw new EngineException("EVE_CRYSTAL_TYPE","A laser crystal is required.");
            var key="module."+module+"/1795";
            if(!original.Attributes.TryGetValue(key,out var reload)||reload.UnitId!=101||reload.Origin=="declared_dogma_default"
                ||!double.IsFinite(reload.Value)||reload.Value<=0||reload.Value>3_600_000)
                throw new EngineException("EVE_CRYSTAL_EXCHANGE_TIME","Explicit positive millisecond crystal exchange time required.");
            var us=checked((long)Math.Round(reload.Value*1000));
            if(us<1)throw new EngineException("EVE_CRYSTAL_EXCHANGE_TIME","Exchange time is below supported microsecond precision.");
            patches.Add(input.Patch);duration.Add(module,us);
        }
        var changed=calculator.Compile(fit with{Items=fit.Items.Select(i=>selected.TryGetValue(i.Id,out var type)?i with{ChargeTypeId=type}:i).ToList()});
        var after=changed.Analysis;var target=changed.ExportGraph();
        // Independent patches are admitted only if their composition exactly equals the full selected fitting.
        var composed=EveChargeGraph.ApplyAll(baseline.ExportGraph().Graph,patches);var evaluator=new DogmaEvaluator(composed);
        foreach(var key in target.EvaluationKeys){var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
        var hash=Wire.Hash(evaluator.Traces());
        if(hash!=target.BaseTracesHash)throw new EngineException("EVE_CRYSTAL_GRAPH_COMPOSITION","Combined crystal changes do not reproduce complete fitting traces.");
        return new(baseline.Source,baseline.FitHash,changed.FitHash,selected,patches,duration,
            selected.Keys.ToDictionary(id=>id,id=>original.Weapons[id]),selected.Keys.ToDictionary(id=>id,id=>after.Weapons[id]),hash){SelectedEvaluationKeys=target.EvaluationKeys.ToList()};
    }
    public static void Verify(SdeStore store,EveFitRequest fit,EveCrystalExchangeGraphInput input)
    {
        if(Wire.Hash(Compile(store,fit,input.Selections))!=Wire.Hash(input))
            throw new EngineException("EVE_CRYSTAL_EXCHANGE_BINDING","Exchange graph differs from its retained fitting and source.");
    }
}
