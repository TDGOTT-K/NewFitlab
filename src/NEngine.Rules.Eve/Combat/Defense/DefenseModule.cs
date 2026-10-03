using System;
using NEngine.Kernel.Runtime;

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

public enum DefenseCommand { Damage = 1, Repair = 2 }

/// <summary>Read API. Damage and repair go through commands built by the static helpers below.</summary>
public sealed class DefenseApi
{
    private readonly CombatDefinition definition;
    private readonly ITableView<DefenseRow> rows;
    private readonly DamageBatchCounters work;

    internal DefenseApi(CombatDefinition definition, ITableView<DefenseRow> rows, DamageBatchCounters work)
    {
        this.definition = definition;
        this.rows = rows;
        this.work = work;
    }

    public DamageBatchWork Work => work.Read();

    /// <summary>Frozen <c>DroneSystem.InSpace</c> for this slice: a ship is in space until its hull is gone.</summary>
    public bool InSpace(EntityId ship) => rows.Read(ship).Hull != 0;

    public LayerHitpoints Hitpoints(EntityId ship, long nowUs)
    {
        var row = rows.Read(ship);
        var recharge = definition.Ships[ship.Index].ShieldRecharge;
        var shield = Recharge.At(recharge.Capacity, recharge.RechargeSeconds, row.ShieldAnchor, row.ShieldAnchorUs,
            nowUs);
        return new(shield, row.Armor, row.Hull);
    }

    public double Capacity(EntityId ship, RepairLayer layer)
    {
        var s = definition.Ships[ship.Index];
        return layer switch
        {
            RepairLayer.Shield => s.Shield.Capacity,
            RepairLayer.Armor => s.Armor.Capacity,
            _ => s.Hull.Capacity,
        };
    }

    /// <summary>One hit: amount before resistances, the attacker's normalized damage profile, cause sequence.</summary>
    public static CommandData Damage(EntityId source, EntityId target, EntityId weapon, long cause, double amount,
        in DamageVector profile) =>
        profile.ToCommand(source, target, weapon, (int)DefenseCommand.Damage, cause, amount);

    /// <summary>Adds an already-clamped amount to one layer (the repairer computed it from this API).</summary>
    public static CommandData Repair(EntityId source, EntityId target, EntityId module, RepairLayer layer,
        double applied) => new(source, target, module, (int)DefenseCommand.Repair, (long)layer, applied);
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

internal sealed partial class DefenseModule(CombatDefinition definition) : ISimulationModule, IBoundaryScratch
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
    // always empty when the kernel captures or hashes state. One hit per weapon per boundary at most.
    private readonly Hit[] hits = new Hit[Math.Max(1, definition.Modules.Length)];
    private readonly DamageBatchCounters work = new();
    private TargetThenArrival targetOrder = null!;
    private SourceThenCause sourceOrder = null!;
    private int hitCount;
    private TableWriter<DefenseRow> rows = null!;
    private DefenseApi api = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new DefenseCodec());
        for (var i = 0; i < definition.Ships.Length; i++)
        {
            var s = definition.Ships[i];
            rows.Write(definition.Ship(i), new DefenseRow(s.Shield.Hitpoints, 0, s.Armor.Hitpoints, s.Hull.Hitpoints));
        }
        targetOrder = new TargetThenArrival(work);
        sourceOrder = new SourceThenCause(work);
        api = new DefenseApi(definition, context.ReadTable<DefenseRow>(context.Id, 0), work);
        context.Publish(api);
    }

    public void Bind(ModuleContext context) { }

    public void Apply(in DeferredCommand command, ModuleContext context)
    {
        var data = command.Data;
        if ((DefenseCommand)data.Code == DefenseCommand.Repair)
        {
            AddHitpoints(data.Target, (RepairLayer)data.Token, data.Value, context.TimeUs);
            return;
        }
        if (hitCount == 0)
            context.Schedule(new(context.TimeUs, EvePhases.Id(EvePhase.DamageBatch), 0, context.Id, 0,
                EntityId.None, 0, 0));
        hits[hitCount] = new Hit(data.Source, data.Target, data.Token, data.Value, DamageVector.Of(data), hitCount);
        hitCount++;
    }

    public void Settle(ModuleContext context) { }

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

    // Hits are values, so resetting the valid prefix releases the entire workspace without clearing capacity.
    public void ResetBoundaryScratch() => hitCount = 0;
}
