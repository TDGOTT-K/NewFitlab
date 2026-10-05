using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveCargoStack(string Id,int TypeId,int Quantity);
public sealed record EveMagazineStock(string ModuleId,int TypeId,int Loaded);
public sealed record EveCrystalStock(string Id,int TypeId,decimal Damage,
    [property:System.Text.Json.Serialization.JsonPropertyOrder(1)] string? ModuleId=null)
{
    private decimal damage=CanonicalDecimalNumber.Normalize(Damage);
    public decimal Damage { get=>damage; init=>damage=CanonicalDecimalNumber.Normalize(value); }
}
public sealed record EveSpareModule(string Id,int TypeId,EveItemMutation Mutation);
public sealed record EveSpecialHold(string Id,string Kind,List<EveCargoStack> Cargo);
public sealed record EveFitInventory
{
    public List<EveCargoStack> Cargo { get; init; } = [];
    public List<EveMagazineStock> Magazines { get; init; } = [];
    public List<EveCrystalStock> Crystals { get; init; } = [];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveSpareModule>? SpareModules { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveSpecialHold>? SpecialHolds { get; init; }
}
public sealed record EveSpecialHoldProjection(string Id,string Kind,DogmaTrace Capacity,List<EveCargoStackProjection> Cargo,decimal UsedCubicMeters)
{
    public bool WithinCapacity=>UsedCubicMeters<=(decimal)Capacity.Value;
    public string NativeSelectionState=>"unknown";
    public string NativeItemAdmissionState=>"unknown";
}
public sealed record EveCargoStackProjection(string Id,int TypeId,int Quantity,double UnitCubicMeters,decimal UsedCubicMeters,SdeRecordSource Source);
public sealed record EveMagazineProjection(string ModuleId,int TypeId,int Loaded,int Capacity,DogmaTrace CapacityTrace);
public sealed record EveSpareModuleProjection(string Id,int TypeId,EveMutationProjection Mutation,
    double UnitCubicMeters,decimal UsedCubicMeters,string VolumeOrigin,SdeRecordSource VolumeSource);
public sealed record EveStaticInventoryProjection(DogmaTrace Capacity,List<EveCargoStackProjection> Cargo,List<EveMagazineProjection> Magazines,
    List<EveCrystalStockInput> Crystals,decimal UsedCubicMeters)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveSpareModuleProjection>? SpareModules { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveSpecialHoldProjection>? SpecialHolds { get; init; }
    public string RuleVersion=>"static-fit-inventory-v3";
    public string Scope=>"declared_static_inventory_only_missing_magazines_unknown_no_infinite_supply_or_runtime_transfer";
    public bool WithinCapacity=>UsedCubicMeters<=(decimal)Capacity.Value;
}
public static class EveStaticInventory
{
    internal static List<EveSpareModuleProjection>? ValidateSpareModules(SdeStore store,EveFitRequest fit){
        var spares=fit.Inventory?.SpareModules;
        if(spares is null)return null;
        if(spares.Count>128||spares.Any(s=>s is null||s.Mutation is null||s.Mutation.Attributes is null))
            throw new EngineException("FIT_INVENTORY_SPARE","At most 128 complete spare mutated module instances required.");
        var occupied=fit.Items.Select(i=>i.Id).Concat(fit.Subsystems.Select(i=>i.Id)).Concat(fit.Drones.Select(i=>i.Id))
            .Concat(fit.Fighters.Select(i=>i.Id)).Concat(fit.Fighters.SelectMany(i=>i.MemberIds))
            .Concat(fit.Implants.Select(i=>i.Id)).Concat(fit.Boosters.Select(i=>i.Id))
            .Concat(fit.Inventory!.Cargo.Select(i=>i.Id)).Concat(fit.Inventory.Crystals.Select(i=>i.Id))
            .Concat(fit.Inventory.SpecialHolds?.SelectMany(h=>h?.Cargo?.Where(i=>i is not null).Select(i=>i.Id)??[])??[])
            .ToHashSet(StringComparer.Ordinal);
        for(var index=0;index<spares.Count;index++){
            var spare=spares[index];
            if(!occupied.Add(spare.Id))
                throw new EngineException("FIT_INVENTORY_ID","Spare physical identities must not collide with fitted or inventory identities.",
                    new($"/inventory/spareModules/{index}/id",spare.TypeId,spare.Id,"spareModule"));
        }
        var result=new List<EveSpareModuleProjection>();
        foreach(var spare in spares){
            FittingCompiler.CheckId(spare.Id);
            var raw=store.Read("types",spare.TypeId);
            if(!raw.TryGetProperty("isDynamicType",out var dynamic)||dynamic.ValueKind!=System.Text.Json.JsonValueKind.True)
                throw new EngineException("FIT_INVENTORY_MUTATED_INSTANCE","Official dynamic result type required.");
            var group=SdeCompiler.Integer(raw,"groupID");
            if(SdeCompiler.Integer(store.Read("groups",group),"categoryID")!=7)
                throw new EngineException("FIT_INVENTORY_SPARE","Only spare mutated modules are admitted.");
            var attributes=store.ExplicitAttributes(spare.TypeId).ToDictionary(p=>p.Key,p=>new DogmaValue(p.Value,$"typeDogma:{spare.TypeId}:{p.Key}"));
            if(raw.TryGetProperty("volume",out var property)){
                var volume=property.GetDouble();
                if(!double.IsFinite(volume)||volume<0||attributes.TryGetValue(161,out var declared)&&declared.Value!=volume)
                    throw new EngineException("EVE_TYPE_PROPERTY_CONFLICT",spare.TypeId+":volume");
                attributes.TryAdd(161,new(volume,$"types:{spare.TypeId}:volume"));
            }
            var node=new DogmaItem{Id="spare."+spare.Id,TypeId=spare.TypeId,GroupId=group,CategoryId=7,
                OwnerId="pilot",ShipId="ship",LocationId="cargo",Online=false,Attributes=attributes};
            var mutation=EveMutations.Apply(store,node,spare.Id,spare.TypeId,spare.Mutation);
            if(!node.Attributes.TryGetValue(161,out var fitted)||!double.IsFinite(fitted.Value)||fitted.Value<=0||fitted.Value>1e9||(decimal)fitted.Value==0)
                throw new EngineException("FIT_INVENTORY_VOLUME","Explicit positive spare module volume required.");
            SdeRecordSource source;
            if(fitted.Origin.StartsWith("mutation:",StringComparison.Ordinal))source=mutation.Source;
            else{
                var parts=fitted.Origin.Split(':');
                if(parts.Length!=3||parts[0] is not("types" or "typeDogma")||!int.TryParse(parts[1],out var sourceType)
                    ||parts[0]=="types"&&parts[2]!="volume"||parts[0]=="typeDogma"&&parts[2]!="161")
                    throw new EngineException("FIT_INVENTORY_VOLUME","Spare volume provenance is not bound to a source attribute.");
                source=store.Source(parts[0],sourceType);
            }
            result.Add(new(spare.Id,spare.TypeId,mutation,fitted.Value,(decimal)fitted.Value,fitted.Origin,source));
        }
        return result;
    }
    internal static System.Text.Json.JsonElement ReadFungibleType(SdeStore store,int typeId){
        var type=store.Read("types",typeId);var group=SdeCompiler.Integer(type,"groupID");
        if(group is 86 or 374 or 375)throw new EngineException("FIT_INVENTORY_CRYSTAL","Use physical crystal identities and durability, not fungible stacks.");
        if(type.TryGetProperty("isDynamicType",out var dynamic)&&dynamic.ValueKind==System.Text.Json.JsonValueKind.True)
            throw new EngineException("FIT_INVENTORY_MUTATED_INSTANCE","Use source-bound spareModules identities for dynamic modules, not plain type stacks.");
        return type;
    }
    internal static void ValidateSpecialHolds(SdeStore store,EveFitRequest fit){
        var input=fit.Inventory!;
        if(input.SpecialHolds is not {} holds)return;
        if(fit.ShipTypeId!=17480)throw new EngineException("FIT_INVENTORY_SPECIAL_HOLD_HULL","Only the explicit Procurer 17480 case is supported.");
        if(holds.Count>3||holds.Any(h=>h is null||h.Cargo is null||h.Cargo.Count>512))
            throw new EngineException("FIT_INVENTORY_SPECIAL_HOLD","Bounded explicit specialized hold containers required.");
        var kinds=new HashSet<string>(StringComparer.Ordinal);var holdIds=new HashSet<string>(StringComparer.Ordinal);
        var stackIds=input.Cargo.Select(c=>c.Id).Concat(input.Crystals.Select(c=>c.Id)).ToHashSet(StringComparer.Ordinal);
        foreach(var id in fit.Items.Select(i=>i.Id).Concat(fit.Subsystems.Select(i=>i.Id)).Concat(fit.Drones.Select(i=>i.Id))
            .Concat(fit.Fighters.Select(i=>i.Id)).Concat(fit.Fighters.SelectMany(i=>i.MemberIds))
            .Concat(fit.Implants.Select(i=>i.Id)).Concat(fit.Boosters.Select(i=>i.Id)))stackIds.Add(id);
        if(input.SpareModules is not null)foreach(var spare in input.SpareModules)stackIds.Add(spare.Id);
        for(var i=0;i<holds.Count;i++){
            var hold=holds[i];
            if(hold.Kind!="general_mining"||!kinds.Add(hold.Kind))
                throw new EngineException("FIT_INVENTORY_SPECIAL_HOLD_KIND","Only one explicitly declared general mining hold is supported.",new($"/inventory/specialHolds/{i}/kind"));
            FittingCompiler.CheckId(hold.Id);
            if(!holdIds.Add(hold.Id)||stackIds.Contains(hold.Id))
                throw new EngineException("FIT_INVENTORY_ID","Physical hold identity must be distinct.",new($"/inventory/specialHolds/{i}/id"));
            for(var j=0;j<hold.Cargo.Count;j++){
                var entry=hold.Cargo[j];
                if(entry is null||entry.Quantity is <1 or >1000000)
                    throw new EngineException("FIT_INVENTORY_QUANTITY","Special hold stack quantity must be 1..1000000.",new($"/inventory/specialHolds/{i}/cargo/{j}"));
                FittingCompiler.CheckId(entry.Id);
                if(!stackIds.Add(entry.Id)||holdIds.Contains(entry.Id))
                    throw new EngineException("FIT_INVENTORY_ID","Physical inventory identities must be distinct.",new($"/inventory/specialHolds/{i}/cargo/{j}/id",entry.TypeId,entry.Id,"special_hold"));
                var type=ReadFungibleType(store,entry.TypeId);
                if(entry.TypeId!=1230)
                    throw new EngineException("FIT_INVENTORY_SPECIAL_HOLD_TYPE","Only explicit Veldspar 1230 placement is supported.",new($"/inventory/specialHolds/{i}/cargo/{j}/typeId",entry.TypeId,entry.Id,"general_mining"));
                Volume(type);
            }
        }
    }
    internal static System.Text.Json.JsonElement ReadMagazineType(SdeStore store,int typeId){
        var type=store.Read("types",typeId);var group=SdeCompiler.Integer(type,"groupID");
        if(group is 86 or 374 or 375)throw new EngineException("FIT_INVENTORY_CRYSTAL","Mounted laser crystals require physical identities.");
        if(SdeCompiler.Integer(store.Read("groups",group),"categoryID")!=8)throw new EngineException("FIT_INVENTORY_AMMO","Magazine entry requires a charge type.");
        return type;
    }
    public static EveStaticInventoryProjection Project(SdeStore store,EveFitRequest fit,DogmaEvaluator evaluator,List<FitIssue> issues){
        var input=fit.Inventory!;
        if(input.Cargo is null||input.Magazines is null||input.Crystals is null||input.Cargo.Count>512||input.Magazines.Count>128||input.Crystals.Count>512
            ||input.Cargo.Any(x=>x is null)||input.Magazines.Any(x=>x is null)||input.Crystals.Any(x=>x is null))throw new EngineException("FIT_INVENTORY_INPUT","Bounded explicit inventory arrays required.");
        var spares=ValidateSpareModules(store,fit);
        ValidateSpecialHolds(store,fit);
        var ids=new HashSet<string>(StringComparer.Ordinal);
        for(var index=0;index<input.Cargo.Count;index++){
            var entry=input.Cargo[index];
            if(!ids.Add(entry.Id))throw new EngineException("FIT_INVENTORY_ID","Cargo and physical crystals require distinct identities.",
                new($"/inventory/cargo/{index}/id",entry.TypeId,entry.Id,"cargo"));
        }
        for(var index=0;index<input.Crystals.Count;index++){
            var entry=input.Crystals[index];
            if(!ids.Add(entry.Id))throw new EngineException("FIT_INVENTORY_ID","Cargo and physical crystals require distinct identities.",
                new($"/inventory/crystals/{index}/id",entry.TypeId,entry.Id,"crystal"));
        }
        foreach(var id in ids)FittingCompiler.CheckId(id);
        if(input.Magazines.Select(m=>m.ModuleId).Distinct(StringComparer.Ordinal).Count()!=input.Magazines.Count)throw new EngineException("FIT_INVENTORY_MAGAZINE","One loaded count per module required.");
        var capacity=evaluator.Evaluate("ship",38);
        if(capacity.UnitId!=9||capacity.Origin=="declared_dogma_default"||!double.IsFinite(capacity.Value)||capacity.Value is <0 or >1e9)
            throw new EngineException("FIT_INVENTORY_CAPACITY","Explicit fitted cargo capacity required.");
        var cargo=new List<EveCargoStackProjection>();
        foreach(var entry in input.Cargo){
            if(entry.Quantity is <1 or >1000000)throw new EngineException("FIT_INVENTORY_QUANTITY","Cargo quantity must be 1..1000000.");
            var type=ReadFungibleType(store,entry.TypeId);
            var volume=Volume(type);cargo.Add(new(entry.Id,entry.TypeId,entry.Quantity,volume,(decimal)volume*entry.Quantity,store.Source("types",entry.TypeId)));
        }
        var magazines=new List<EveMagazineProjection>();
        foreach(var m in input.Magazines){
            FittingCompiler.CheckId(m.ModuleId);
            var module=fit.Items.SingleOrDefault(i=>i.Id==m.ModuleId);
            if(module is null||module.ChargeTypeId!=m.TypeId||m.Loaded is <0 or >100000)throw new EngineException("FIT_INVENTORY_MAGAZINE","Loaded count must reference its actual fitted charge and module.",
                new("/inventory/magazines/"+input.Magazines.IndexOf(m),m.TypeId,m.ModuleId,"magazine"));
            var type=ReadMagazineType(store,m.TypeId);
            var trace=evaluator.Evaluate("module."+m.ModuleId,38);
            if(trace.UnitId!=9||trace.Origin=="declared_dogma_default")throw new EngineException("FIT_INVENTORY_MAGAZINE","Explicit fitted magazine capacity required.");
            var maximum=EveReload.MagazineCharges(trace.Value,Volume(type));
            if(m.Loaded>maximum)issues.Add(new("FIT_INVENTORY_MAGAZINE_OVERFLOW","Loaded charges exceed fitted magazine capacity.",m.ModuleId){
                Details=new("/inventory/magazines/"+input.Magazines.IndexOf(m)+"/loaded",m.TypeId,m.ModuleId,"magazine",m.Loaded,maximum,Dependencies:[trace.Key])});
            magazines.Add(new(m.ModuleId,m.TypeId,m.Loaded,maximum,trace));
        }
        var crystals=new List<EveCrystalStockInput>();
        foreach(var c in input.Crystals){
            if(c.ModuleId is {} moduleId){var module=fit.Items.SingleOrDefault(i=>i.Id==moduleId);
                if(module is null||module.ChargeTypeId!=c.TypeId)throw new EngineException("FIT_INVENTORY_CRYSTAL_MOUNT","Physical crystal must match its fitted module charge.");}
            var crystal=EveCrystalInventory.Read(store,c.TypeId,c.Id,c.Damage,c.ModuleId);
            if(crystal.Item.Destroyed)throw new EngineException("FIT_INVENTORY_DESTROYED_CRYSTAL","Destroyed crystals are not live fitting inventory.");
            crystals.Add(crystal);
        }
        var physical=CrystalInventory.Create(crystals.Select(c=>c.Item));
        var used=cargo.Sum(c=>c.UsedCubicMeters)+physical.CargoVolume+(spares?.Sum(s=>s.UsedCubicMeters)??0);
        List<EveSpecialHoldProjection>? special=null;
        if(input.SpecialHolds is not null){
            special=[];
            foreach(var hold in input.SpecialHolds){
                var trace=evaluator.Evaluate("ship",1556);
                if(trace.UnitId!=9||trace.Origin=="declared_dogma_default"||!double.IsFinite(trace.Value)||trace.Value is <=0 or >1e9)
                    throw new EngineException("FIT_INVENTORY_SPECIAL_HOLD_CAPACITY","Explicit fitted general mining hold capacity required.");
                var stacks=hold.Cargo.Select(c=>{var type=store.Read("types",c.TypeId);var volume=Volume(type);
                    return new EveCargoStackProjection(c.Id,c.TypeId,c.Quantity,volume,(decimal)volume*c.Quantity,store.Source("types",c.TypeId));}).ToList();
                var projected=new EveSpecialHoldProjection(hold.Id,hold.Kind,trace,stacks,stacks.Sum(s=>s.UsedCubicMeters));
                if(!projected.WithinCapacity)issues.Add(new("FIT_INVENTORY_SPECIAL_HOLD_OVERFLOW","Declared special hold exceeds fitted capacity.","ship"){
                    Details=new("/inventory/specialHolds/"+special.Count,fit.ShipTypeId,hold.Id,hold.Kind,(double)projected.UsedCubicMeters,trace.Value,Dependencies:[trace.Key])});
                special.Add(projected);
            }
        }
        var result=new EveStaticInventoryProjection(capacity,cargo,magazines,crystals,used){SpareModules=spares,SpecialHolds=special};
        if(!result.WithinCapacity)issues.Add(new("FIT_INVENTORY_CARGO_OVERFLOW","Declared cargo exceeds fitted hold capacity.","ship"){
            Details=new("/inventory",fit.ShipTypeId,"ship","cargo",(double)used,capacity.Value,Dependencies:[capacity.Key])});
        return result;
    }
    static double Volume(System.Text.Json.JsonElement type){
        if(!type.TryGetProperty("volume",out var raw)||!raw.TryGetDouble(out var v)||!double.IsFinite(v)||v is <=0 or >1e9||(decimal)v==0)
            throw new EngineException("FIT_INVENTORY_VOLUME","Explicit positive item volume required.");
        return v;
    }
}
