using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayWorld
{
    // Admission already owns weapon/charge compatibility. This route accepts only that fixed identity;
    // it cannot introduce another charge, reserve, magazine, payment policy or runtime mechanism.
    private IReadOnlyList<EventSeed>? ReloadCommand(RecordedCommand record, FittedModule module,
        EntityId entity, long time)
    {
        if (record.Command.ChargeTypeId is not > 0) return Reject(record, "INVALID_ARGS");
        if (!CanReload(module) || record.Command.ChargeTypeId != module.ReloadChargeTypeId)
            return Reject(record, "UNSUPPORTED_MECHANISM");
        // Rules is the sole owner of cycle/reload eligibility, reservation and completion. In particular,
        // do not translate reload into deactivate/activate or reset the persistent run/repeat intent.
        return [new(time, EvePhases.Id(EvePhase.PreDecisionReload), record.CommandSeq,
            EveModules.Id(EveModule.Turrets), 4, entity, 0, -1)];
    }

    internal static bool CanReload(FittedModule module) => !module.IsDroneWeapon
        && module.Kind is ModuleKind.Turret or ModuleKind.Missile;
}
