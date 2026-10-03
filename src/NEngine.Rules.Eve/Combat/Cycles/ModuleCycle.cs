using System;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Cycles;

/// <summary>
/// Activation timing shared by every cycling module (frozen ActivationScheduling, rule
/// separate-paid-cycle-and-retry-v1). A library, not an owner: each mechanism module keeps these fields in
/// its own table row and calls these functions. There is no central activation switchboard.
/// </summary>
public static class ModuleCycle
{
    public const long NoTime = -1;

    /// <summary>Frozen <c>Due(a) = max(ReadyAtUs, Retry?.RetryAtUs ?? 0)</c>.</summary>
    public static long Due(long readyAtUs, long retryAtUs) =>
        Math.Max(readyAtUs, retryAtUs == NoTime ? 0 : retryAtUs);

    /// <summary>Frozen <c>Failed</c>: an active module retries one cycle later; an inactive one never does.</summary>
    public static long RetryAfterFailure(bool stillActive, long nowUs, long cycleUs) =>
        stillActive ? checked(nowUs + cycleUs) : NoTime;

    /// <summary>
    /// The one activation event of a module at <paramref name="dueUs"/>. Order key is the module entity index,
    /// which Admission assigned in (ship, module) ordinal order: the frozen activation loop order.
    /// </summary>
    public static EventSeed Activation(ModuleId owner, EntityId module, long dueUs, int code) =>
        new(dueUs, EvePhases.Id(EvePhase.OrdinaryActivation), module.Index, owner, code, module, 0, 0);
}
