namespace NEngine.Core;

public sealed partial class Simulation
{
    private void ResolveReactiveArmorCycles(string? onlyShipId=null)
    {
        foreach(var cycle in World.ReactiveArmorCycles.Where(c=>c.Status=="pending"&&(onlyShipId is null||c.ShipId==onlyShipId)).OrderBy(c=>c.ActivationSequence).ToArray())
        {
            var ship=World.Ships.Single(s=>s.Id==cycle.ShipId);
            var physical=ship.Destroyed||!DroneSystem.InSpace(ship)||ModuleThermal.IsBurned(ship,cycle.AbilityId);
            if(!physical&&cycle.DueAtUs>World.TimeUs)continue;
            var reason=ship.Destroyed?"SOURCE_DESTROYED":!DroneSystem.InSpace(ship)?"SOURCE_NOT_IN_SPACE":ModuleThermal.IsBurned(ship,cycle.AbilityId)?"MODULE_BURNED_OUT":"PAID_BOUNDARY";
            var ended=Emit(CombatEventKind.ReactiveArmorCycleEnded,ship.Id,entity:cycle.AbilityId,cause:cycle.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture),reason:reason);
            NativeReactiveArmor.End(World,cycle,physical,reason,ended.Sequence);
            Events[^1]=ended with{ReactiveArmorCycle=Wire.Clone(cycle)};
        }
    }
}
