using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record CrystalSlotSelection(string ModuleId,int SelectedTypeId,CrystalStockItem? Mounted,bool ExchangePending)
{
    public string? Failure=>ExchangePending?"CRYSTAL_EXCHANGE_IN_PROGRESS":Mounted is null?"CRYSTAL_NOT_MOUNTED":
        Mounted.Wear.Cycles>=CrystalWear.MaximumCycles?"CRYSTAL_CYCLE_BUDGET":null;
}
public sealed record CrystalSelectedGraphResult(DogmaGraph Graph,Dictionary<string,CrystalSlotSelection> Slots,
    IReadOnlyDictionary<string,DogmaTrace> Traces,CrystalBattleLedgerState History);

/// <summary>Builds an owned historical graph from completed physical exchanges. An empty slot retains
/// its last selected type for analysis, but never represents permission to fire.</summary>
public static class CrystalSelectedGraph
{
    public static CrystalSelectedGraphResult Before(EveCrystalBattleInventoryInput source,EveFittingGraphSnapshot baseline,
        CrystalBattleLedgerState ledger,ulong seed,long sequence=long.MaxValue,DogmaGraph? composedBase=null)
    {
        if(source.Source!=baseline.Source||source.FitHash!=baseline.FitHash)
            throw new EngineException("CRYSTAL_SELECTED_GRAPH_BINDING","Crystal selections and graph must share their native fitting.");
        baseline.EvaluateBase(source.Source);
        var history=CrystalBattleLedger.ReplayBefore(source.Binding,ledger,seed,sequence);
        var selected=source.Binding.Slots.Keys.ToDictionary(m=>m,m=>source.Binding.InitialInventory.Items.Values.Single(i=>i.ModuleId==m).Crystal.TypeId,StringComparer.Ordinal);
        var requests=new Dictionary<string,CrystalExchangeRequest>(StringComparer.Ordinal);
        foreach(var entry in history.Entries){
            if(entry.Request is {} request)requests.Add(request.Id,request);
            if(entry.Resolution is {Cancelled:false} resolution)
                foreach(var (module,id) in requests[resolution.Id].Destinations)
                    if(id is not null)selected[module]=source.Binding.InitialInventory.Items[id].Crystal.TypeId;
        }
        var patches=new List<EveChargeGraphPatch>();
        foreach(var (module,type) in selected.OrderBy(p=>p.Key,StringComparer.Ordinal)){
            if(!source.Variants.TryGetValue(module,out var variants)||!variants.TryGetValue(type,out var variant)||variant.Source!=source.Source
                ||variant.BaseFitHash!=source.FitHash||variant.Selections.Count!=1||variant.Selections.GetValueOrDefault(module)!=type
                ||variant.Patches.Count!=1||variant.Patches[0].ChargeId!="charge."+module||variant.Patches[0].After.TypeId!=type)
                throw new EngineException("CRYSTAL_SELECTED_GRAPH_BINDING","Selected crystal lacks its bound graph variant.");
            patches.Add(variant.Patches[0]);
        }
        var graph=EveChargeGraph.ApplyAll(composedBase??baseline.Graph,patches);
        var evaluator=new DogmaEvaluator(graph);evaluator.EvaluateAll();
        foreach(var key in baseline.EvaluationKeys){var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
        var slots=selected.ToDictionary(p=>p.Key,p=>new CrystalSlotSelection(p.Key,p.Value,
            history.Schedule.Inventory.Items.Values.SingleOrDefault(i=>i.ModuleId==p.Key),history.Schedule.Pending.Values.Any(r=>r.Destinations.ContainsKey(p.Key))),StringComparer.Ordinal);
        return new(graph,slots,evaluator.Traces(),history);
    }
    public static AbilityState Template(AbilityState original,CrystalSelectedGraphResult selected)
    {
        if(!selected.Slots.TryGetValue(original.Id,out var slot))return Wire.Clone(original);
        if(original.Mechanism!="direct"||original.Turret is null||original.ReloadSettings is not null||original.AmmoPerActivation!=0)
            throw new EngineException("CRYSTAL_SELECTED_TEMPLATE","A non-consuming laser template is required.");
        double Read(string prefix,int attribute,int? unit){
            if(!selected.Traces.TryGetValue(prefix+original.Id+"/"+attribute,out var trace)||trace.UnitId!=unit||!double.IsFinite(trace.Value)||trace.Value<0)
                throw new EngineException("CRYSTAL_SELECTED_TEMPLATE","Missing native weapon attribute.");
            return trace.Value;
        }
        var components=new DamageVector(Read("charge.",114,113),Read("charge.",116,113),Read("charge.",117,113),Read("charge.",118,113)).Scale(Read("module.",64,104));
        var result=Wire.Clone(original) with{
            Crystal=slot.Mounted?.Crystal,CrystalWear=slot.Mounted?.Wear,
            Damage=components.Total,DamageProfile=new DamageProfile(components.Em,components.Explosive,components.Kinetic,components.Thermal).Normalize(),
            CycleUs=checked((long)Math.Round(Read("module.",51,101)*1000)),CapacitorCost=Read("module.",6,114),Range=Read("module.",54,1),
            Turret=new(Read("module.",160,null),Read("module.",620,1),Read("module.",158,1)),
            Activations=selected.History.Activations[original.Id],ReadyAtUs=selected.History.ReadyAtUs[original.Id],
            Active=false,Retry=null
        };
        return result;
    }
}
