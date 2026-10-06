namespace NEngine.Core;

public sealed partial class Simulation
{
    private bool DamageWarpProbes(IReadOnlyDictionary<string,List<DeployedProbeDamagePacket>> requests){
        var fieldEnded=false;
        for(var index=0;index<World.WarpProbes.Count;index++){
            var probe=World.WarpProbes[index];
            if(!WarpProbes.AliveAt(probe,World.TimeUs,World.EventSequence+1)||World.WarpProbeLaunchers[probe.OwnerId].Policy!=WarpProbes.DestructiblePolicy||!requests.TryGetValue(probe.Id,out var packets))continue;
            var result=ResolveDeployedProbeDamage(probe.Id,probe.Position,probe.Defense,packets);var damage=result.Damage;
            probe=probe with{Defense=damage.Defense};World.WarpProbes[index]=probe;
            EmitDeployedProbeDamage(result,WarpProbes.DestructiblePolicy,false,ev=>ev with{WarpProbe=Wire.Clone(probe)});
            if(damage.Defense.Destroyed){
                probe=probe with{DestroyedAtUs=World.TimeUs,DestroyedSequence=World.EventSequence+1};World.WarpProbes[index]=probe;
                var ended=Emit(CombatEventKind.InterdictionProbeDestroyed,entity:probe.Id,cause:result.EventSequence.ToString(System.Globalization.CultureInfo.InvariantCulture),reason:WarpProbes.DestructiblePolicy);
                Events[^1]=ended with{WarpProbe=Wire.Clone(probe)};fieldEnded=true;
            }
        }
        return fieldEnded;
    }
}
