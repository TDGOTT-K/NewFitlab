namespace NEngine.Core;

public sealed record SharedAmmoSpend(string Key,long BeforeConsumed,long AfterConsumed);
public sealed record AmmunitionSpend(int Before,int Consumed,int After,string RuleVersion=AmmunitionSystem.RuleVersion)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SharedAmmoSpend? Cargo { get; init; }
}
public static class AmmunitionSystem
{
    public const string RuleVersion="per-activation-charge-v2";
    public static void ValidateDefinition(int perActivation,int loaded,ReloadSettings? reload)
    {
        if(perActivation is <0 or >100000||perActivation==0&&(loaded!=0||reload is not null)
            ||reload is not null&&reload.Capacity<perActivation)
            throw new EngineException("AMMUNITION_DEFINITION","Use 0 with no stored charges/reload, or a positive charge count fitting the magazine.");
    }
    public static bool HasEnough(AbilityState a)
    {
        if(a.AmmoPerActivation is <0 or >100000||a.Ammo<0)throw new EngineException("AMMUNITION_STATE","Invalid stored charges or consumption rate.");
        return a.Ammo>=a.AmmoPerActivation;
    }
    public static AmmunitionSpend Consume(AbilityState a)
    {
        if(!HasEnough(a))throw new EngineException("NO_AMMO","Insufficient charges for a complete activation.");
        SharedAmmoSpend? cargo=null;
        if(a.ReloadSettings?.CargoKey is string key){
            var previous=a.AmmoConsumedByPool.GetValueOrDefault(key);
            if(previous<0)throw new EngineException("AMMUNITION_STATE","Negative cumulative charge consumption.");
            var next=checked(previous+a.AmmoPerActivation);
            cargo=new(key,previous,next);a.AmmoConsumedByPool[key]=next;
        }
        var before=a.Ammo;a.Ammo-=a.AmmoPerActivation;return new(before,a.AmmoPerActivation,a.Ammo){Cargo=cargo};
    }
    public static void ValidateConsumption(AbilityState a,ShipState ship,WorldState? world=null)
    {
        if(a.AncillaryFueledActivations<0||a.AncillaryFueledActivations>a.Activations||!NativeAncillaryRepair.Is(a)&&a.AncillaryFueledActivations!=0)
            throw new EngineException("CHECKPOINT_AMMO_CONSUMPTION","Only source-bound ancillary repairs may pay unfueled cycles.");
        if(a.DefenderLaunches<0||a.DefenderLaunches>a.Activations||!NativeDefender.Is(a)&&a.DefenderLaunches!=0)
            throw new EngineException("CHECKPOINT_AMMO_CONSUMPTION","Only source-bound Defender launches may differ from paid scan cycles.");
        if(a.Activations is <0 or >200000||a.AmmoPerActivation is <0 or >100000||a.AmmoConsumedByPool is null||a.AmmoConsumedByPool.Count>128||a.AmmoConsumedByPool.Any(p=>p.Value is <=0 or >20_000_000_000L||!ship.AmmoCargo.ContainsKey(p.Key)))
            throw new EngineException("CHECKPOINT_AMMO_CONSUMPTION","Invalid cumulative pool consumption.");
        var key=a.ReloadSettings?.CargoKey;
        var allowed=new HashSet<string>(StringComparer.Ordinal);if(key is not null)allowed.Add(key);
        if(world is not null&&ChargeSwitching.Registry(world,ship.Id,a.Id) is {} registry){allowed.Add(registry.InitialPoolKey);allowed.UnionWith(world.ChargeChanges.Where(c=>c.ShipId==ship.Id&&c.AbilityId==a.Id&&c.Status=="completed").Select(c=>c.ToKey));}
        if(key is null?a.AmmoConsumedByPool.Count!=0:a.AmmoConsumedByPool.Keys.Any(k=>!allowed.Contains(k))||a.AmmoConsumedByPool.Values.Sum()!=Consumed(a))
            throw new EngineException("CHECKPOINT_AMMO_CONSUMPTION","Recorded charge identity or total differs from admitted activations.");
    }
    public static long Consumed(AbilityState a)=>checked((NativeAncillaryRepair.Is(a)?a.AncillaryFueledActivations:NativeDefender.Is(a)?a.DefenderLaunches:a.Activations)*(long)a.AmmoPerActivation);
}
