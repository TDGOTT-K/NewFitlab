using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveMarketSource(string Provider,string Url,string Currency,string PriceKind,
    string? FetchedAt,string? ProviderDate,string? ExpiresAt,string? ContentSha256,string CacheState,string? Reason);
public sealed record EveMarketSnapshot(EveMarketSource Source,Dictionary<int,decimal?> Prices);
public sealed record EveValuationLine(string Id,int? TypeId,string? Name,string Location,int? Quantity,
    decimal? UnitPrice,decimal? Subtotal,string State,string? Reason);
public sealed record EveFitValuationResult(EveDataBinding Source,string FitHash,string SnapshotHash,EveMarketSource MarketSource,
    List<EveValuationLine> Lines,bool Complete,decimal? Total,decimal? KnownSubtotal)
{
    public string RuleVersion=>"declared-fit-valuation-v5";
    public string Currency=>"ISK";
    public string? Reason=>Complete?null:KnownSubtotal is null?(Lines.Any(l=>l.Subtotal is not null&&l.Quantity>0)?"TOTAL_OVERFLOW":"NO_AVAILABLE_SUBTOTALS"):"INCOMPLETE_VALUATION";
    public string Scope=>"ship_modules_subsystems_all_drones_fighters_pilot_items_and_declared_inventory_no_full_magazine_assumption";
    public string Verification=>"provider_supplied_market_snapshot_not_authenticated_live_purchase_quote";
}

