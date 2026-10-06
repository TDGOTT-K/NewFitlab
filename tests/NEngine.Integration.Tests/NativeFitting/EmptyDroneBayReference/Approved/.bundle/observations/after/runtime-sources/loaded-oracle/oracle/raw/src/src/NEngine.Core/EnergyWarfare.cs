using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record EnergyWarfareApplication(double Multiplier,double AfterResistance,double Resisted,
    double ConditionRejected,double ResourceLimited,AttributeTrace Trace,DogmaTrace? NativeTrace,IReadOnlyList<string> EffectIds,
    string RuleVersion=EnergySystem.RuleVersion)
{
    public double RangeRejected { get; init; }
}

public static class EnergyWarfare
{
    public static void Validate(double multiplier)
    {
        if(!double.IsFinite(multiplier)||multiplier<0||multiplier>1)
            throw new EngineException("ENERGY_WARFARE_VALUE","Capacitor warfare received multiplier must be in [0,1]; 1 is full application, 0 is blocked.");
    }
    public static void ValidateNative(ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces)
    {
        if(!traces.TryGetValue("ship/2045",out var trace)||trace.UnitId!=108||trace.Value!=ship.EnergyWarfareMultiplier)
            throw new EngineException("NATIVE_ENERGY_WARFARE_BINDING","Capacitor warfare receiver differs from retained official graph.");
        Validate(trace.Value);
    }
    public static void Overlay(DogmaGraph graph,IReadOnlyList<EffectState> effects)
    {
        foreach(var effect in effects.Where(e=>e.Channel==EffectChannel.EnergyWarfareReceived)){
            var id="external."+effect.Id+".energyWarfare";
            DogmaRuntimeSource.AddPercent(graph,id,effect.Percent,"synthetic_energy_warfare_received_percent");
            graph.Modifiers.Add(new(id,id,DogmaRuntimeSource.PercentAttribute,"ship",2045,6,effect.StackingGroup is not null,0,effect.StackingGroup??"default"));
        }
    }
}
