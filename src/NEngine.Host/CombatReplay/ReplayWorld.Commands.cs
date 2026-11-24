using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.World;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ReplayWorld
{
    private long commandBoundary = -1;
    private int commandSeeds;

    // This is a host resource envelope, not an EVE command-frequency rule. Partition translates the
    // complete ordered script/input/manual batch before advancing the kernel. Count the actual seed
    // expansion here, before enqueue, identically for live input and recorded replay commands.
    public IReadOnlyList<EventSeed>? Translate(IPartitionContext context, Command command)
    {
        if (commandBoundary != context.TimeUs)
        {
            commandBoundary = context.TimeUs;
            commandSeeds = 0;
        }
        var record = submissions[command.B - 1];
        var seeds = TranslateCore(context, command, out var droneGroup);
        // Drone groups retain their independent admitted member expansion and command budget.
        if (seeds is null || droneGroup)
            return seeds;
        // A two-seed weapon activation is atomic: never enqueue only its binding or activation.
        // Invalid commands produce their existing rejection without consuming queue capacity.
        if (seeds.Count > CombatAdmission.ReplayCommandSeedLimit - commandSeeds)
            return Reject(record, "COMMAND_LIMIT");
        commandSeeds += seeds.Count;
        return seeds;
    }

    private IReadOnlyList<EventSeed>? AuthoredCommand(IPartitionContext context, GlobalId subject,
        RecordedCommand record, long time)
    {
        if (record.Source != "input") return Reject(record, "UNSUPPORTED_MECHANISM");
        _ = context.TryLocal(subject, out var ship);
        if (record.Command.Action == ScenarioAuthoredCommands.Pulse)
            return [RadialPulse.Emit(time, record.CommandSeq, ship, record.Command.RadialPulse!.Value)];
        if (record.Command.Action == ScenarioAuthoredCommands.DelayedPulse)
        {
            var pulse = record.Command.RadialPulseAfter!.Value;
            if (pulse.DelayUs > long.MaxValue - time) return Reject(record, "INVALID_ARGS");
            // Equal payloads can use the same definition; the order key identifies each command.
            var pulseIndex = Definition.DelayedPulses.IndexOf(pulse);
            return [DelayedRadialPulse.Start(time, record.CommandSeq, ship, pulseIndex)];
        }
        var request = record.Command.Displacement!.Value.ToRequest();
        if (request.DelayUs > long.MaxValue - time) return Reject(record, "INVALID_ARGS");
        var requestIndex = Definition.Displacements.IndexOf(request);
        return [DelayedDisplacement.Start(time, record.CommandSeq, ship, requestIndex)];
    }
}