/// <summary>Reference replacement valuation. No HTTP access, fitting admission or gameplay formulas.</summary>
public sealed class EveFitValuation(SdeStore store)
{
    static void ValidateId(string id,string code){
        try{FittingCompiler.CheckId(id);}catch(EngineException e)when(e.Code=="INVALID_ID"){
            throw new EngineException(code,"Valuation requires the same stable instance identity syntax as fitting: "+e.Message);
        }
    }
    public EveFitValuationResult Analyze(EveFitRequest fit,EveMarketSnapshot snapshot){
        if(fit.BuildNumber!=store.Manifest.Source.BuildNumber||fit.SchemaVersion!=1||fit.Items is null||fit.Subsystems is null||fit.Drones is null||fit.Fighters is null||fit.Implants is null||fit.Boosters is null
            ||fit.Items.Count>128||fit.Subsystems.Count>32||fit.Drones.Count>1000||fit.Fighters.Count>200||fit.Implants.Count>32||fit.Boosters.Count>32
            ||fit.Items.Any(i=>i is null)||fit.Subsystems.Any(i=>i is null)||fit.Drones.Any(i=>i is null)||fit.Fighters.Any(i=>i is null)||fit.Implants.Any(i=>i is null)||fit.Boosters.Any(i=>i is null))
            throw new EngineException("VALUATION_FIT","Pinned bounded fitting input required.");
        if(snapshot?.Source is null||snapshot.Prices is null||snapshot.Prices.Count>100000||snapshot.Prices.Any(p=>p.Key<=0||p.Value<0)
            ||snapshot.Source.Currency!="ISK"||snapshot.Source.PriceKind!="average_price"||string.IsNullOrWhiteSpace(snapshot.Source.Provider)
            ||!Uri.TryCreate(snapshot.Source.Url,UriKind.Absolute,out var url)||url.Scheme!="https"
            ||snapshot.Source.CacheState is not ("fresh" or "cached" or "stale" or "unavailable"))
            throw new EngineException("VALUATION_MARKET","Explicit ISK average-price snapshot and provenance required; null is not zero.");
        if(snapshot.Source.CacheState!="unavailable"&&(!DateTimeOffset.TryParse(snapshot.Source.FetchedAt,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out _)
            ||snapshot.Source.ContentSha256 is not string hash||hash.Length!=64||hash.Any(c=>!Uri.IsHexDigit(c))))
            throw new EngineException("VALUATION_MARKET_SOURCE","Fetched timestamp and source-content SHA256 required for available prices.");
        var ids=fit.Items.Select(i=>i.Id).Concat(fit.Subsystems.Select(i=>i.Id)).Concat(fit.Drones.Select(i=>i.Id)).Concat(fit.Fighters.Select(i=>i.Id)).Concat(fit.Implants.Select(i=>i.Id)).Concat(fit.Boosters.Select(i=>i.Id)).ToList();
        if(ids.Any(id=>string.IsNullOrWhiteSpace(id)||id.Length>160)||ids.Distinct(StringComparer.Ordinal).Count()!=ids.Count)throw new EngineException("VALUATION_ID","Distinct bounded instance identities required.");
        foreach(var id in ids)ValidateId(id,"VALUATION_ID");
        foreach(var fighter in fit.Fighters){
            if(fighter.MemberIds is null||fighter.MemberIds.Count is <1 or >12||fighter.MemberIds.Distinct(StringComparer.Ordinal).Count()!=fighter.MemberIds.Count)
                throw new EngineException("VALUATION_FIGHTER","One to twelve distinct stable fighter members required; duplicated identities are not extra units.");
            foreach(var id in fighter.MemberIds)ValidateId(id,"VALUATION_FIGHTER");
        }
        var inventory=fit.Inventory;
        if(inventory is not null&&(inventory.Cargo is null||inventory.Crystals is null||inventory.Magazines is null||inventory.Cargo.Count>512||inventory.Crystals.Count>512||inventory.Magazines.Count>128
            ||inventory.Cargo.Any(c=>c is null||c.Quantity is <1 or >1000000)||inventory.Crystals.Any(c=>c is null)||inventory.Magazines.Any(m=>m is null||m.Loaded is <0 or >100000)
            ||inventory.Magazines.Select(m=>m.ModuleId).Distinct().Count()!=inventory.Magazines.Count
            ||inventory.Crystals.Select(c=>c.Id).Concat(inventory.Cargo.Select(c=>c.Id)).Distinct().Count()!=inventory.Crystals.Count+inventory.Cargo.Count))
            throw new EngineException("VALUATION_INVENTORY","Bounded unique explicit inventory required.");
        if(inventory is not null)foreach(var id in inventory.Cargo.Select(c=>c.Id).Concat(inventory.Crystals.Select(c=>c.Id)).Concat(inventory.Magazines.Select(m=>m.ModuleId)))
            ValidateId(id,"VALUATION_INVENTORY");
        var spareModules=EveStaticInventory.ValidateSpareModules(store,fit);
        if(inventory is not null){
            EveStaticInventory.ValidateSpecialHolds(store,fit);
            foreach(var c in inventory.Cargo)EveStaticInventory.ReadFungibleType(store,c.TypeId);
            foreach(var m in inventory.Magazines)EveStaticInventory.ReadMagazineType(store,m.TypeId);
            foreach(var c in inventory.Crystals)EveCrystalInventory.Read(store,c.TypeId,c.Id,c.Damage,c.ModuleId);
        }
        var lines=new List<EveValuationLine>();decimal? subtotal=0;
        void Add(string id,int? type,int? count,string location,string? reason=null){
            string? name=null;if(type is int t){var record=store.Read("types",t);var names=record.GetProperty("name");name=names.TryGetProperty("zh",out var zh)?zh.GetString():names.GetProperty("en").GetString();}
            decimal? price=null,value=null;
            if(reason is null&&count is null)reason="QUANTITY_UNDECLARED";
            if(reason is null){
                if(snapshot.Source.CacheState=="unavailable")reason="MARKET_UNAVAILABLE";
                else if(type is not int key||!snapshot.Prices.TryGetValue(key,out price)||price is null)reason="PRICE_UNAVAILABLE";
                else try{value=checked(price.Value*count!.Value);}catch(OverflowException){reason="VALUATION_OVERFLOW";}
            }
            // A declared zero stock needs no quotation, but missing stock is never zero.
            if(count==0&&reason is not "MUTATED_INSTANCE_PRICE_REQUIRED"){reason=null;price=null;value=0;}
            if(value is decimal v&&subtotal is decimal total){try{subtotal=checked(total+v);}catch(OverflowException){subtotal=null;}}
            lines.Add(new(id,type,name,location,count,price,value,reason is null?"available":"unavailable",reason));
        }
        Add("ship",fit.ShipTypeId,1,"ship");
        foreach(var item in fit.Items){
            if(item is null)throw new EngineException("VALUATION_FIT","Null fitting item.");
            Add("module."+item.Id,item.TypeId,1,"module",item.Mutation is null?null:"MUTATED_INSTANCE_PRICE_REQUIRED");
            if(item.ChargeTypeId is int charge){
                var crystals=inventory?.Crystals.Where(c=>c.ModuleId==item.Id).ToList()??[];
                var magazine=inventory?.Magazines.SingleOrDefault(m=>m.ModuleId==item.Id);
                if(crystals.Count>1||crystals.Any(c=>c.TypeId!=charge)||magazine is not null&&magazine.TypeId!=charge||crystals.Count>0&&magazine is not null)
                    throw new EngineException("VALUATION_CHARGE","Declared ammunition does not match installed charge identity.");
                if(crystals.Count==0)Add("charge."+item.Id,charge,magazine?.Loaded,"magazine");
            }
        }
        foreach(var s in fit.Subsystems)Add("subsystem."+s.Id,s.TypeId,1,"subsystem");
        foreach(var d in fit.Drones)Add("drone."+d.Id,d.TypeId,1,"drone",d.Mutation is null?null:"MUTATED_INSTANCE_PRICE_REQUIRED");
        foreach(var f in fit.Fighters){if(f.MemberIds is null||f.MemberIds.Count>12)throw new EngineException("VALUATION_FIGHTER","Bounded fighter members required.");Add("fighter."+f.Id,f.TypeId,f.MemberIds.Count,"fighter");}
        foreach(var i in fit.Implants)Add("implant."+i.Id,i.TypeId,1,"implant");
        foreach(var b in fit.Boosters)Add("booster."+b.Id,b.TypeId,1,"booster");
        if(inventory is null)Add("inventory",null,null,"inventory","INVENTORY_UNDECLARED");
        else{
            foreach(var m in inventory.Magazines)if(!fit.Items.Any(i=>i.Id==m.ModuleId&&i.ChargeTypeId==m.TypeId))throw new EngineException("VALUATION_CHARGE","Orphan magazine.");
            foreach(var c in inventory.Crystals){if(c.ModuleId is not null&&!fit.Items.Any(i=>i.Id==c.ModuleId&&i.ChargeTypeId==c.TypeId))throw new EngineException("VALUATION_CHARGE","Orphan mounted crystal.");Add("crystal."+c.Id,c.TypeId,1,"crystal");}
            foreach(var c in inventory.Cargo)Add("cargo."+c.Id,c.TypeId,c.Quantity,"cargo");
            foreach(var hold in inventory.SpecialHolds??[])foreach(var c in hold.Cargo)
                Add("specialHold."+hold.Id+"."+c.Id,c.TypeId,c.Quantity,"special_hold."+hold.Kind);
            foreach(var c in spareModules??[])Add("spareModule."+c.Id,c.TypeId,1,"spare_module","MUTATED_INSTANCE_PRICE_REQUIRED");
        }
        if(!lines.Any(l=>l.Quantity>0&&l.Subtotal is not null))subtotal=null;
        var complete=lines.All(l=>l.State=="available")&&subtotal is not null;
        return new(new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion),Wire.Hash(fit),Wire.Hash(snapshot),snapshot.Source,lines,complete,complete?subtotal:null,subtotal);
    }
}
