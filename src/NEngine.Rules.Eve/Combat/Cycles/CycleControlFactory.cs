using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Cycles;

internal sealed class CycleControlFactory(CombatDefinition definition, IModuleFactory owner) : IModuleFactory
{
    public ModuleId Id => owner.Id;
    public ISimulationModule Create() => CycleControl.Wrap(definition, owner.Create());
}
