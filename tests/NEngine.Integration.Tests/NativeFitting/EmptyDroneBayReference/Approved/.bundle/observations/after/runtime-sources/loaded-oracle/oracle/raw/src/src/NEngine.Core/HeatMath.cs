namespace NEngine.Core;

public sealed record HeatAnchor(long TimeUs,double Fraction,bool Heating,double GenerationRate,double DissipationRate)
{
    public string RuleVersion { get; init; }=HeatMath.RuleVersion;
    public double At(long timeUs){HeatMath.Validate(this);if(timeUs<TimeUs)throw new EngineException("HEAT_TIME","Cannot query before heat anchor.");var seconds=(timeUs-TimeUs)/1e6;
        return Heating?Fraction+(1-Fraction)*HeatMath.OneMinusExpNegative(seconds*GenerationRate):Fraction*Math.Exp(-seconds*DissipationRate);}
}
public static class HeatMath
{
    public const string RuleVersion="community-exponential-rack-heat-v1";
    internal static double OneMinusExpNegative(double x)=>x<1e-5?x*(1-x*(.5-x*(1.0/6-x/24))):1-Math.Exp(-x);
    public static void Validate(HeatAnchor a){if(a.RuleVersion!=RuleVersion||a.TimeUs<0||!double.IsFinite(a.Fraction)||a.Fraction is <0 or >1||!double.IsFinite(a.GenerationRate)||a.GenerationRate is <0 or >1000||!double.IsFinite(a.DissipationRate)||a.DissipationRate is <0 or >1000)throw new EngineException("HEAT_ANCHOR","Finite bounded fraction/rates and current rule required.");}
    public static HeatAnchor Change(HeatAnchor a,long timeUs,bool heating,double rate,double dissipation){
        var next=new HeatAnchor(timeUs,a.At(timeUs),heating,rate,dissipation);Validate(next);
        return a.Heating==heating&&a.GenerationRate==rate&&a.DissipationRate==dissipation?a:next;
    }
    public static double DamageChance(double fraction,int onlineRackModules,int totalSlots,double attenuation,int rackSlots,int sourceSlot,int targetSlot){
        if(!double.IsFinite(fraction)||fraction is <0 or >1||!double.IsFinite(attenuation)||attenuation is <0 or >1||onlineRackModules<0||totalSlots is <1 or >128||onlineRackModules>totalSlots||rackSlots is <1 or >32||rackSlots>totalSlots||sourceSlot<0||sourceSlot>=rackSlots||targetSlot<0||targetSlot>=rackSlots)throw new EngineException("HEAT_CHANCE","Invalid rack geometry, occupancy or heat fraction.");
        return fraction*((double)onlineRackModules/totalSlots)*Math.Pow(attenuation,Math.Abs(sourceSlot-targetSlot));
    }
}
