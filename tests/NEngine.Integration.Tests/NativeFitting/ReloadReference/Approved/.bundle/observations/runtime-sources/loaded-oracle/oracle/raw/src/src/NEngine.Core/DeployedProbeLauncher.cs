namespace NEngine.Core;

/// <summary>Shared physical admission and payment for native sphere-launcher payload families.</summary>
public static class DeployedProbeLauncher
{
    public static string? Failure(WorldState w,ShipState ship,AbilityState a,int historyCount,string family="WARP_PROBE"){
        if(ship.Destroyed)return "SOURCE_DESTROYED";if(!DroneSystem.InSpace(ship))return "SOURCE_NOT_IN_SPACE";
        if(NativeJumpCloaking.Protected(ship,w.TimeUs))return family+"_JUMP_CLOAK_UNVERIFIED";
        if(NativeCloaking.ActionFailure(ship,w.TimeUs,CloakedAction.NonOffensiveModule) is {} cloak)return cloak;
        if(ModuleThermal.IsBurned(ship,a.Id))return "MODULE_BURNED_OUT";
        if(NaniteRepairSystem.Pending(w,ship.Id,a.Id))return "NANITE_MODULE_REPAIRING";
        if(ActionConstraintSystem.ActivationFailure(w,ship,a) is {} constraint)return constraint;
        if(a.Reload.DueAtUs is not null||a.ChargeChangeId is not null)return "RELOAD_IN_PROGRESS";
        if(a.ReadyAtUs>w.TimeUs)return family+"_COOLDOWN";
        if(!AmmunitionSystem.HasEnough(a))return "NO_AMMO";
        if(ship.Capacitor<ship.Capabilities!.Abilities[a.Id].CapacitorCost)return "CAPACITOR_INSUFFICIENT";
        return historyCount>=4096?family+"_HISTORY_BUDGET":null;
    }
}
public sealed partial class Simulation
{
    private CombatEvent CommitDeployedProbeLaunch(ShipState ship,AbilityState ability,double capacitorCost,long readyAtUs){
        ResourceSystem.SpendCapacitor(ship,capacitorCost,World.TimeUs);var spent=AmmunitionSystem.Consume(ability);ability.Activations++;ability.ReadyAtUs=readyAtUs;ability.Retry=null;
        var activation=Emit(CombatEventKind.Activated,ship.Id,entity:ability.Id,amount:capacitorCost);
        Emit(CombatEventKind.AmmunitionConsumed,ship.Id,entity:ability.Id,amount:spent.Consumed,cause:activation.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),ammunition:spent);return activation;
    }
}
