using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Rules.Eve.Combat.Fitted;

internal sealed partial class FittedModuleState
{
    internal const int OverloadEvent = 94, ThermalEnd = 95, ThermalStart = 96, ThermalDamage = 97;
    internal const int ActiveGuard = 98, CancelHeat = 99;
    internal const int ThermalSelect = 103;
    private TableWriter<ThermalRow>[] thermal = [];
    private TableWriter<RackHeatRow>[] racks = [];
    private ThermalApi heat = null!;

    private void InitializeThermal(ModuleContext context)
    {
        if (!definition.LiveControls) return;
        thermal = new TableWriter<ThermalRow>[24];
        var views = new ITableView<ThermalRow>[24];
        for (var i = 0; i < thermal.Length; i++)
        { thermal[i] = context.CreateTable(new ThermalCodec()); views[i] = thermal[i].View; }
        racks = new TableWriter<RackHeatRow>[3];
        var rackViews = new ITableView<RackHeatRow>[3];
        for (var i = 0; i < 3; i++)
        { racks[i] = context.CreateTable(new RackHeatCodec()); rackViews[i] = racks[i].View; }
        heat = new(definition, views, rackViews);
        context.Publish(heat);
        for (var s = 0; s < definition.Ships.Length; s++)
        {
            var fit = definition.Ships[s].Fitted;
            if (fit is null) continue;
            var ship = definition.Ship(s);
            if (fit.InitialGuards is { } guards)
                for (var g = 0; g < guards.Length; g++) attributes.SetGuard(ship, g, guards[g]);
            if (fit.Thermal is not { } input) continue;
            for (var r = 0; r < 3; r++) racks[r].Write(ship, new(0, 0, 0, input.Racks[r].Dissipation));
            for (var m = 0; m < input.Members.Length; m++)
            {
                var member = input.Members[m];
                thermal[m].Write(ship, new(member.Hitpoints, -1, member.Overloaded, member.Overloaded, -1, 0, false));
            }
        }
    }

    private void Guard(EntityId ship, int item, int stage, bool value)
    {
        var fit = definition.Body(ship.Index).Fitted!;
        var guard = item * 3 + stage;
        if (fit.InitialGuards is not null && guard < fit.Program.GuardCount)
        {
            attributes.SetGuard(ship, guard, value);
            HullChanged(ship);
        }
    }

    private void SetApplied(EntityId ship, int index, bool applied)
    {
        var row = thermal[index].Read(ship);
        thermal[index].Write(ship, row with { Applied = applied });
        Guard(ship, definition.Body(ship.Index).Fitted!.Thermal!.Members[index].Item, 2, applied);
    }

    private void HandleThermal(in ScheduledEvent item, ModuleContext context)
    {
        var entity = item.Data.Entity;
        var module = definition.ModuleOf(entity);
        var ship = definition.Ship(module.Ship);
        var index = module.ThermalMember;
        if (item.Data.Code == ThermalSelect)
        {
            var current = thermal[index].Read(ship);
            SetApplied(ship, index, current.Requested && current.BurnedAtUs < 0);
            return;
        }
        if (item.Data.Code == OverloadEvent)
        {
            var failure = !heat.CanOverload(entity) ? EveReason.UnsupportedMechanism
                : !module.Online ? EveReason.ModuleOffline
                : heat.Burned(entity) ? EveReason.ModuleBurnedOut
                : !context.Api<Defense.DefenseApi>(EveModules.Id(EveModule.Defense)).InSpace(ship)
                    ? EveReason.EntityNotInSpace : EveReason.None;
            ProjectionFacts.Command(definition, context, item, ship, EntityId.None, entity,
                failure == EveReason.None, failure);
            if (failure != EveReason.None) return;
            var row = thermal[index].Read(ship);
            thermal[index].Write(ship, row with { Requested = item.Data.Token != 0 });
            if (row.DueUs < 0) SetApplied(ship, index, item.Data.Token != 0);
            return;
        }
        var paid = thermal[index].Read(ship);
        if (paid.DueUs != context.TimeUs) return; // Cancelled paid cycle after lifecycle removal/burnout.
        if (paid.PaidHot) SampleDamage(ship, entity, index, paid, context);
        thermal[index].Write(ship, paid with { DueUs = -1, PaidHot = false });
        ChangeRate(ship, index, paid.PaidHot ? -1 : 0, context);
        // Keep the paid overload guard through same-instant armor delivery, while still reading
        // other live source modifiers. Burnout cleanup above has already removed an unavailable source.
        context.Schedule(new(context.TimeUs, EvePhases.Id(EvePhase.PreDecisionReload), entity.Index,
            context.Id, ThermalSelect, entity, 0, 0));
        context.Emit((int)EveEvent.HeatCycleCompleted, ship, EntityId.None, entity, paid.PaidHot ? 1 : 0);
    }

