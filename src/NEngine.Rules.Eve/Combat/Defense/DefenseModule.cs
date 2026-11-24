using System;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Drones;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Space;
using NEngine.Rules.Eve.Combat.Station;

namespace NEngine.Rules.Eve.Combat.Defense;

/// <summary>One ship's layers. Shield is an analytic recharge anchor; armor and hull are plain hitpoints.</summary>
public readonly record struct DefenseRow(double ShieldAnchor, long ShieldAnchorUs, double Armor, double Hull);

internal sealed class DefenseCodec : IRowCodec<DefenseRow>
{
    public void Write(StateWriter writer, in DefenseRow row)
    {
        writer.Double(row.ShieldAnchor);
        writer.Int64(row.ShieldAnchorUs);
        writer.Double(row.Armor);
        writer.Double(row.Hull);
    }
}

/// <summary>Read API. Damage and repair go through the separately bound DefenseCommands sender.</summary>
public sealed class DefenseApi
{
    private readonly CombatDefinition definition;
    private readonly ITableView<DefenseRow> rows;
    private readonly DamageBatchCounters work;
    internal DroneApi? Drones { get; set; }
    internal StationApi? Station { get; set; }
    internal WarpTravelApi? Warps { get; set; }
    internal FittedApi? Fitted { get; set; }
    internal ITableView<ResourceCurve>? Curves { get; set; }
    public double RechargeSeconds(EntityId ship) => Fitted?.Hull(ship, 479,
        definition.Body(ship.Index).ShieldRecharge.RechargeSeconds * 1000) / 1000
        ?? definition.Body(ship.Index).ShieldRecharge.RechargeSeconds;
    public DamageVector Resonances(EntityId ship, RepairLayer layer)
    {
        var body = definition.Body(ship.Index);
        var baseline = layer == RepairLayer.Shield ? body.Shield.Resonances
            : layer == RepairLayer.Armor ? body.Armor.Resonances : body.Hull.Resonances;
        if (Fitted is null) return baseline;
        var em = layer == RepairLayer.Shield ? 271 : layer == RepairLayer.Armor ? 267 : 113;
        var ex = layer == RepairLayer.Shield ? 272 : layer == RepairLayer.Armor ? 268 : 111;
        var ki = layer == RepairLayer.Shield ? 273 : layer == RepairLayer.Armor ? 269 : 109;
        var th = layer == RepairLayer.Shield ? 274 : layer == RepairLayer.Armor ? 270 : 110;
        return new(Fitted.Hull(ship, em, baseline.Em), Fitted.Hull(ship, ex, baseline.Explosive),
            Fitted.Hull(ship, ki, baseline.Kinetic), Fitted.Hull(ship, th, baseline.Thermal));
    }

    internal DefenseApi(CombatDefinition definition, ITableView<DefenseRow> rows, DamageBatchCounters work)
    {
        this.definition = definition;
        this.rows = rows;
        this.work = work;
    }

    public DamageBatchWork Work => work.Read();

    /// <summary>Frozen <c>DroneSystem.InSpace</c> for this slice: a ship is in space until its hull is gone.</summary>
    public bool InSpace(EntityId entity) => rows.Read(entity).Hull != 0
        && (Station is null || Station.InSpace(entity))
        && (!definition.IsShip(entity) || Warps is null || !Warps.InTransit(entity))
        && (!definition.IsDrone(entity) || Drones!.InSpace(entity));

    public LayerHitpoints Hitpoints(EntityId ship, long nowUs)
    {
        var row = rows.Read(ship);
        var baseline = definition.Body(ship.Index).ShieldRecharge;
        var recharge = Curves is null ? new ResourceCurve(baseline.Capacity, baseline.RechargeSeconds)
            : Curves.Read(ship);
        var shield = row.Hull == 0 ? row.ShieldAnchor
            : Recharge.At(recharge.Capacity, recharge.Seconds, row.ShieldAnchor, row.ShieldAnchorUs, nowUs);
        return new(shield, row.Armor, row.Hull);
    }

    public double Capacity(EntityId ship, RepairLayer layer)
    {
        var s = definition.Body(ship.Index);
        var baseline = layer switch
        {
            RepairLayer.Shield => s.Shield.Capacity,
            RepairLayer.Armor => s.Armor.Capacity,
            _ => s.Hull.Capacity,
        };
        return Fitted?.Hull(ship, layer == RepairLayer.Shield ? 263 : layer == RepairLayer.Armor ? 265 : 9,
            baseline) ?? baseline;
    }

}

/// <summary>
/// Owns ship layers. Cross-entity exemplar: weapons never touch hitpoints. They send Damage commands; this
/// module buffers them and resolves the whole boundary at once in <see cref="EvePhase.DamageBatch"/>,
/// grouped by target, against one pre-damage state (frozen Boundary.cs:385, no attacker-first advantage).
/// </summary>
public sealed class DefenseFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Defense);
    public ISimulationModule Create() => new DefenseModule(definition);
}

internal sealed partial class DefenseModule(CombatDefinition definition) : ISimulationModule
{
    private readonly struct Hit(EntityId source, EntityId target, long cause, double amount, DamageVector profile,
        int arrival)
    {
        public readonly EntityId Source = source;
        public readonly EntityId Target = target;
        public readonly long Cause = cause;
        public readonly double Amount = amount;
        public readonly DamageVector Profile = profile;
        public readonly int Arrival = arrival;
    }

