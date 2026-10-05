namespace NEngine.Core;

public sealed record ReloadDefinition(int Capacity,int Reserve,string DurationRef,bool Automatic,string? CargoKey=null);
public sealed record ReloadSettings(int Capacity,long DurationUs,bool Automatic,string? CargoKey=null);
public sealed record ReloadState
{
    public int Reserve { get; set; }
    public int Reserved { get; set; }
    public long? StartedAtUs { get; set; }
    public long? DueAtUs { get; set; }
    public int? CargoBefore { get; set; }
}
public sealed record ReloadProjection(int Capacity,double ReloadSeconds,double ColdSustainedDps,
    string Scope="full_magazines_unlimited_reserve_constant_cold_damage_cycle_no_application")
{ public int AmmoPerActivation { get; init; } = 1; public int ActivationsPerMagazine=>Capacity/AmmoPerActivation; }

public static class ReloadSystem
{
    public const string RuleVersion="cycle-end-reserved-reload-v4";
    public static void ValidateDefinition(ReloadSettings settings,int loaded,int reserve)
    {
        if(settings.Capacity is <1 or >100000 || loaded<0 || loaded>settings.Capacity || reserve is <0 or >100000
            ||settings.DurationUs is <1 or >3600_000_000L)
            throw new EngineException("RELOAD_DEFINITION","Explicit bounded capacity, stock and positive reload duration required.");
    }
    public static string? Start(AbilityState a,long now,Dictionary<string,int>? cargo=null)
    {
        if(a.ReloadSettings is not {} settings)return "RELOAD_UNSUPPORTED";
        if(a.Reload.DueAtUs is not null||a.ChargeChangeId is not null)return "RELOAD_IN_PROGRESS";
        if(a.ReadyAtUs>now)return "CYCLE_IN_PROGRESS";
        if(a.Ammo>=settings.Capacity)return "MAGAZINE_FULL";
        if(settings.CargoKey is string key&&(cargo is null||!cargo.ContainsKey(key)))throw new EngineException("AMMO_CARGO_DEFINITION","Missing shared ammunition pool.");
        var available=settings.CargoKey is string pool?cargo![pool]:a.Reload.Reserve;
        if(available<=0)return "NO_RESERVE_AMMO";
        var count=Math.Min(settings.Capacity-a.Ammo,available);
        if(settings.CargoKey is string shared){cargo![shared]-=count;a.Reload.CargoBefore=available;}else a.Reload.Reserve-=count;
        a.Reload.Reserved=count;
        a.Reload.StartedAtUs=now;a.Reload.DueAtUs=checked(now+settings.DurationUs);
        return null;
    }
    public static int Finish(AbilityState a,bool cancelled,Dictionary<string,int>? cargo=null)
    {
        var count=a.Reload.Reserved;
        if(a.ReloadSettings?.CargoKey is string key&&(cargo is null||!cargo.ContainsKey(key)))throw new EngineException("AMMO_CARGO_DEFINITION","Missing shared ammunition pool.");
        if(cancelled){if(a.ReloadSettings?.CargoKey is string pool)cargo![pool]+=count;else a.Reload.Reserve+=count;}else a.Ammo+=count;
        a.Reload.Reserved=0;a.Reload.StartedAtUs=null;a.Reload.DueAtUs=null;a.Reload.CargoBefore=null;
        return count;
    }
    public static void ValidateState(AbilityState a,AbilityState original,ShipState ship,long now,long supplied=0)
    {
        var r=a.Reload;
        if(a.ReloadSettings is null){
            if(Wire.Hash(r)!=Wire.Hash(new ReloadState()))throw new EngineException("CHECKPOINT_RELOAD","Reload state without settings.");
            if(a.Activations>200000||(long)a.Ammo+AmmunitionSystem.Consumed(a)!=original.Ammo+supplied)
                throw new EngineException("CHECKPOINT_AMMUNITION","Stored charges and consumed charges differ from initial inventory.");
            return;
        }
        var s=a.ReloadSettings;
        var shared=s.CargoKey is not null;
        if(r.Reserve<0||r.Reserved<0||a.Ammo>s.Capacity||a.Activations>200000
            ||(shared?r.Reserve!=0||supplied!=0:(long)a.Ammo+r.Reserve+r.Reserved+AmmunitionSystem.Consumed(a)!=(long)original.Ammo+original.Reload.Reserve+supplied)
            ||(!shared&&r.CargoBefore is not null)||(r.DueAtUs is null&&r.CargoBefore is not null)
            ||(r.DueAtUs is null)!=(r.StartedAtUs is null)
            ||(r.DueAtUs is null?r.Reserved!=0:
                ship.Destroyed||ModuleThermal.IsBurned(ship,a.Id)||r.Reserved==0||shared&&(r.CargoBefore is null or <1 or >100000)
                ||r.Reserved!=Math.Min(s.Capacity-a.Ammo,shared?r.CargoBefore??0:(long)r.Reserve+r.Reserved)||r.StartedAtUs<0||r.StartedAtUs>now
                ||r.DueAtUs<=now||r.DueAtUs-r.StartedAtUs!=s.DurationUs||a.ReadyAtUs>r.StartedAtUs))
            throw new EngineException("CHECKPOINT_RELOAD","Reload clock or ammunition conservation differs.");
    }
    public static ReloadProjection? Project(AbilityState a,AbilityCapabilities stats)=>a.ReloadSettings is not {} s?null:
        new(s.Capacity,s.DurationUs/1e6,ColdSustainedDps(s.Capacity/a.AmmoPerActivation,s.DurationUs/1e6,stats.Damage,stats.CycleUs/1e6)){AmmoPerActivation=a.AmmoPerActivation};
    public static double ColdSustainedDps(int activations,double reloadSeconds,double damage,double cycleSeconds)
    {
        if(activations<=0||!double.IsFinite(reloadSeconds)||reloadSeconds<0||!double.IsFinite(damage)||damage<0||!double.IsFinite(cycleSeconds)||cycleSeconds<=0)
            throw new EngineException("RELOAD_PROJECTION","Positive activation count and cycle, nonnegative finite damage/reload required.");
        return AttributeEvaluator.Finite(damage*activations/(activations*cycleSeconds+reloadSeconds));
    }
}
