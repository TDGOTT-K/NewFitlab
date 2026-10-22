using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Station;

/// <summary>C9-only ruleset parameters and fitted inventory admission; not a reference source.</summary>
public sealed record StationInput(long ServiceDurationUs);
public sealed record StationFitInput(CompiledFit Fit, int ChargeTypeId, long Quantity);
public sealed record StationDefinition(int ChargeTypeId, long InitialQuantity, long Capacity,
    double CargoCapacity, double ChargeVolume, bool DockingPrevented, long ServiceDurationUs);

public enum StationCommand : byte { Dock = 1, Undock, Resupply, Move, Activate, Lock }
internal enum StationEvent { Dock = 1, Undock, Resupply, Move, Complete }
public enum StationFailure : byte
{ None, DockingPrevented, SessionTimer, NotDocked, AlreadyDocked, Busy, Full, InTransit }

/// <summary>Station owns a dedicated slot after the ordinary Eve module families.</summary>
public sealed class StationFactory(CombatDefinition definition) : IModuleFactory
{
    public static readonly ModuleId Module = EveModules.Id(EveModule.Station);
    public ModuleId Id => Module;
    public ISimulationModule Create() => new StationModule(definition);
}

internal sealed class StationCommands(ModuleContext context)
{
    public void EndProtection(EntityId ship) =>
        context.Send(StationFactory.Module, new(ship, ship, EntityId.None, 1, 0, 0));
}
