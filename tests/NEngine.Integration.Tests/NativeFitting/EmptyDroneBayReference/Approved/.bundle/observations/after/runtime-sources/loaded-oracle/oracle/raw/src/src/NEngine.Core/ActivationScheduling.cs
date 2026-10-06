namespace NEngine.Core;

public sealed record ActivationRetry(long FailedAtUs,long PaidReadyAtUs,long CycleSampleUs,long? RetryAtUs,string Reason)
{
    public string RuleVersion { get; init; }=ActivationScheduling.RuleVersion;
}
public static class ActivationScheduling
{
    public const string RuleVersion="separate-paid-cycle-and-retry-v1";
    public static long Due(AbilityState a)=>Math.Max(a.ReadyAtUs,a.Retry?.RetryAtUs??0);
    public static ActivationRetry Failed(AbilityState a,long now,long cycle,string reason){
        var result=new ActivationRetry(now,a.ReadyAtUs,cycle,a.Active?checked(now+cycle):null,reason);
        a.Retry=a.Active?result:null;return result;
    }
    public static void Reconcile(WorldState w){foreach(var ship in w.Ships)foreach(var a in ship.Abilities)if(!a.Active||!DroneSystem.InSpace(ship))a.Retry=null;}
    public static void Validate(WorldState w,ShipState ship,AbilityState a){
        if(a.Retry is not {} r)return;
        if(r.RuleVersion!=RuleVersion||!a.Active||!DroneSystem.InSpace(ship)||r.FailedAtUs<0||r.FailedAtUs>w.TimeUs||r.PaidReadyAtUs<0||r.PaidReadyAtUs!=a.ReadyAtUs||r.PaidReadyAtUs>r.FailedAtUs
            ||r.CycleSampleUs is <1000 or >3600_000_000L||r.RetryAtUs is null||r.RetryAtUs-r.FailedAtUs!=r.CycleSampleUs||r.RetryAtUs<=w.TimeUs||string.IsNullOrWhiteSpace(r.Reason)||r.Reason.Length>128)
            throw new EngineException("CHECKPOINT_ACTIVATION_RETRY","Invalid independent failure retry schedule.");
    }
}
