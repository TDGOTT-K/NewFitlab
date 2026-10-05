namespace NEngine.Core;

public sealed partial class Simulation
{
    private void EmitCrystal(CombatEventKind kind,ShipState ship)
    {
        var entry=ship.CrystalLedger!.Entries[^1];
        var ev=Emit(kind,ship.Id,entity:entry.Request?.Id??entry.Resolution?.Id,reason:CrystalExchangeSchedule.RuleVersion);
        Events[^1]=ev with{CrystalChange=Wire.Clone(entry),CrystalLifecycle=Wire.Clone(World.CrystalLifecycles[(entry.Request?.Id??entry.Resolution!.Id)])};
    }
    private void ResolveCrystals()
    {
        var changed=false;
        foreach(var ship in World.Ships.OrderBy(s=>s.Id,StringComparer.Ordinal)){
            if(ship.CrystalLedger is not {} ledger)continue;
            foreach(var pending in ledger.Schedule.Pending.Values.OrderBy(p=>p.Id,StringComparer.Ordinal).ToArray()){
                var reason=ship.Destroyed?"SOURCE_DESTROYED":!DroneSystem.InSpace(ship)?"SOURCE_NOT_IN_SPACE":pending.Destinations.Keys.Any(m=>ModuleThermal.IsBurned(ship,m))?"MODULE_BURNED_OUT":null;
                var cancel=reason is not null;
                if(!cancel&&pending.DueAtUs>World.TimeUs)continue;
                try{CrystalSwitching.Finish(World,ship,pending.Id,cancel,reason);}
                catch(EngineException e)when(!cancel&&e.Code is "CRYSTAL_CARGO_OVERFLOW" or "CRYSTAL_MODULE_BUSY"){
                    cancel=true;CrystalSwitching.Finish(World,ship,pending.Id,true,e.Code);
                }
                EmitCrystal(cancel?CombatEventKind.CrystalChangeCancelled:CombatEventKind.CrystalChangeCompleted,ship);
                changed=true;
            }
        }
        if(changed)ReconcileEffectsAndLocks();
    }
}
