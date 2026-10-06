using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record CrystalCargoBudget(decimal Capacity,decimal AmmunitionAndScriptVolume,decimal CrystalVolume)
{
    public decimal OtherCargoVolume {get;init;}
    public decimal RequiredVolume=>AmmunitionAndScriptVolume+CrystalVolume+OtherCargoVolume;
    public bool Fits=>RequiredVolume<=Capacity;
}

/// <summary>Joint reservation budget for the pending crystal runtime integration. Other shared cargo
/// admission paths must consult this same budget when a world owns a physical crystal ledger.</summary>
public static class CrystalBattleCargo
{
    public static CrystalCargoBudget Inspect(EveCrystalBattleInventoryInput source,WorldState world,ShipState ship,CrystalBattleLedgerState state)
    {
        var graph=world.FittingGraphs.GetValueOrDefault(ship.Id);
        if(graph is null||graph.Snapshot.Source!=source.Source||graph.Snapshot.FitHash!=source.FitHash)
            throw new EngineException("CRYSTAL_CARGO_BINDING","Crystal inventory and ship cargo must share the same native fitting.");
        var capacity=graph.Snapshot.EvaluateBase(graph.Snapshot.Source).GetValueOrDefault("ship/38");
        if(capacity is null||capacity.UnitId!=9||Wire.Hash(capacity)!=Wire.Hash(source.CargoCapacity)
            ||graph.AmmoCargo is {} ammunition&&Wire.Hash(ammunition.Capacity)!=Wire.Hash(capacity))
            throw new EngineException("CRYSTAL_CARGO_BINDING","One source-bound capacity is required for physical crystals and shared ammunition.");
        if(!ChargeSwitching.CountsFit(world,ship))throw new EngineException("AMMO_CARGO_LIMIT","Existing ammunition reservations exceed inventory limits.");
        return new((decimal)capacity.Value,ChargeSwitching.RequiredCargoVolume(world,ship),CrystalExchangeSchedule.RequiredCargoVolume(state.Schedule)){OtherCargoVolume=CollectionCargo.ExtraVolume(world,ship)};
    }
    public static CrystalExchangeReservation Start(EveCrystalBattleInventoryInput source,WorldState world,ShipState ship,CrystalBattleLedgerState state,
        long sequence,string id,long expectedRevision,Dictionary<string,string?> destinations)
    {
        var budget=Inspect(source,world,ship,state);
        if(!budget.Fits)throw new EngineException("CRYSTAL_CARGO_OVERFLOW","Existing joint cargo reservations exceed capacity.");
        return CrystalBattleLedger.Start(source.Binding,state,sequence,world.TimeUs,
            new(id,expectedRevision,destinations,budget.Capacity-budget.AmmunitionAndScriptVolume-budget.OtherCargoVolume));
    }
    public static void Finish(EveCrystalBattleInventoryInput source,WorldState world,ShipState ship,CrystalBattleLedgerState state,
        long sequence,string id,bool cancelled,HashSet<string> unavailableModules)
    {
        var budget=Inspect(source,world,ship,state);
        var available=budget.Capacity-budget.AmmunitionAndScriptVolume-budget.OtherCargoVolume;
        if(!cancelled&&available<0)throw new EngineException("CRYSTAL_CARGO_OVERFLOW","Ammunition reservations already exceed capacity.");
        CrystalBattleLedger.Finish(source.Binding,state,sequence,world.TimeUs,new(id,cancelled,unavailableModules,Math.Max(0,available)));
    }
}
