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

    internal DefenseApi(CombatDefinition definition, ITableView<DefenseRow> rows)
    {
        this.definition = definition;
        this.rows = rows;
    }

    /// <summary>Frozen <c>DroneSystem.InSpace</c> for this slice: a ship is in space until its hull is gone.</summary>
    public bool InSpace(EntityId ship) => rows.Read(ship).Hull != 0;

    public LayerHitpoints Hitpoints(EntityId ship, long nowUs)
    {
        var row = rows.Read(ship);
        var recharge = definition.ShipOf(ship).ShieldRecharge;
        var shield = Recharge.At(recharge.Capacity, recharge.RechargeSeconds, row.ShieldAnchor, row.ShieldAnchorUs,
            nowUs);
        return new(shield, row.Armor, row.Hull);
    }

    public double Capacity(EntityId ship, RepairLayer layer) => definition.ShipOf(ship).Layer(layer).Capacity;

    /// <summary>One hit: amount before resistances, the weapon's damage profile, cause sequence.</summary>
    public static CommandData Damage(EntityId source, EntityId target, EntityId weapon, long cause, double amount,
        in DamageProfile profile)
    {
        var w = profile.Weights;
        return new(source, target, weapon, (int)DefenseCommand.Damage, cause, amount, w.Em, w.Explosive, w.Kinetic,
            w.Thermal);
    }

    /// <summary>Adds an already-clamped amount to one layer (the repairer computed it from this API).</summary>
    public static CommandData Repair(EntityId source, EntityId target, EntityId module, RepairLayer layer,
        double applied) => new(source, target, module, (int)DefenseCommand.Repair, (long)layer, applied);
}

/// <summary>
/// Owns ship layers. Cross-entity exemplar: weapons never touch hitpoints. They send Damage commands; this
/// module collects them in a kernel <see cref="BoundaryBuffer{T}"/> and resolves the whole boundary at once in
/// <see cref="EvePhase.DamageBatch"/>, grouped by target, against one pre-damage state (frozen Boundary.cs:385,
/// no attacker-first advantage). The buffer is boundary-scoped: the kernel checks it is drained when the
/// boundary closes and empties it on restore, so an aborted batch cannot leak hits into a restored run.
/// </summary>
public sealed class DefenseFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Defense);
    public ISimulationModule Create() => new DefenseModule(definition);
}

internal sealed partial class DefenseModule(CombatDefinition definition) : ISimulationModule
{
    private TableWriter<DefenseRow> rows = null!;
    private BoundaryBuffer<Hit> hits = null!;
    private DefenseApi api = null!;

    public void Initialize(ModuleContext context)
    {
        rows = context.CreateTable(new DefenseCodec());
        // At most one hit per weapon per boundary: every turret fires once per cycle.
        hits = context.CreateBoundaryBuffer<Hit>(definition.ModuleCount);
        for (var i = 0; i < definition.ShipCount; i++)
        {
            var ship = definition.Ship(i);
            var s = definition.ShipOf(ship);
            rows.Write(ship, new DefenseRow(s.Shield.Hitpoints, 0, s.Armor.Hitpoints, s.Hull.Hitpoints));
        }
        api = new DefenseApi(definition, context.ReadTable<DefenseRow>(context.Id, 0));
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
        if (hits.IsEmpty)
            context.Schedule(new(context.TimeUs, EvePhases.Id(EvePhase.DamageBatch), 0, context.Id, 0,
                EntityId.None, 0, 0));
        hits.Add(new Hit(data.Source, data.Target, data.Token, data.Value,
            new DamageVector(data.A, data.B, data.C, data.D), hits.Count));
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
            RepairLayer.Hull => row with { Hull = now.Hull + applied },
            _ => throw new System.ArgumentOutOfRangeException(nameof(layer)),
        });
    }
}
