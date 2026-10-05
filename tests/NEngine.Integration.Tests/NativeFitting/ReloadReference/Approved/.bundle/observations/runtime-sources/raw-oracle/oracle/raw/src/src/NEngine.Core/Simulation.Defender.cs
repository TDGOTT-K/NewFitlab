using System.Globalization;

namespace NEngine.Core;

public sealed partial class Simulation
{
    private void ResolveDefenderProjectiles(Dictionary<string,List<DamageRequest>> projectileDamage,
        Dictionary<string,List<DamageRequest>> bombDamage)
    {
        foreach(var missile in World.Missiles.Where(m=>m.Defender is not null&&m.Status=="inFlight").OrderBy(m=>m.Id,StringComparer.Ordinal)){
            if(projectileDamage.Remove(missile.Id,out var hits)){
                foreach(var hit in hits)Emit(CombatEventKind.ProjectileDamaged,hit.SourceId,missile.Id,missile.Id,hit.Amount,cause:hit.CauseId);
                missile.Hitpoints=Math.Max(0,missile.Hitpoints-hits.Sum(h=>h.Amount));
                if(missile.Hitpoints==0){EndDefender(missile,"destroyed","AOE");continue;}
            }
            if(missile.ExpiresAtUs<=World.TimeUs){EndDefender(missile,"expired","FLIGHT_EXPIRED");continue;}
            var bomb=World.Bombs.Single(b=>b.Id==missile.TargetId);
            if(bomb.Status!="inFlight"){EndDefender(missile,"targetLost","BOMB_UNAVAILABLE");continue;}
            if(!missile.ReadyToImpact)continue;
            missile.Status="impacted";missile.ReadyToImpact=false;
            if(!bombDamage.TryGetValue(bomb.Id,out var requests))bombDamage[bomb.Id]=requests=[];
            requests.Add(new(missile.SourceId,bomb.Id,missile.Damage,missile.ActivationId,missile.DamageProfile));
        }
    }
    private void EndDefender(MissileState missile,string status,string reason)
    {
        missile.Status=status;missile.ReadyToImpact=false;
        Emit(CombatEventKind.DefenderEnded,missile.SourceId,missile.TargetId,missile.Id,reason:reason,cause:missile.ActivationId);
    }
    private bool AttributeDefenderDamage(BombDamageResult result)
    {
        var missiles=result.Contributions.Select(h=>World.Missiles.SingleOrDefault(m=>m.Defender is not null&&m.SourceId==h.SourceId
            &&m.ActivationId==h.CauseId&&m.TargetId==result.BombId&&m.Status=="impacted")).ToArray();
        if(missiles.All(m=>m is null))return false;
        var shares=LayeredDamageAllocation.Allocate(result.Layered??throw new EngineException("DEFENDER_BOMB_BODY","Native layered bomb receiver required."),
            result.Contributions.Select(h=>DamageVector.From(h.Amount,h.Profile!)).ToArray());
        for(var i=0;i<missiles.Length;i++)if(missiles[i] is {} missile){
            var outcome=new DefenderImpactResult(missile.Id,result.BombId,missile.Damage,shares[i].AppliedHitpoints,result.Before,result.After,LayeredDamageAllocation.RuleVersion);
            var ev=Emit(CombatEventKind.DefenderImpactResolved,missile.SourceId,result.BombId,missile.Id,outcome.AttributedAppliedHitpoints,
                reason:outcome.AttributionPolicy,cause:missile.ActivationId);
            Events[^1]=ev with{DefenderImpact=outcome};
        }
        return true;
    }
    private void RecordDefender(ShipState ship,AbilityState ability,AbilityCapabilities stats,long activationSequence,
        DefenderBombCandidate? target,AmmunitionSpend ammunition)
    {
        var (scan,projectile)=NativeDefender.Capture(World,ship,ability,stats,activationSequence,target,ammunition);
        var ev=Emit(CombatEventKind.DefenderScanned,ship.Id,entity:ability.Id,amount:ammunition.Consumed,
            reason:target is null?"EMPTY_SCAN":"BOMB_SELECTED",cause:activationSequence.ToString(CultureInfo.InvariantCulture));
        Events[^1]=ev with{DefenderScan=scan};
        if(projectile is null)return;
        World.Missiles.Add(projectile);
        Emit(CombatEventKind.DefenderLaunched,ship.Id,projectile.TargetId,projectile.Id,projectile.Damage,cause:projectile.ActivationId);
    }
}
