using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Station;
using NEngine.World;

namespace NEngine.Rules.Eve.Combat.Admission;

/// <summary>Cold command/service admission over World; never runs inside a kernel tick.</summary>
public sealed class StationCommandAdmission(CombatDefinition definition, StationApi state, GlobalId station)
{
    public IReadOnlyList<EventSeed>? Translate(IPartitionContext context, Command command,
        long? executionTimeUs = null)
    {
        context.TryLocal(command.Subject, out var local);
        var ordinal = definition.ShipOrdinal(local);
        var parameters = definition.Ships[ordinal].Station!;
        if (!Enum.IsDefined((StationCommand)command.Code) || command.Code is < 1 or > 6) return null;
        var kind = (StationCommand)command.Code;
        var at = executionTimeUs ?? checked(context.TimeUs + 1);
        var delay = checked(at - context.TimeUs);
        var order = command.B;
        var module = StationFactory.Module;
        var entity = local;
        var code = command.Code;
        long token = 0;
        var value = command.Value;
        if (kind is StationCommand.Dock or StationCommand.Undock or StationCommand.Resupply
            && command.Target != station) return null;
        if (kind == StationCommand.Resupply)
        {
            if (command.A is < 1 or > 100_000_000) return null;
            value = context.Supply.Available(context.Id, command.Target, parameters.ChargeTypeId, command.A);
            if (value < 0 || value > command.A) throw new InvalidDataException("Invalid supply policy result.");
            token = context.Schedule((int)StationCommand.Resupply, command.Issuer, command.Subject,
                checked(delay + parameters.ServiceDurationUs));
        }
        else if (kind is StationCommand.Lock or StationCommand.Activate)
        {
            if (kind == StationCommand.Lock)
            {
                if (!context.TryLocal(command.Target, out var target) || target == local) return null;
                token = definition.ShipOrdinal(target);
                module = EveModules.Id(EveModule.Targeting);
                code = 1;
            }
            else
            {
                var found = -1;
                for (var m = 0; m < definition.Modules.Length; m++)
                    if (definition.Modules[m].Ship == ordinal) found = m;
                if (found < 0) return null;
                entity = definition.Module(found);
                if (definition.Modules[found].Kind == ModuleKind.LocalRepair)
                {
                    module = EveModules.Id(EveModule.Repairs);
                    code = 3;
                }
                else
                {
                    if (!context.TryLocal(command.Target, out var target) || target == local) return null;
                    token = definition.ShipOrdinal(target);
                    module = EveModules.Id(EveModule.Turrets);
                    code = 3;
                }
            }
        }
        else if (kind == StationCommand.Move && (!double.IsFinite(value) || value is < 0 or > 1)) return null;
        return [new(at, EvePhases.Id(EvePhase.PreDecisionReload), order, module, code, entity, token, value)];
    }

    public void Complete(IPartitionContext context, ServiceJob job)
    {
        context.TryLocal(job.Subject, out var local);
        var row = state.Read(local);
        // Duplicate/busy/rejected requests have World jobs but never a matching kernel receipt.
        if (row.CompletedJob != job.Id) return;
        var parameters = definition.Ships[definition.ShipOrdinal(local)].Station!;
        context.Inventory.Add(job.Subject, parameters.ChargeTypeId, row.Transferred);
    }
}
