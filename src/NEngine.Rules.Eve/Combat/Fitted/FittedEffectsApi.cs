using NEngine.Kernel.Attributes;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Fitted;

/// <summary>Cold projection of settled dynamic contributions; no simulation or ranking policy of its own.</summary>
public sealed class FittedEffectsApi
{
    private readonly CombatDefinition definition;
    private readonly IAttributeView attributes;
    private readonly ITableView<FittedHandles> handles;
    private readonly ITableView<FittedTarget> targets;

    internal FittedEffectsApi(CombatDefinition definition, IAttributeView attributes, ITableView<FittedHandles> handles,
        ITableView<FittedTarget> targets)
    { this.definition = definition; this.attributes = attributes; this.handles = handles; this.targets = targets; }

    public double Magnitude(EntityId module, int channel)
    {
        var target = targets.Read(module).Ordinal;
        return target < 0 ? 0 : Read(definition.Ship(target), handles.Read(module), channel);
    }

    public double DisruptionMagnitude(EntityId weapon, int channel)
    {
        ref readonly var turret = ref definition.ModuleOf(weapon);
        return Read(definition.Ship(turret.Ship), handles.Read(weapon), channel);
    }

    private double Read(EntityId target, in FittedHandles row, int channel) =>
        attributes.DynamicMagnitude(target, channel == 0 ? row.First : channel == 1 ? row.Second : row.Third);
}
