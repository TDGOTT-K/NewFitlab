namespace NEngine.Core;

public sealed record AmmoCargoTransfer(string Key,int BeforeAvailable,int AfterAvailable,int Quantity,string Phase,string RuleVersion=AmmoCargoSystem.RuleVersion);
public static class AmmoCargoSystem
{
    public const string RuleVersion="shared-ammo-cargo-v2";
    public static void ValidateDefinition(ShipState ship){
        if(ship.AmmoCargo is null||ship.AmmoCargo.Count>128||ship.AmmoCargo.Any(p=>p.Value is <0 or >100000)||ship.Fighter is not null&&ship.AmmoCargo.Count!=0)
            throw new EngineException("AMMO_CARGO_DEFINITION","Bounded explicit ammunition pools required; fighter service uses its own supply model.");
        foreach(var key in ship.AmmoCargo.Keys)Fitting.FittingCompiler.CheckId(key);
        foreach(var a in ship.Abilities.Where(a=>a.ReloadSettings?.CargoKey is not null)){
            if(ship.Fighter is not null||!ship.AmmoCargo.ContainsKey(a.ReloadSettings!.CargoKey!)||a.Reload.Reserve!=0)
                throw new EngineException("AMMO_CARGO_DEFINITION","Shared reload requires an existing local pool and no private reserve.");
        }
    }
    public static int Available(AbilityState ability,Dictionary<string,int> cargo)=>ability.ReloadSettings?.CargoKey is string key?cargo[key]:ability.Reload.Reserve;
    public static void ValidateState(ShipState ship,ShipState original,WorldState? world=null){
        if(ship.AmmoCargo is null||!ship.AmmoCargo.Keys.Order(StringComparer.Ordinal).SequenceEqual(original.AmmoCargo.Keys.Order(StringComparer.Ordinal))||ship.AmmoCargo.Values.Any(v=>v is <0 or >100000))
            throw new EngineException("CHECKPOINT_AMMO_CARGO","Ammunition pool identities or bounds changed.");
        foreach(var key in original.AmmoCargo.Keys){
            var initialTotal=original.AmmoCargo[key]+original.Abilities.Where(a=>a.ReloadSettings?.CargoKey==key).Sum(a=>a.Ammo);
            if(ship.Abilities.Where(a=>a.ReloadSettings?.CargoKey==key).Any(a=>a.Reload.CargoBefore>initialTotal))
                throw new EngineException("CHECKPOINT_AMMO_CARGO","Reserved stock sample exceeds the initial pool.");
            long Total(ShipState s)=>s.AmmoCargo[key]+s.Abilities.Where(a=>a.ReloadSettings?.CargoKey==key).Sum(a=>(long)a.Ammo+a.Reload.Reserved)
                +s.Abilities.Sum(a=>a.AmmoConsumedByPool.GetValueOrDefault(key))+s.ScriptSelections.Values.Count(v=>v==key);
            var pending=world?.ChargeChanges.Where(c=>c.ShipId==ship.Id&&c.ToKey==key&&c.Status=="pending").Sum(c=>(long)c.Reserved)??0;
            pending+=world?.ScriptChanges.Count(c=>c.ShipId==ship.Id&&c.ToKey==key&&c.Status=="pending")??0;
            var nanite=key==NaniteRepairSystem.PasteKey?world?.NaniteRepairs.Where(j=>j.ShipId==ship.Id).Sum(j=>j.Status=="pending"?(long)j.ReservedPaste:(long)(j.ConsumedPaste??0)+(j.LostPaste??0))??0:0;
            if(Total(ship)+pending+nanite+(world is null?0:ProbeRuntime.Outstanding(world,ship.Id,key))!=Total(original))throw new EngineException("CHECKPOINT_AMMO_CARGO","Shared stock, loaded scripts, magazines, reservations, nanite use/loss and consumption do not conserve ammunition.");
        }
    }
}
