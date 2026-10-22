using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Defense;

internal readonly record struct DefenseCapacities(double Armor, double Hull);

internal sealed class DefenseCapacityCodec : IRowCodec<DefenseCapacities>
{
    public void Write(StateWriter writer, in DefenseCapacities row)
    { writer.Double(row.Armor); writer.Double(row.Hull); }
}

internal sealed partial class DefenseModule
{
    private TableWriter<DefenseCapacities>? capacities;

    private void InitializeCapacities(ModuleContext context)
    {
        for (var i = 0; i < definition.BodyCount; i++)
        {
            var body = definition.Body(i);
            if (body.Fitted?.DefenseCapacityChanges != true) continue;
            capacities ??= context.CreateTable(new DefenseCapacityCodec());
            capacities.Write(definition.BodyEntity(i), new(body.Armor.Capacity, body.Hull.Capacity));
        }
    }

    private void RefreshCapacities(EntityId ship, ModuleContext context)
    {
        if (definition.Body(ship.Index).Fitted?.DefenseCapacityChanges != true) return;
        var previous = capacities!.Read(ship);
        var current = new DefenseCapacities(api.Capacity(ship, RepairLayer.Armor),
            api.Capacity(ship, RepairLayer.Hull));
        if (previous == current) return;
        capacities.Write(ship, current);
        var row = rows.Read(ship);
        if (row.Hull == 0) return;
        // #726: native armor preserves absolute remaining HP (clamped); ordinary hull preserves damage.
        // N - (C - H) is the accepted CCP-source inference, not a native hull capture.
        var hull = previous.Hull == current.Hull ? row.Hull
            : Math.Max(0, current.Hull - (previous.Hull - row.Hull));
        rows.Write(ship, row with { Armor = Math.Min(row.Armor, current.Armor), Hull = hull });
        if (hull != 0) return;
        // Hull depletion freezes the shield's analytic curve at the same death boundary as ordinary damage.
        var curve = curves!.Read(ship);
        var shield = Recharge.At(curve.Capacity, curve.Seconds, row.ShieldAnchor, row.ShieldAnchorUs, context.TimeUs);
        rows.Write(ship, rows.Read(ship) with { ShieldAnchor = shield, ShieldAnchorUs = context.TimeUs });
        Destroy(ship, context);
    }
}
