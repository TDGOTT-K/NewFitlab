using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Fitted;

internal enum FittedCommand { Base = 1, Effect }

/// <summary>Trusted admitted slots/effect sources. Only the fitted owner receives attribute mutations.</summary>
public sealed class FittedCommands
{
    private readonly ModuleContext producer;
    private readonly CombatDefinition definition;
    private FittedCommands(ModuleContext producer, CombatDefinition definition)
    {
        this.producer = producer;
        this.definition = definition;
    }

    public static FittedCommands Bind(ModuleContext producer, CombatDefinition definition)
    {
        _ = producer.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        return new(producer, definition);
    }

    public void SetBase(EntityId ship, int slot, double value) =>
        producer.Send(EveModules.Id(EveModule.Fitted), new(ship, ship, EntityId.None,
            (int)FittedCommand.Base, slot, value));

    internal void SetEffect(EntityId module, double first, double second = 0, double third = 0)
    {
        var source = producer.Api<FittedApi>(EveModules.Id(EveModule.Fitted)).Resolve(module);
        producer.Send(EveModules.Id(EveModule.Fitted), new(definition.Ship(source.Ship),
            definition.Ship(source.Target), module, (int)FittedCommand.Effect, 0, first, second, third));
    }
}
