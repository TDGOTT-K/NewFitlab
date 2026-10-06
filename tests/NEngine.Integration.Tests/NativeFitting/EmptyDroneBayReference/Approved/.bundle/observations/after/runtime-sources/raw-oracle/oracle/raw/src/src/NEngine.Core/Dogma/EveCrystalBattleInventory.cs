using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveCrystalSpare(int TypeId,string Id,decimal InitialDamage);
public sealed record EveCrystalExchangeExperiment(string Policy,List<EveCrystalSpare> Spares,Dictionary<string,List<int>> Options);
public sealed record EveCrystalBattleInventoryInput(EveDataBinding Source,string FitHash,CrystalBattleBinding Binding,
    Dictionary<string,Dictionary<int,EveCrystalExchangeGraphInput>> Variants,DogmaTrace CargoCapacity,
    Dictionary<string,EveCrystalStockInput> Stock)
{
    public string RuleVersion=>EveCrystalBattleInventory.RuleVersion;
    public string Scope=>"source_bound_physical_crystal_roster_and_selected_graphs_requires_joint_runtime_cargo_accounting";
}

public static class EveCrystalBattleInventory
{
    public const string RuleVersion="eve-crystal-battle-inventory-v1";
    public static EveCrystalBattleInventoryInput Compile(SdeStore store,EveFitRequest fit,EveCrystalExperiment experiment,
        IReadOnlyList<EveCrystalSpare> spares,IReadOnlyDictionary<string,List<int>> options)
    {
        if(experiment is null||spares is null||spares.Count>512||options is null||options.Count is <1 or >32)
            throw new EngineException("EVE_CRYSTAL_ROSTER","Explicit bounded mounted, spare and compatible-type inputs required.");
        var compiled=new EveFitting(store).Compile(fit);var analysis=compiled.Analysis;
        var mounted=EveCrystals.Installations(analysis,experiment);
        if(!mounted.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(options.Keys)||mounted.Count+spares.Count>512)
            throw new EngineException("EVE_CRYSTAL_ROSTER","Every installed laser requires one registry; physical stock is limited to 512 instances.");
        if(!analysis.Attributes.TryGetValue("ship/38",out var capacity)||capacity.UnitId!=9||capacity.Origin=="declared_dogma_default"
            ||!double.IsFinite(capacity.Value)||capacity.Value is <0 or >1e9)
            throw new EngineException("EVE_CRYSTAL_CARGO","Explicit fitted cubic-meter cargo capacity required.");
        var stock=new Dictionary<string,EveCrystalStockInput>(StringComparer.Ordinal);
        foreach(var (module,crystal) in mounted){
            var input=EveCrystalInventory.Read(store,crystal.TypeId,crystal.Id,crystal.InitialDamage,module);
            if(input.Item.Crystal!=crystal)throw new EngineException("EVE_CRYSTAL_DURABILITY","Fitted durability differs from physical source durability.");
            stock.Add(crystal.Id,input);
        }
        foreach(var spare in spares){
            if(spare is null||stock.ContainsKey(spare.Id))throw new EngineException("CRYSTAL_INSTANCE_DUPLICATE","Physical spare identities must be unique across cargo and mounted crystals.");
            stock.Add(spare.Id,EveCrystalInventory.Read(store,spare.TypeId,spare.Id,spare.InitialDamage));
        }
        var inventory=CrystalInventory.Create(stock.Values.Select(s=>s.Item));
        if(inventory.CargoVolume>(decimal)capacity.Value)throw new EngineException("EVE_CRYSTAL_CARGO","Physical spare volume exceeds the fitted cargo hold.");
        var variants=new Dictionary<string,Dictionary<int,EveCrystalExchangeGraphInput>>(StringComparer.Ordinal);
        var slots=new Dictionary<string,CrystalExchangeSlot>(StringComparer.Ordinal);
        foreach(var (module,types) in options.OrderBy(p=>p.Key,StringComparer.Ordinal)){
            if(types is null||types.Count is <1 or >64||types.Distinct().Count()!=types.Count||!types.Contains(mounted[module].TypeId))
                throw new EngineException("EVE_CRYSTAL_OPTIONS","Unique bounded crystal options including the initial type required.");
            var graphs=new Dictionary<int,EveCrystalExchangeGraphInput>();
            foreach(var type in types.Order())graphs.Add(type,EveCrystalExchangeGraph.Compile(store,fit,new Dictionary<string,int>{{module,type}}));
            var durations=graphs.Values.Select(g=>g.ExchangeDurationUs[module]).Distinct().ToArray();
            if(durations.Length!=1)throw new EngineException("EVE_CRYSTAL_EXCHANGE_TIME","Type-dependent exchange timing needs an extended timing policy.");
            variants.Add(module,graphs);slots.Add(module,new(durations[0],types.ToHashSet()));
        }
        if(stock.Values.Any(s=>!slots.Values.Any(slot=>slot.CompatibleTypes.Contains(s.Item.Crystal.TypeId))))
            throw new EngineException("EVE_CRYSTAL_OPTIONS","Every physical spare type must have at least one registered compatible destination.");
        var binding=new CrystalBattleBinding(inventory,slots);_=CrystalBattleLedger.Create(binding);
        return new(compiled.Source,compiled.FitHash,binding,variants,capacity,stock);
    }
    public static void Verify(SdeStore store,EveFitRequest fit,EveCrystalExperiment experiment,IReadOnlyList<EveCrystalSpare> spares,
        IReadOnlyDictionary<string,List<int>> options,EveCrystalBattleInventoryInput input)
    {
        if(Wire.Hash(Compile(store,fit,experiment,spares,options))!=Wire.Hash(input))
            throw new EngineException("EVE_CRYSTAL_ROSTER_BINDING","Physical stock, compatible graph registry or cargo capacity differs from source.");
    }
}
