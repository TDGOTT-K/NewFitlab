using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Rules.Eve.Combat.Ecm;

/// <summary>Paid cycle and actual last draw/effect; snapshots need no unbounded attempt history.</summary>
public readonly record struct EcmRow(bool Active, long ReadyAtUs, long RetryAtUs, long Activations,
    long AttemptAtUs, double Chance, double Sample, bool Applied, double JamStrength, double SensorStrength,
    double RangeMultiplier, long ExpiresAtUs, bool EffectActive);

internal sealed class EcmCodec : IRowCodec<EcmRow>
{
    public void Write(StateWriter writer, in EcmRow row)
    {
        writer.Int32(row.Active ? 1 : 0);
        writer.Int64(row.ReadyAtUs);
        writer.Int64(row.RetryAtUs);
        writer.Int64(row.Activations);
        writer.Int64(row.AttemptAtUs);
        writer.Double(row.Chance);
        writer.Double(row.Sample);
        writer.Int32(row.Applied ? 1 : 0);
        writer.Double(row.JamStrength);
        writer.Double(row.SensorStrength);
        writer.Double(row.RangeMultiplier);
        writer.Int64(row.ExpiresAtUs);
        writer.Int32(row.EffectActive ? 1 : 0);
    }
}

public sealed class EcmApi(CombatDefinition definition, ITableView<EcmRow> rows)
{
    private FittedApi? fitted;
    internal void Bind(FittedApi api) => fitted = api;
    public EcmRow Read(EntityId module) => rows.Read(module);

    public int Sources(EntityId target)
    {
        for (var i = 0; i < definition.Modules.Length; i++)
        {
            var fittedTarget = fitted?.Resolve(definition.Module(i)).Target ?? definition.Modules[i].Target;
            if (definition.Modules[i].Kind == ModuleKind.Ecm
                && fittedTarget >= 0 && definition.Ship(fittedTarget) == target
                && rows.Read(definition.Module(i)).EffectActive)
                return 1;
        }
        return 0;
    }

    public bool Allows(EntityId source, EntityId target)
    {
        for (var i = 0; i < definition.Modules.Length; i++)
        {
            var fittedTarget = fitted?.Resolve(definition.Module(i)).Target ?? definition.Modules[i].Target;
            if (definition.Modules[i].Kind == ModuleKind.Ecm
                && fittedTarget >= 0 && definition.Ship(fittedTarget) == source
                && rows.Read(definition.Module(i)).EffectActive)
                return definition.Ship(definition.Modules[i].Ship) == target;
        }
        return true;
    }
}
