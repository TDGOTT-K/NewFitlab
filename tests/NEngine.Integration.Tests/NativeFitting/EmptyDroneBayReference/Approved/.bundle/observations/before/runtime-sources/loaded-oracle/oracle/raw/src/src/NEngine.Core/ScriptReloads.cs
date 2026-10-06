using System.Text.Json.Serialization;

namespace NEngine.Core;

[JsonConverter(typeof(JsonStringEnumConverter<ScriptReloadStorage>))]
public enum ScriptReloadStorage { private_reserve, shared_cargo }
public sealed record ScriptReloadInventory(ScriptReloadStorage Storage,string OwnerEntityId,string? PoolKey,
    ScriptNumber AvailableRounds,ScriptNumber ReservedRounds);

public static class ScriptReloads
{
    // Read only the current, already team-filtered ship snapshot. Source fitting stock is not live inventory.
    public static ScriptAbilityReload Describe(ShipState ship,AbilityState ability)
    {
        if(ability.ReloadSettings is not {} settings)
            return new(ScriptSupport.unsupported,"NO_ORDINARY_RELOAD_CONFIGURATION",null,null,null,null);
        var key=settings.CargoKey;
        var available=key is null?ScriptNumber.Known(ability.Reload.Reserve):
            ship.AmmoCargo.TryGetValue(key,out var rounds)?ScriptNumber.Known(rounds):
            ScriptNumber.Read(null,"RELOAD_POOL_NOT_OBSERVED");
        return new(ScriptSupport.supported,"REGISTERED_ORDINARY_RELOAD",settings.Capacity,settings.Automatic,
            ability.Reload.StartedAtUs,ability.Reload.DueAtUs){
                Inventory=new(key is null?ScriptReloadStorage.private_reserve:ScriptReloadStorage.shared_cargo,
                    ship.Id,key,available,ScriptNumber.Known(ability.Reload.Reserved))};
    }
}
