namespace NEngine.Core;

public sealed partial class Simulation
{
    private void ResolveBurstJammers(IEnumerable<BurstJammerRequest> requests){
        foreach(var request in requests){
            var target=World.Ships.Single(s=>s.Id==request.TargetId);
            var locks=target.Locks.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new BrokenLock(p.Key,p.Value,
                target.LockProgress.GetValueOrDefault(p.Key),target.CompletedLocks.Contains(p.Key),target.LockTimings.GetValueOrDefault(p.Key))).ToArray();
            var result=new BurstJammerAttempt(World.EventSequence+1,request,locks);
            var cause=request.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var ev=Emit(CombatEventKind.BurstJammerResolved,request.SourceId,request.TargetId,request.AbilityId,result.ClearedTargets.Count,request.Rejection,cause);
            Events[^1]=ev with{BurstJammer=result};World.BurstJammerAttempts.Add(result);
            foreach(var id in result.ClearedTargets)ReleaseLock(target,id,"BURST_JAMMER",cause);
        }
    }
}