    // Boundary scratch: filled during activation, drained in DamageBatch of the same boundary, so it is
    // always empty when the kernel captures or hashes state. Reserve weapons, missiles and authored pulse fan-out.
    private BoundaryBuffer<Hit> hits = null!;
    private readonly DamageBatchCounters work = new();
    private TargetThenArrival targetOrder = null!;
    private SourceThenCause sourceOrder = null!;
    private TableWriter<DefenseRow> rows = null!;
    private DefenseApi api = null!;
    private SpaceApi space = null!;
    private FittedApi fitted = null!;
    private TableWriter<ResourceCurve>? curves;

    public void Initialize(ModuleContext context)
    {
        var capacity = definition.Modules.Length + definition.MissileCapacity + definition.PulseHitCapacity;
        hits = context.CreateBoundaryBuffer<Hit>(Math.Max(1, capacity));
        rows = context.CreateTable(new DefenseCodec());
        for (var i = 0; i < definition.BodyCount; i++)
        {
            var s = definition.Body(i);
            rows.Write(definition.BodyEntity(i),
                new DefenseRow(s.Shield.Hitpoints, 0, s.Armor.Hitpoints, s.Hull.Hitpoints));
        }
        targetOrder = new TargetThenArrival(work);
        sourceOrder = new SourceThenCause(work);
        api = new DefenseApi(definition, rows.View, work);
        if (definition.LiveControls)
        {
            curves = context.CreateTable(new ResourceCurveCodec()); api.Curves = curves.View;
            for (var i = 0; i < definition.BodyCount; i++)
                curves.Write(definition.BodyEntity(i), new(definition.Body(i).ShieldRecharge.Capacity,
                    definition.Body(i).ShieldRecharge.RechargeSeconds));
            InitializeCapacities(context);
        }
        context.Publish(api);
    }

    public void Bind(ModuleContext context)
    {
        if (definition.ReplayProjection) space = context.Api<SpaceApi>(EveModules.Id(EveModule.Space));
        if (definition.ReplayProjection) fitted = context.Api<FittedApi>(EveModules.Id(EveModule.Fitted));
        if (definition.LiveControls) api.Fitted = fitted;
        if (definition.HasDrones) api.Drones = context.Api<DroneApi>(EveModules.Id(EveModule.Drones));
        if (definition.LiveControls) api.Warps = context.Api<WarpTravelApi>(EveModules.Id(EveModule.Space));
        if (definition.StationLifecycle) api.Station = context.Api<StationApi>(StationFactory.Module);
    }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        var data = command.Data;
        if (data.Code == LiveHullCommands.Refresh)
        {
            var current = new ResourceCurve(api.Capacity(data.Target, RepairLayer.Shield),
                api.RechargeSeconds(data.Target));
            if (curves!.Read(data.Target) != current)
            {
                var hp = api.Hitpoints(data.Target, context.TimeUs);
                rows.Write(data.Target, rows.Read(data.Target) with
                    { ShieldAnchor = Math.Min(hp.Shield, current.Capacity), ShieldAnchorUs = context.TimeUs });
                curves.Write(data.Target, current);
            }
            RefreshCapacities(data.Target, context);
            return;
        }
        switch ((DefenseCommand)data.Code)
        {
            case DefenseCommand.DestroyCarriedDrone:
                rows.Write(data.Target, new(0, context.TimeUs, 0, 0));
                Destruction.Notify(context, data.Target, definition, fitted);
                return;
            case DefenseCommand.RepairShield: Repair(data, RepairLayer.Shield, context); return;
            case DefenseCommand.RepairArmor: Repair(data, RepairLayer.Armor, context); return;
            case DefenseCommand.RepairHull: Repair(data, RepairLayer.Hull, context); return;
            case DefenseCommand.Damage: break;
            default: throw new KernelFaultException(KernelFault.Registration);
        }
        if (hits.Count == 0)
            context.Schedule(new(context.TimeUs, EvePhases.Id(EvePhase.DamageBatch), 0, context.Id, 0,
                EntityId.None, 0, 0));
        hits.Add(new Hit(data.Source, data.Target, data.Token, data.Value, DamageVector.Of(data), hits.Count));
    }

    public void Settle(ModuleContext context) { }

    private void Repair(in CommandData data, RepairLayer layer, ModuleContext context)
    {
        var hp = api.Hitpoints(data.Target, context.TimeUs);
        if (hp.Hull == 0) return; // Depletion is destruction, not a repairable zero-HP anchor.
        var current = layer switch
        {
            RepairLayer.Shield => hp.Shield,
            RepairLayer.Armor => hp.Armor,
            _ => hp.Hull,
        };
        var applied = Math.Min(data.Value, api.Capacity(data.Target, layer) - current);
        AddHitpoints(data.Target, layer, applied, context.TimeUs);
        var repaired = context.Emit((int)EveEvent.RepairApplied, data.Source, data.Target, data.Subject,
            applied, data.Token);
        ProjectionFacts.Beam(context, definition, repaired, data.Source, data.Target, data.Subject);
    }

    /// <summary>Frozen RepairSystem.Resolve write; the shield re-anchors only when its value changed.</summary>
    private void AddHitpoints(EntityId ship, RepairLayer layer, double applied, long nowUs)
    {
        if (applied == 0) return;
        var now = api.Hitpoints(ship, nowUs);
        var row = rows.Read(ship);
        rows.Write(ship, layer switch
        {
            RepairLayer.Shield => row with { ShieldAnchor = now.Shield + applied, ShieldAnchorUs = nowUs },
            RepairLayer.Armor => row with { Armor = now.Armor + applied },
            _ => row with { Hull = now.Hull + applied },
        });
    }
}
