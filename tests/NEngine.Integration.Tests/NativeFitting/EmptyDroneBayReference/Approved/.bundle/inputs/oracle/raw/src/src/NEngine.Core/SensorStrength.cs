using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record SensorStrengths(double Radar,double Ladar,double Magnetometric,double Gravimetric);
public static class SensorStrength
{
    public const string RuleVersion="sensor-strength-attributes-v1";
    public static readonly (EffectChannel Channel,int Attribute,string Name)[] Bindings=[
        (EffectChannel.RadarStrength,208,"radarStrength"),(EffectChannel.LadarStrength,209,"ladarStrength"),
        (EffectChannel.MagnetometricStrength,210,"magnetometricStrength"),(EffectChannel.GravimetricStrength,211,"gravimetricStrength")];
    public static string? Name(EffectChannel channel)=>Bindings.FirstOrDefault(b=>b.Channel==channel).Name;
    public static bool Manages(EffectChannel channel)=>Name(channel) is not null;
    public static double Value(SensorStrengths s,EffectChannel c)=>c switch{
        EffectChannel.RadarStrength=>s.Radar,EffectChannel.LadarStrength=>s.Ladar,
        EffectChannel.MagnetometricStrength=>s.Magnetometric,EffectChannel.GravimetricStrength=>s.Gravimetric,
        _=>throw new EngineException("SENSOR_STRENGTH_CHANNEL","Sensor strength channel required.")};
    public static SensorStrengths Read(Func<int,double> read)=>new(read(208),read(209),read(210),read(211));
    public static void Validate(SensorStrengths s){foreach(var b in Bindings)if(!double.IsFinite(Value(s,b.Channel))||Value(s,b.Channel) is <0 or >1e9)throw new EngineException("SENSOR_STRENGTH","Explicit nonnegative bounded sensor strengths required.");}
    public static string? Failure(ShipState target,EffectPayload payload)=>Manages(payload.Channel)&&target.SensorStrengths is null?"TARGET_SENSOR_STRENGTH_REQUIRED":null;
    public static void ValidateNative(ShipState ship,IReadOnlyDictionary<string,DogmaTrace> traces){
        if(ship.SensorStrengths is {} sensors)foreach(var b in Bindings)
            if(!traces.TryGetValue("ship/"+b.Attribute,out var t)||t.UnitId!=120||t.Value!=Value(sensors,b.Channel))throw new EngineException("NATIVE_SENSOR_BINDING","Sensor strength differs from retained native fitting.");
        if(ship.SensorBoostReceiver is {} receiver&&(!traces.TryGetValue("ship/2135",out var strength)||strength.UnitId!=108||strength.Value!=receiver.StrengthMultiplier
            ||!traces.TryGetValue("ship/872",out var allowed)||receiver.EwAllowed!=(allowed.Value==0)))throw new EngineException("NATIVE_SENSOR_BINDING","Sensor boost receiver differs from retained fitting.");
    }
    public static void Overlay(DogmaGraph graph,IReadOnlyList<EffectState> effects,Func<EffectState,double> strength){
        foreach(var e in effects.Where(e=>Manages(e.Channel))){var b=Bindings.Single(b=>b.Channel==e.Channel);var id="external."+e.Id+".sensor";
            DogmaRuntimeSource.AddPercent(graph,id,strength(e),"runtime_sensor_strength_percent");
            graph.Modifiers.Add(new(id,id,DogmaRuntimeSource.PercentAttribute,"ship",b.Attribute,6,e.StackingGroup is not null,0,e.StackingGroup??"default"));
        }
    }
}