    private void ControlHeat(in DeferredCommand command, ModuleContext context)
    {
        var module = definition.ModuleOf(command.Data.Subject);
        if (module.ThermalMember < 0) return;
        var ship = definition.Ship(module.Ship);
        var index = module.ThermalMember;
        var member = definition.Body(ship.Index).Fitted!.Thermal!.Members[index];
        var row = thermal[index].Read(ship);
        Guard(ship, member.Item, 1, command.Data.Value != 0 && row.BurnedAtUs < 0);
        if (command.Data.Code != CancelHeat) return;
        thermal[index].Write(ship, row with { DueUs = -1, PaidHot = false });
        ChangeRate(ship, index, -1, context);
    }

    private void ChangeRate(EntityId ship, int index, int direction, ModuleContext context)
    {
        if (direction == 0) return;
        var input = definition.Body(ship.Index).Fitted!.Thermal!;
        var member = input.Members[index];
        var previous = racks[member.Rack].Read(ship);
        // Derive the sum in stable member order rather than subtracting floating-point rates.
        var rate = 0.0;
        for (var m = 0; m < input.Members.Length; m++)
            if (input.Members[m].Rack == member.Rack && thermal[m].Read(ship) is { DueUs: >= 0, PaidHot: true })
                rate += input.Members[m].Generation;
        if (rate == previous.Generation) return;
        racks[member.Rack].Write(ship, new(context.TimeUs, previous.At(context.TimeUs), rate, previous.Dissipation));
    }

    private void StartHeat(in DeferredCommand command, ModuleContext context)
    {
        var entity = command.Data.Subject;
        var module = definition.ModuleOf(entity);
        if (!heat.CanOverload(entity) || !module.Online || heat.Burned(entity)) return;
        var ship = definition.Ship(module.Ship);
        var row = thermal[module.ThermalMember].Read(ship);
        var end = command.Data.Token;
        thermal[module.ThermalMember].Write(ship, row with
            { DueUs = end, Ordinal = row.Ordinal + 1, PaidHot = row.Applied });
        ChangeRate(ship, module.ThermalMember, row.Applied ? 1 : 0, context);
        // Native thermal completion/burnout precedes paid armor delivery at the same instant.
        context.Schedule(new(end, EvePhases.Id(EvePhase.PreDecisionRepair), long.MinValue + entity.Index,
            context.Id, ThermalEnd, entity, 0, 0));
    }

    private void SampleDamage(EntityId ship, EntityId source, int index, ThermalRow cycle, ModuleContext context)
    {
        var input = definition.Body(ship.Index).Fitted!.Thermal!;
        var member = input.Members[index];
        var fraction = racks[member.Rack].Read(ship).At(context.TimeUs);
        var online = 0;
        // Pinned53ac ModuleThermal.Sample counts all racks; only recipients are rack-local.
        for (var m = 0; m < input.Members.Length; m++)
            if (input.Members[m].Online && thermal[m].Read(ship).BurnedAtUs < 0) online++;
        for (var m = 0; m < input.Members.Length; m++)
        {
            var target = input.Members[m];
            if (target.Rack != member.Rack || !target.Online || thermal[m].Read(ship).BurnedAtUs >= 0) continue;
            var attenuation = 1.0;
            for (var distance = Math.Abs(member.Slot - target.Slot); distance > 0; distance--)
                attenuation *= input.Racks[member.Rack].Attenuation;
            var probability = fraction * ((double)online / input.TotalSlots) * attenuation;
            var sample = member.Samples[m].Sample(cycle.Ordinal);
            context.Emit((int)EveEvent.ThermalRoll, ship, ship, source, sample, reason: m);
            context.Emit((int)EveEvent.ThermalChance, ship, ship, source, probability, reason: m);
            if (sample < probability)
                context.Send(context.Id, new(ship, ship, source, ThermalDamage, m, member.Damage));
        }
    }

    private void ApplyThermalDamage(in DeferredCommand command, ModuleContext context)
    {
        var ship = command.Data.Target;
        var index = (int)command.Data.Token;
        var row = thermal[index].Read(ship);
        var hp = Math.Max(0, row.Hitpoints - command.Data.Value);
        thermal[index].Write(ship, row with { Hitpoints = hp });
        context.Emit((int)EveEvent.ModuleHeatDamaged, ship, ship, command.Data.Subject,
            row.Hitpoints - hp, reason: index);
        if (hp != 0 || row.BurnedAtUs >= 0) return;
        var member = definition.Body(ship.Index).Fitted!.Thermal!.Members[index];
        thermal[index].Write(ship, row with { Hitpoints = 0, BurnedAtUs = context.TimeUs,
            DueUs = -1, Applied = false, PaidHot = false });
        SpaceCommands.AnchorBeforeChange(context, ship, ship);
        for (var stage = 0; stage < 3; stage++) Guard(ship, member.Item, stage, false);
        ChangeRate(ship, index, -1, context);
        context.Emit((int)EveEvent.ModuleBurnedOut, ship, ship, command.Data.Subject, 0, reason: index);
        for (var m = 0; m < definition.Modules.Length; m++)
            if (definition.Modules[m].Ship == definition.ShipOrdinal(ship)
                && definition.Modules[m].ThermalMember == index)
                context.Send(EveModules.Id(ReplayControls.Owner(definition.Modules[m].Kind)),
                    new(ship, ship, definition.Module(m), ReplayControls.Death, 0, 0));
    }
}
