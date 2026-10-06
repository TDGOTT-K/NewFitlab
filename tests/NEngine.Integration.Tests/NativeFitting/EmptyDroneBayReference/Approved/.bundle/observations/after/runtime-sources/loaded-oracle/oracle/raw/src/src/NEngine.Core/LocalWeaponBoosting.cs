using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class LocalWeaponBoosting
{
    public const string RuleVersion="paid-local-weapon-computer-v1";
    public static void ValidatePayload(EffectPayload p){
        if(!p.LocalWeaponBoost)return;
        if(!EveWeaponComputer.Mappings(4559).Concat(EveWeaponComputer.Mappings(6135)).Any(m=>m.Channel==p.Channel)
            ||!double.IsFinite(p.Percent)||p.Percent is < -100 or >1000||p.Channel!=EffectChannel.MissileExplosionRadius&&p.Percent<0
            ||p.DurationMode!="paid_cycle"||p.Chance!=1||p.StackingGroup!="default"||p.MaintainRange||p.FalloffMeters is not null
            ||p.LocalSensorBoost||p.RemoteSensorBoost||p.SensorDampening||p.Propulsion is not null||p.Ecm is not null||p.WarpStrength is not null
            ||p.FighterSupportControl||p.FighterInterception||p.Emitter is not null||p.BubbleImmunity is not null||p.Scrambler is not null||p.ModuleBlock is not null)
            throw new EngineException("WEAPON_COMPUTER_PAYLOAD","Deterministic intrinsic paid weapon channels required.");
    }
    public static void ValidateHistory(WorldState world){
        foreach(var ship in world.Ships)foreach(var a in ship.Abilities.Where(a=>a.Effects.Any(p=>p.LocalWeaponBoost))){
            var groups=world.Effects.Where(e=>e.SourceId==ship.Id&&e.AbilityId==a.Id).GroupBy(e=>e.ActivationOrdinal).OrderBy(g=>g.Key).ToArray();
            if(groups.LongLength!=a.Activations||groups.Where((g,i)=>g.Key!=i+1).Any())throw new EngineException("WEAPON_COMPUTER_HISTORY","Every paid computer cycle requires its channel group.");
            foreach(var group in groups){var first=group.First();
                var template=ScriptSwitching.Template(world,ship,a,long.TryParse(first.CauseId,out var cause)?cause:0);
                if(group.Count()!=template.Effects.Count||!group.Select(e=>e.RuleId).Order(StringComparer.Ordinal).SequenceEqual(template.Effects.Select(p=>p.RuleId).Order(StringComparer.Ordinal))
                    ||group.Any(e=>e.TargetId!=ship.Id||e.StartedAtUs!=first.StartedAtUs||e.ExpiresAtUs!=first.ExpiresAtUs||e.CauseId!=first.CauseId||e.Status!=first.Status||e.EndedAtUs!=first.EndedAtUs||e.EndReason!=first.EndReason))
                    throw new EngineException("WEAPON_COMPUTER_HISTORY","Computer channels must share their paid lifecycle.");
            }
        }
    }
}
