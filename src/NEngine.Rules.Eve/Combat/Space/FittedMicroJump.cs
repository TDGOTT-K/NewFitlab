using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Warp;

namespace NEngine.Rules.Eve.Combat.Space;

public readonly record struct MicroJumpRow(bool Spooling, long StartedAtUs, long ReadyAtUs,
    long Activations, Vec3 Facing, TimerHandle Completion);

internal sealed class MicroJumpCodec : IRowCodec<MicroJumpRow>
{
    public void Write(StateWriter writer, in MicroJumpRow row)
    {
        writer.Int32(row.Spooling ? 1 : 0);
        writer.Int64(row.StartedAtUs);
        writer.Int64(row.ReadyAtUs);
        writer.Int64(row.Activations);
        writer.Double(row.Facing.X); writer.Double(row.Facing.Y); writer.Double(row.Facing.Z);
        writer.Int32(row.Completion.Slot); writer.Int64(row.Completion.Generation);
    }
}

public sealed class MicroJumpApi(ITableView<MicroJumpRow> rows)
{
    public MicroJumpRow Read(EntityId module) => rows.Read(module);
}

internal sealed partial class SpaceModule
{
    private const int PayMicroJump = 14;
    private const int CompleteMicroJump = 15;
    private const double MicroJumpDistance = 100_000;
    private TableWriter<MicroJumpRow> microJumps = null!;
    private int[] scramblers = [];
    private WarpApi? tackle;
    private ThermalApi thermal = null!;

    private void InitializeMicroJumps(ModuleContext context)
    {
        var driveCount = 0;
        var scramblerCount = 0;
        foreach (var module in definition.Modules)
        {
            if (module.Kind == ModuleKind.MicroJumpDrive) driveCount++;
            if (module.Warp is { ScramblesMicroJump: true }) scramblerCount++;
        }
        if (driveCount == 0) return;
        scramblers = new int[scramblerCount];
        microJumps = context.CreateTable(new MicroJumpCodec());
        for (int m = 0, s = 0; m < definition.Modules.Length; m++)
        {
            ref readonly var module = ref definition.Modules[m];
            if (module.Warp is { ScramblesMicroJump: true }) scramblers[s++] = m;
            if (module.Kind != ModuleKind.MicroJumpDrive) continue;
            var entity = definition.Module(m);
            microJumps.Write(entity, default);
            if (module.Active)
                context.Schedule(new(0, EvePhases.Id(EvePhase.OrdinaryActivation), entity.Index,
                    context.Id, PayMicroJump, entity, 0, -2));
        }
        context.Publish(new MicroJumpApi(microJumps.View));
    }

    private bool Scrambled(int ship)
    {
        foreach (var index in scramblers)
        {
            var entity = definition.Module(index);
            if (tackle!.Read(entity).EffectActive && fitted.Resolve(entity).Target == ship) return true;
        }
        return false;
    }

    private void HandleMicroJump(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        var row = microJumps.Read(entity);
        var module = fitted.Resolve(entity);
        var ship = definition.Ship(module.Ship);
        var now = context.TimeUs;
        if (item.Data.Code == ReplayControls.Start)
        {
            context.Schedule(item.Data with { Phase = EvePhases.Id(EvePhase.OrdinaryActivation), Code = PayMicroJump });
            return;
        }
        if (item.Data.Code == ReplayControls.Stop)
        {
            ProjectionFacts.Command(definition, context, item, ship, EntityId.None, entity, !row.Spooling,
                row.Spooling ? EveReason.CycleInProgress : EveReason.None);
            return;
        }
        var inSpace = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense)).InSpace(ship);
        if (item.Data.Code == CompleteMicroJump)
        {
            var scrambled = Scrambled(module.Ship);
            if (inSpace && !scrambled) Jump(ship, row.Facing, context);
            EndMicroJump(entity, module, row, context);
            return;
        }
        var reason = !inSpace ? EveReason.EntityNotInSpace : !module.Online ? EveReason.ModuleOffline
            : thermal.Burned(entity) ? EveReason.ModuleBurnedOut : row.Spooling ? EveReason.CycleInProgress
            : now < row.ReadyAtUs ? EveReason.ReactivationDelay : Scrambled(module.Ship) ? EveReason.MicroJumpInhibited
            : capacitor.Amount(ship, now) < module.CapacitorCost ? EveReason.InsufficientCapacitor : EveReason.None;
        ProjectionFacts.Command(definition, context, item, ship, EntityId.None, entity,
            reason == EveReason.None, reason);
        if (reason != EveReason.None) return;
        warpPayment.Spend(ship, entity, module.CapacitorCost);
        attributes.SetEffect(entity, module.MicroJump!.SignaturePercent);
        var due = checked(now + module.CycleUs);
        var completion = context.ScheduleTimer(new(due, EvePhases.Id(EvePhase.PreDecisionRepair), entity.Index,
            context.Id, CompleteMicroJump, entity, 0, 0));
        var facing = Facing(ship, Sample(ship, now).Velocity, row.Facing);
        microJumps.Write(entity, new(true, now, checked(due + module.MicroJump.CooldownUs),
            row.Activations + 1, facing, completion));
        context.Emit((int)EveEvent.Activated, ship, ship, entity, module.CapacitorCost);
    }

    private Vec3 Facing(EntityId ship, Vec3 velocity, Vec3 fallback) =>
        navigation.Read(ship) is { Mode: NavigationMode.Align } nav ? nav.Heading
            : AlignSteering.Unit(velocity, fallback == Vec3.Zero ? new(1, 0, 0) : fallback);

    private void Jump(EntityId ship, Vec3 fallback, ModuleContext context)
    {
        Advance(ship, context.TimeUs);
        var facing = Facing(ship, rows.Read(ship).Velocity, fallback);
        Displace(ship, facing * MicroJumpDistance);
        context.CancelTimer(navigation.Read(ship).Guidance);
        CancelWarp(ship, context);
        navigation.Write(ship, new(NavigationMode.Stop, EntityId.None, 0));
        controls.Write(ship, new(Vec3.Zero, context.TimeUs));
    }

    private void EndMicroJump(EntityId entity, in FittedModule module, in MicroJumpRow row, ModuleContext context)
    {
        var ship = definition.Ship(module.Ship);
        context.CancelTimer(row.Completion);
        attributes.SetEffect(entity, 0);
        microJumps.Write(entity, row with { Spooling = false, Completion = default,
            ReadyAtUs = checked(context.TimeUs + module.MicroJump!.CooldownUs),
            Facing = Facing(ship, Sample(ship, context.TimeUs).Velocity, row.Facing) });
    }
}
