using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Rules.Eve.Combat.Fitted;

internal enum FittedCommand { Base = 1, Effect }

/// <summary>Trusted admitted slots/effect sources. Only the fitted owner receives attribute mutations.</summary>
public sealed class FittedCommands
{
    private readonly ModuleContext producer;
    private readonly CombatDefinition definition;
    private readonly FittedApi fitted;

    private FittedCommands(ModuleContext producer, CombatDefinition definition, FittedApi fitted)
    {
        this.producer = producer;
        this.definition = definition;
        this.fitted = fitted;
    }

    public static FittedCommands Bind(ModuleContext producer, CombatDefinition definition)
    {
        // Resolve the published capability once at Bind, not during each effect/anchor boundary.
        var fitted = producer.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        return new(producer, definition, fitted);
    }

    public void SetBase(EntityId ship, int slot, double value)
    {
        // A base/skill slot can feed speed, mass or inertia through the compiled dependency graph.
        // Space's own base commands already anchored; repeating that same-time anchor is a no-op.
        if (definition.LiveControls) SpaceCommands.AnchorBeforeChange(producer, ship, ship);
        producer.Send(EveModules.Id(EveModule.Fitted), new(ship, ship, EntityId.None,
            (int)FittedCommand.Base, slot, value));
    }

    internal void SetEffect(EntityId module, double first, double second = 0, double third = 0)
    {
        var source = fitted.Resolve(module);
        var sourceShip = definition.Ship(source.Ship);
        var targetShip = source.Kind == ModuleKind.MicroJumpDrive ? sourceShip : definition.Ship(source.Target);
        // Web strength changes the desired velocity, including on expiry/removal. End the previous
        // interval before the fitted owner publishes the new speed. Non-live captures remain tick-sampled.
        // Other runtime effects change sensors, signatures or weapons, not motion parameters.
        if (definition.LiveControls && source.Kind == ModuleKind.StasisWeb)
            SpaceCommands.AnchorBeforeChange(producer, sourceShip, targetShip);
        producer.Send(EveModules.Id(EveModule.Fitted), new(sourceShip,
            targetShip, module, (int)FittedCommand.Effect, 0, first, second, third));
    }
}
