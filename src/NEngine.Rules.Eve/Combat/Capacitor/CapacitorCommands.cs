using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Capacitor;

internal enum CapacitorCommand { Spend = 1, Gain }

/// <summary>
/// Bound sender for already approved capacitor payments. The activation phase settles each producer event
/// before the next activation checks availability. No direct access to the receiver's write handle.
/// </summary>
public sealed class CapacitorCommands
{
    private readonly ModuleContext producer;
    private CapacitorCommands(ModuleContext producer) => this.producer = producer;

    public static CapacitorCommands Bind(ModuleContext producer)
    {
        _ = producer.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
        return new(producer);
    }

    public void Spend(EntityId ship, EntityId module, double amount) =>
        producer.Send(EveModules.Id(EveModule.Capacitor),
            new(ship, ship, module, (int)CapacitorCommand.Spend, 0, amount));

    /// <summary>Admitted transfer already limits gain to the recipient's available headroom.</summary>
    public void Gain(EntityId ship, EntityId module, double amount) =>
        producer.Send(EveModules.Id(EveModule.Capacitor),
            new(ship, ship, module, (int)CapacitorCommand.Gain, 0, amount));
}
