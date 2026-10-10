using NEngine.Kernel.Attributes;
using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat.Damp;

public readonly record struct DampRow(bool Active, long ReadyAtUs, long RetryAtUs, long Activations,
    long StartedAtUs, long ExpiresAtUs, bool EffectActive);

internal sealed class DampCodec : IRowCodec<DampRow>
{
    public void Write(StateWriter writer, in DampRow row)
    {
        writer.Int32(row.Active ? 1 : 0);
        writer.Int64(row.ReadyAtUs);
        writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations);
        writer.Int64(row.StartedAtUs);
        writer.Int64(row.ExpiresAtUs);
        writer.Int32(row.EffectActive ? 1 : 0);
    }
}

/// <summary>Read-only live fitted sensors and sampled targeting duration; no acquisition is scheduled.</summary>
public sealed class DampApi
{
    private readonly CombatDefinition definition;
    private readonly ITableView<DampRow> rows;
    private readonly IAttributeView attributes;
    private readonly double[] durationCoefficients;

    internal DampApi(CombatDefinition definition, ITableView<DampRow> rows, IAttributeView attributes)
    {
        this.definition = definition;
        this.rows = rows;
        this.attributes = attributes;
        durationCoefficients = new double[definition.Ships.Length];
        for (var i = 0; i < durationCoefficients.Length; i++)
        {
            var signature = definition.Ships[1 - i].DampReceiver!.Signature;
            var inverse = DetMath.Log(signature + DetMath.Sqrt(signature * signature + 1));
            durationCoefficients[i] = 40000 / (inverse * inverse);
        }
    }

    public DampRow Read(EntityId module) => rows.Read(module);
    public double LockRange(EntityId ship) => attributes.Get(ship,
        definition.Ships[definition.ShipOrdinal(ship)].DampReceiver!.RangeSlot);
    public double ScanResolution(EntityId ship) => attributes.Get(ship,
        definition.Ships[definition.ShipOrdinal(ship)].DampReceiver!.ScanSlot);
    public double LockDurationSeconds(EntityId ship) =>
        durationCoefficients[definition.ShipOrdinal(ship)] / ScanResolution(ship);
}
