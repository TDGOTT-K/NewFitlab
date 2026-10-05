namespace NEngine.Core;

public sealed record CrystalStockItem(InstalledCrystal Crystal,decimal Volume,CrystalWearState Wear,string? ModuleId)
{
    public bool Destroyed=>CrystalWear.Destroyed(Crystal.Settings,Wear);
    public string Location=>Destroyed?"destroyed":ModuleId is null?"cargo":"mounted";
}
public sealed record CrystalInventoryState(long Revision,Dictionary<string,CrystalStockItem> Items)
{
    public decimal CargoVolume=>Items.Values.Where(i=>i.Location=="cargo").Sum(i=>i.Volume);
    public string RuleVersion=>CrystalInventory.RuleVersion;
}
public sealed record CrystalMountChange(string ModuleId,string? BeforeCrystalId,string? AfterCrystalId);
public sealed record CrystalExchange(CrystalInventoryState Inventory,IReadOnlyList<CrystalMountChange> Changes,string BeforeHash,string AfterHash);
public sealed record CrystalInventoryShot(CrystalInventoryState Inventory,string CrystalId,CrystalWearSample Sample);

/// <summary>Physical inventory transaction kernel. Timing, native compatibility and graph swaps belong to its runtime caller.</summary>
public static class CrystalInventory
{
    public const string RuleVersion="physical-crystal-inventory-v1";
    public static void Validate(CrystalInventoryState inventory)
    {
        if(inventory is null||inventory.Items is null||inventory.Items.Count>512||inventory.Revision is <0 or >=long.MaxValue)
            throw new EngineException("CRYSTAL_INVENTORY","Bounded inventory and revision required.");
        var slots=new HashSet<string>(StringComparer.Ordinal);
        foreach(var (id,item) in inventory.Items){
            if(item is null||item.Crystal is null||item.Wear is null||id!=item.Crystal.Id||id!=item.Wear.CrystalId
                ||item.Wear.InitialDamage!=item.Crystal.InitialDamage||item.Volume is <=0 or >1_000_000_000m||item.Crystal.TypeId<=0||item.Crystal.Policy!=CrystalRuntime.Policy)
                throw new EngineException("CRYSTAL_INVENTORY_ITEM","Invalid physical crystal, volume or original durability.");
            CrystalWear.Validate(item.Crystal.Settings,item.Wear);
            if(item.ModuleId is {} module){
                Fitting.FittingCompiler.CheckId(module);
                if(item.Destroyed||!slots.Add(module))throw new EngineException("CRYSTAL_INVENTORY_MOUNT","A module accepts one live crystal; destroyed crystals cannot remain mounted.");
            }
        }
    }
    public static CrystalInventoryState Create(IEnumerable<CrystalStockItem> items)
    {
        if(items is null)throw new EngineException("CRYSTAL_INVENTORY_ITEM","Explicit physical inventory entries required.");
        var rows=items.Take(513).ToArray();
        if(rows.Length>512||rows.Any(i=>i?.Crystal is null)||rows.Select(i=>i.Crystal.Id).Distinct(StringComparer.Ordinal).Count()!=rows.Length)
            throw new EngineException("CRYSTAL_INVENTORY_ITEM","At most 512 uniquely identified physical crystals required.");
        var result=new CrystalInventoryState(0,rows.ToDictionary(i=>i.Crystal.Id,i=>i,StringComparer.Ordinal));Validate(result);return Wire.Clone(result);
    }
    public static CrystalExchange Exchange(CrystalInventoryState input,long expectedRevision,IReadOnlyDictionary<string,string?> destinations,
        IReadOnlySet<string> modules,IReadOnlySet<string> busyModules,Func<string,int,bool> compatible,decimal availableCargoVolume)
    {
        Validate(input);
        if(input.Revision!=expectedRevision)throw new EngineException("CRYSTAL_INVENTORY_REVISION","Crystal inventory changed before this transaction.");
        if(destinations is null||destinations.Count is <1 or >128||destinations.Keys.Any(m=>!modules.Contains(m))||availableCargoVolume is <0 or >1_000_000_000m)
            throw new EngineException("CRYSTAL_EXCHANGE_INPUT","Known module destinations and explicit available hold volume required.");
        if(destinations.Keys.Any(busyModules.Contains))throw new EngineException("CRYSTAL_MODULE_BUSY","Exchange must wait until every affected module reaches a legal boundary.");
        var chosen=destinations.Values.Where(v=>v is not null).ToArray();
        if(chosen.Distinct(StringComparer.Ordinal).Count()!=chosen.Length)throw new EngineException("CRYSTAL_INSTANCE_DUPLICATE","One physical crystal cannot fill two destinations.");
        // Validate every pair and every source location before changing any mounting.
        foreach(var (module,id) in destinations){
            if(id is null)continue;
            if(!input.Items.TryGetValue(id,out var item))throw new EngineException("CRYSTAL_NOT_IN_INVENTORY",id);
            if(item.Destroyed)throw new EngineException("CRYSTAL_DESTROYED",id);
            if(item.ModuleId is {} previous&&!destinations.ContainsKey(previous))throw new EngineException("CRYSTAL_ALREADY_MOUNTED",id);
            if(!compatible(module,item.Crystal.TypeId))throw new EngineException("CRYSTAL_INCOMPATIBLE",module);
        }
        var result=Wire.Clone(input);var changes=new List<CrystalMountChange>();
        foreach(var (module,id) in destinations.OrderBy(p=>p.Key,StringComparer.Ordinal)){
            var old=result.Items.Values.SingleOrDefault(i=>i.ModuleId==module);
            changes.Add(new(module,old?.Crystal.Id,id));
        }
        foreach(var item in result.Items.Values.Where(i=>i.ModuleId is {} module&&destinations.ContainsKey(module)).ToArray())
            result.Items[item.Crystal.Id]=item with{ModuleId=null};
        foreach(var (module,id) in destinations)if(id is not null)result.Items[id]=result.Items[id] with{ModuleId=module};
        if(result.CargoVolume>availableCargoVolume)throw new EngineException("CRYSTAL_CARGO_OVERFLOW","Returned crystals do not fit in the available hold.");
        result=result with{Revision=result.Revision+1};Validate(result);
        return new(result,changes,Wire.Hash(input),Wire.Hash(result));
    }
    public static CrystalInventoryShot Fire(CrystalInventoryState input,string moduleId,ulong seed)
    {
        Validate(input);var item=input.Items.Values.SingleOrDefault(i=>i.ModuleId==moduleId)
            ??throw new EngineException("CRYSTAL_NOT_MOUNTED",moduleId);
        var transition=CrystalWear.Advance(item.Crystal.Settings,item.Wear,seed);
        var result=Wire.Clone(input);
        result.Items[item.Crystal.Id]=item with{Wear=transition.State,ModuleId=transition.Sample.Destroyed?null:moduleId};
        result=result with{Revision=result.Revision+1};Validate(result);
        return new(result,item.Crystal.Id,transition.Sample);
    }
    public static void VerifyHistory(CrystalInventoryState inventory,ulong seed)
    {
        Validate(inventory);
        foreach(var item in inventory.Items.Values)CrystalWear.VerifyHistory(item.Crystal.Settings,item.Wear,seed);
    }
}
