using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Defense;

internal enum DefenseCommand { Damage = 1, RepairShield, RepairArmor, RepairHull, DestroyCarriedDrone }

/// <summary>
/// Sender capability bound once by the producer in Bind. Routing and wire layout stay with Defense;
/// requests never expose its write handle. Repair amounts are requested amounts, not pre-clamped results.
/// </summary>
public sealed class DefenseCommands
{
    private readonly ModuleContext producer;
    private DefenseCommands(ModuleContext producer) => this.producer = producer;

    public static DefenseCommands Bind(ModuleContext producer)
    {
        _ = producer.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        return new(producer);
    }

    public void Damage(EntityId source, EntityId target, EntityId weapon, long cause, double amount,
        in DamageVector normalizedProfile) =>
        producer.Send(EveModules.Id(EveModule.Defense),
            normalizedProfile.ToCommand(source, target, weapon, (int)DefenseCommand.Damage, cause, amount));

    // Lifecycle loss is not a damage packet or a second ShipDestroyed event.
    internal void DestroyCarriedDrone(EntityId drone) =>
        producer.Send(EveModules.Id(EveModule.Defense),
            new(drone, drone, EntityId.None, (int)DefenseCommand.DestroyCarriedDrone, 0, 0));

    public void Repair(EntityId source, EntityId target, EntityId module, long cause, RepairLayer layer,
        double requested)
    {
        var code = layer switch
        {
            RepairLayer.Shield => DefenseCommand.RepairShield,
            RepairLayer.Armor => DefenseCommand.RepairArmor,
            RepairLayer.Hull => DefenseCommand.RepairHull,
            _ => throw new KernelFaultException(KernelFault.Registration),
        };
        producer.Send(EveModules.Id(EveModule.Defense), new(source, target, module, (int)code, cause, requested));
    }
}
