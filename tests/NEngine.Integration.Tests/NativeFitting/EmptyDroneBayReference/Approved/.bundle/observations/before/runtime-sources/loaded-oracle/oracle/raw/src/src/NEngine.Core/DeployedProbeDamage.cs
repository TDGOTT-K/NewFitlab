namespace NEngine.Core;

public sealed record DeployedProbeDamageOrigin(string Kind,string SourceId,string AbilityId,long ActivationSequence,string? BombId);
public sealed record DeployedProbeDamagePacket(DeployedProbeDamageOrigin Origin,DamageVector Incoming);
public sealed record DeployedProbeDamageResult(string ProbeId,long TimeUs,long EventSequence,Vec3 Position,
    IReadOnlyList<DeployedProbeDamagePacket> Packets,LayeredDamageResult Damage);
public sealed record DeployedProbeDamageAttribution(string Policy,string ProbeId,long DamageEventSequence,
    DeployedProbeDamageOrigin Origin,DamageVector Incoming,double AppliedHitpoints);

public sealed partial class Simulation
{
    private DeployedProbeDamageResult ResolveDeployedProbeDamage(string id,Vec3 position,LayeredDefense defense,IReadOnlyList<DeployedProbeDamagePacket> packets){
        var incoming=packets.Aggregate(DamageVector.Zero,(sum,p)=>sum+p.Incoming);
        var damage=LayeredDamage.Apply(defense,incoming) with{Contributions=packets.Select(p=>new TypedDamageContribution(p.Origin.SourceId,p.Origin.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture),p.Incoming)).ToList()};
        return new(id,World.TimeUs,World.EventSequence+1,position,packets.ToArray(),damage);
    }
    private void EmitDeployedProbeDamage(DeployedProbeDamageResult result,string policy,bool stasis,Func<CombatEvent,CombatEvent> attachBody){
        var ev=Emit(stasis?CombatEventKind.StasisProbeDamaged:CombatEventKind.InterdictionProbeDamaged,entity:result.ProbeId,amount:result.Damage.AppliedHitpoints,reason:policy);
        ev=stasis?ev with{StasisProbeDamage=Wire.Clone(result)}:ev with{WarpProbeDamage=Wire.Clone(result)};Events[^1]=attachBody(ev);
        foreach(var share in LayeredDamageAllocation.Allocate(result.Damage,result.Packets.Select(p=>p.Incoming).ToArray())){
            var packet=result.Packets[share.PacketIndex];var attribution=new DeployedProbeDamageAttribution(LayeredDamageAllocation.RuleVersion,result.ProbeId,result.EventSequence,packet.Origin,packet.Incoming,share.AppliedHitpoints);
            var credited=Emit(stasis?CombatEventKind.StasisProbeDamageAttributed:CombatEventKind.InterdictionProbeDamageAttributed,packet.Origin.SourceId,entity:result.ProbeId,amount:share.AppliedHitpoints,
                cause:packet.Origin.ActivationSequence.ToString(System.Globalization.CultureInfo.InvariantCulture),reason:LayeredDamageAllocation.RuleVersion);
            Events[^1]=stasis?credited with{StasisProbeDamageAttribution=attribution}:credited with{WarpProbeDamageAttribution=attribution};
        }
    }
    private void DamageStasisProbes(IReadOnlyDictionary<string,List<DeployedProbeDamagePacket>> requests){
        for(var index=0;index<World.StasisProbes.Count;index++){
            var probe=World.StasisProbes[index];
            if(!StasisProbes.AliveAt(probe,World.TimeUs,World.EventSequence+1)||World.StasisProbeLaunchers[probe.OwnerId].Policy!=StasisProbes.PhysicalPolicy||!requests.TryGetValue(probe.Id,out var packets))continue;
            var result=ResolveDeployedProbeDamage(probe.Id,probe.Position,probe.Defense,packets);probe=probe with{Defense=result.Damage.Defense};World.StasisProbes[index]=probe;
            EmitDeployedProbeDamage(result,StasisProbes.PhysicalPolicy,true,ev=>ev with{StasisProbe=Wire.Clone(probe)});
            if(result.Damage.Defense.Destroyed){
                probe=probe with{DestroyedAtUs=World.TimeUs,DestroyedSequence=World.EventSequence+1};World.StasisProbes[index]=probe;
                var ended=Emit(CombatEventKind.StasisProbeDestroyed,entity:probe.Id,cause:result.EventSequence.ToString(System.Globalization.CultureInfo.InvariantCulture),reason:StasisProbes.PhysicalPolicy);Events[^1]=ended with{StasisProbe=Wire.Clone(probe)};
            }
        }
    }
}
