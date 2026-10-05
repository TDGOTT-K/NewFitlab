using NEngine.Core.Dogma;

namespace NEngine.Core;

/// <summary>
/// Binds the probe count kernel to the existing live magazine, shared cargo and ReloadSystem.
/// This is an internal transaction adapter, not player-command admission or native rule proof.
/// The supplied stock's Cargo count includes this launcher's pending reload reservation.
/// Caller owns native payment, spatial/event records and the complete replay transaction.
/// </summary>
public static class ProbeInventoryTransactions
{
    public const string Version="probe-shared-reload-transaction-v1";
    static string Key(ProbeStock stock)=>EveAmmoCargo.PoolKey(stock.Settings.TypeId);
    static void Binding(WorldState world,ShipState ship,AbilityState launcher,ProbeStock stock){
        ProbeLifecycle.Validate(stock);var key=Key(stock);
        if(stock.OwnerId!=ship.Id||stock.ModuleId!=launcher.Id||!world.Ships.Any(s=>ReferenceEquals(s,ship))
            ||!ship.Abilities.Any(a=>ReferenceEquals(a,launcher))||launcher.ReloadSettings is not {} settings
            ||settings.CargoKey!=key||settings.Capacity!=stock.Settings.MagazineCapacity||launcher.Reload.Reserve!=0
            ||!ship.AmmoCargo.ContainsKey(key)||launcher.Ammo!=stock.Loaded
            ||(long)ship.AmmoCargo[key]+launcher.Reload.Reserved!=stock.Cargo||launcher.ReadyAtUs!=stock.ReadyAtUs)
            throw new EngineException("PROBE_INVENTORY_BINDING","Same world/owner/module, shared pool, magazine and reserved stock required.");
        ReloadSystem.ValidateDefinition(settings,launcher.Ammo,0);
        var native=world.FittingGraphs.GetValueOrDefault(ship.Id);
        var input=native?.AmmoCargo;
        if(input is null||!input.Entries.Any(e=>e.PoolKey==key&&e.TypeId==stock.Settings.TypeId)||!ChargeSwitching.Fits(world,ship))
            throw new EngineException("PROBE_INVENTORY_CARGO","Native shared cargo volume metadata and valid current hold required.");
        var source=EveProbeLifetime.Read(native!.Snapshot.Graph,stock.ModuleId);
        var reloadSource=new DogmaEvaluator(native.Snapshot.Graph).Evaluate("module."+stock.ModuleId,1795);
        if(Wire.Hash(source.Settings)!=Wire.Hash(stock.Settings)||reloadSource.UnitId!=101||!double.IsFinite(reloadSource.Value)
            ||reloadSource.Value<=0||reloadSource.Value>3_600_000||Math.Round(reloadSource.Value*1000)!=settings.DurationUs
            ||input.Entries.Single(e=>e.PoolKey==key).UnitCubicMeters!=source.Inputs["charge."+stock.ModuleId+"/161"].Value)
            throw new EngineException("PROBE_INVENTORY_SOURCE","Inventory settings, reload duration and volume must match the bound native source graph.");
        if(launcher.Reload.DueAtUs is null){
            if(launcher.Reload.Reserved!=0||launcher.Reload.StartedAtUs is not null||launcher.Reload.CargoBefore is not null)
                throw new EngineException("PROBE_INVENTORY_RELOAD","No orphaned reservation allowed.");
        }else if(launcher.Reload.StartedAtUs is not long start||start<0||start>stock.AtUs||launcher.Reload.DueAtUs<stock.AtUs||launcher.Reload.DueAtUs-start!=settings.DurationUs
            ||launcher.Reload.Reserved<1||launcher.Reload.CargoBefore is not int before||before<launcher.Reload.Reserved
            ||launcher.Reload.Reserved!=Math.Min(settings.Capacity-launcher.Ammo,before)||launcher.ReadyAtUs>start)
            throw new EngineException("PROBE_INVENTORY_RELOAD","Existing reload reservation and clock must be internally consistent.");
    }
    static void Clock(ProbeStock stock,long now,long sequence){
        if(now<stock.AtUs||sequence<=stock.LastSequence)throw new EngineException("PROBE_LIFETIME_CLOCK","Nondecreasing time and later transaction event required.");
        if(ProbeLifecycle.NextExpiry(stock) is long expiry&&expiry<now)throw new EngineException("PROBE_EXPIRY_BOUNDARY","Resolve automatic probe expiry before later inventory transactions.");
    }
    static string? Physical(ShipState ship)=>ship.Destroyed?"SOURCE_DESTROYED":!DroneSystem.InSpace(ship)?"SOURCE_NOT_IN_SPACE":null;
    public static ProbeStockResult Launch(WorldState world,ShipState ship,AbilityState launcher,ProbeStock stock,long now,long sequence,string command,IReadOnlyList<string> ids){
        Binding(world,ship,launcher,stock);Clock(stock,now,sequence);
        if(Physical(ship) is {} physical)return new(stock,physical,0,0);
        if(launcher.Reload.DueAtUs is not null||launcher.ChargeChangeId is not null)return new(stock,"RELOAD_IN_PROGRESS",0,0);
        var result=ProbeLifecycle.Launch(stock,now,sequence,command,ids);if(!result.Applied)return result;
        launcher.Ammo=result.Stock.Loaded;launcher.ReadyAtUs=result.Stock.ReadyAtUs;return result;
    }
    public static ProbeStockResult Return(WorldState world,ShipState ship,AbilityState launcher,ProbeStock stock,long now,long sequence,IReadOnlyList<string> ids,string reason,string? command){
        Binding(world,ship,launcher,stock);Clock(stock,now,sequence);
        if(Physical(ship) is {} physical)return new(stock,physical,0,0);
        var result=ProbeLifecycle.Return(stock,now,sequence,ids,reason,command,100000);if(!result.Applied)return result;
        var key=Key(stock);var candidate=ship with{AmmoCargo=new(ship.AmmoCargo,StringComparer.Ordinal)};
        candidate.AmmoCargo[key]+=result.CargoCredited;
        if(!ChargeSwitching.Fits(world,candidate))return new(stock,"PROBE_RETURN_CAPACITY_POLICY_UNVERIFIED",0,0);
        // Keep the existing reservation and CargoBefore sample unchanged; only new return stock is credited.
        ship.AmmoCargo[key]=candidate.AmmoCargo[key];return result;
    }
    public static ProbeStockResult StartReload(WorldState world,ShipState ship,AbilityState launcher,ProbeStock stock,long now,long sequence){
        Binding(world,ship,launcher,stock);Clock(stock,now,sequence);
        if(Physical(ship) is {} physical)return new(stock,physical,0,0);
        if(ProbeLifecycle.NextExpiry(stock)==now)return new(stock,"PROBE_EXPIRY_DUE",0,0);
        if(now>long.MaxValue-launcher.ReloadSettings!.DurationUs)throw new EngineException("PROBE_LIFETIME_CLOCK","Reload deadline overflow.");
        // Reuse the production reload transaction on copies, then commit all related fields together.
        var candidate=Wire.Clone(launcher);var cargo=new Dictionary<string,int>(ship.AmmoCargo,StringComparer.Ordinal);
        var failure=ReloadSystem.Start(candidate,now,cargo);if(failure is not null)return new(stock,failure,0,0);
        var next=stock with{AtUs=now,LastSequence=sequence};ProbeLifecycle.Validate(next);
        ship.AmmoCargo[Key(stock)]=cargo[Key(stock)];CopyReload(candidate.Reload,launcher.Reload);return new(next,null,0,0);
    }
    public static ProbeStockResult FinishReload(WorldState world,ShipState ship,AbilityState launcher,ProbeStock stock,long now,long sequence,bool cancelled){
        Binding(world,ship,launcher,stock);Clock(stock,now,sequence);
        if(launcher.Reload.DueAtUs is not long due)return new(stock,"RELOAD_NOT_RUNNING",0,0);
        if(cancelled?now<launcher.Reload.StartedAtUs||now>due:now!=due)return new(stock,"PROBE_RELOAD_BOUNDARY",0,0);
        if(ProbeLifecycle.NextExpiry(stock)==now)return new(stock,"PROBE_EXPIRY_DUE",0,0);
        if(!cancelled&&Physical(ship) is {} physical)return new(stock,physical,0,0);
        var candidate=Wire.Clone(launcher);var cargo=new Dictionary<string,int>(ship.AmmoCargo,StringComparer.Ordinal);
        ReloadSystem.Finish(candidate,cancelled,cargo);
        var next=stock with{Loaded=candidate.Ammo,Cargo=cargo[Key(stock)],AtUs=now,LastSequence=sequence};ProbeLifecycle.Validate(next);
        launcher.Ammo=candidate.Ammo;ship.AmmoCargo[Key(stock)]=cargo[Key(stock)];CopyReload(candidate.Reload,launcher.Reload);
        return new(next,null,0,0);
    }
    static void CopyReload(ReloadState source,ReloadState target){
        target.Reserve=source.Reserve;target.Reserved=source.Reserved;target.StartedAtUs=source.StartedAtUs;
        target.DueAtUs=source.DueAtUs;target.CargoBefore=source.CargoBefore;
    }
}
