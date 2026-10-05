namespace NEngine.Core;

public sealed record ActionConstraintView(string EffectId,string SourceId,string AbilityId,string Action,long ExpiresAtUs);

/// <summary>Source-aware action gates. MWD inhibition is independent of speed modifiers and warp strength.</summary>
public static class ActionConstraintSystem
{
    public static bool IsMwd(AbilityState a)=>FighterMwd.IsMwd(a)||a.Effects.Any(e=>e.Propulsion?.Kind=="microwarpdrive");
    private static bool IsMwdEffect(WorldState world,EffectState effect)=>effect.Propulsion?.Kind=="microwarpdrive"
        ||effect.Channel is EffectChannel.MaxSpeed or EffectChannel.SignatureRadius
            &&world.Ships.FirstOrDefault(s=>s.Id==effect.SourceId)?.Abilities.Any(a=>a.Id==effect.AbilityId&&FighterMwd.IsMwd(a))==true;
    public static bool Binary(EffectChannel channel)=>channel is EffectChannel.Ecm or EffectChannel.MwdInhibit or EffectChannel.RemoteRepairInhibit or EffectChannel.FighterJumpInhibit;
    public static bool RequiresMaintainedLock(EffectState effect)=>effect.MaintainRange&&
        (effect.FighterInterception||effect.FalloffMeters is not null||effect.Channel is EffectChannel.MwdInhibit or EffectChannel.RemoteRepairInhibit or EffectChannel.RemoteRepairReceived or EffectChannel.WarpScrambleStatus or EffectChannel.FighterJumpInhibit or EffectChannel.ModuleActivationBlock);
    public static bool StopsMwd(EffectState e,AbilityState a)=>e.Channel==EffectChannel.MwdInhibit||FighterMwd.IsMwd(a)&&WarpScrambler.Stops(e,6441);
    public static EffectState? MwdBlocker(WorldState w,ShipState s,AbilityState a)=>w.Effects.Where(e=>e.Status=="active"&&e.TargetId==s.Id&&StopsMwd(e,a)).OrderBy(e=>e.Id,StringComparer.Ordinal).FirstOrDefault();
    public static string? ActivationFailure(WorldState world,ShipState ship,AbilityState ability)
        =>ShipMicroJumpRuntime.ActivationFailure(world,ship,ability) is string shipJumpFailure?shipJumpFailure:NativeCloaking.ActionFailure(ship,world.TimeUs,NativeCloaking.NonOffensive(ability)?CloakedAction.NonOffensiveModule:CloakedAction.OffensiveModule) is string cloakFailure?cloakFailure:ModuleActivationBlocks.Failure(ship,ability) is string moduleFailure?moduleFailure:FighterJump.IsJump(ability)&&FighterJump.Blocker(world,ship.Id) is not null?"MICROJUMP_INHIBITED":IsMwd(ability)
            &&MwdBlocker(world,ship,ability) is not null?"MWD_INHIBITED":null;

    public static bool MaintainsLock(WorldState world,EffectState effect)
    {
        var source=world.Ships.Single(s=>s.Id==effect.SourceId);var target=world.Ships.Single(s=>s.Id==effect.TargetId);
        if(!SensorSystem.Visible(world,source.Team,target)||!source.Locks.TryGetValue(target.Id,out var ready)||ready>world.TimeUs)return false;
        var view=EffectSystem.QueryLocking(world,source.Id);
        return (view.EcmSources.Count==0||view.EcmSources.Contains(target.Id))&&(source.Position-target.Position).Length()<=view.LockRange;
    }
    public static void Reconcile(WorldState world)
    {
        foreach(var effect in world.Effects.Where(e=>e.Status=="active"&&RequiresMaintainedLock(e)))
            if(!MaintainsLock(world,effect))EffectSystem.End(effect,world.TimeUs,"SOURCE_LOCK_LOST");
        var blockers=world.Effects.Where(e=>e.Status=="active"&&(e.Channel==EffectChannel.MwdInhibit||WarpScrambler.Stops(e,6441)))
            .GroupBy(e=>e.TargetId).ToDictionary(g=>g.Key,g=>g.OrderBy(e=>e.Id,StringComparer.Ordinal).First());
        var moduleTargets=world.Effects.Where(e=>e.Status=="active"&&ModuleActivationBlocks.Block(e) is not null).Select(e=>e.TargetId).ToHashSet(StringComparer.Ordinal);
        if(blockers.Count==0&&moduleTargets.Count==0)return;
        var moduleStates=world.Ships.Where(s=>moduleTargets.Contains(s.Id)).ToDictionary(s=>s.Id,s=>ModuleActivationBlocks.Query(world,s));
        foreach(var propulsion in world.Effects.Where(e=>e.Status=="active"&&IsMwdEffect(world,e)))
        {
            var owner=world.Ships.Single(s=>s.Id==propulsion.SourceId);var paidAbility=owner.Abilities.Single(a=>a.Id==propulsion.AbilityId);
            var blocker=MwdBlocker(world,owner,paidAbility);
            if(blocker is null&&moduleStates.TryGetValue(owner.Id,out var states)&&states.TryGetValue(paidAbility.Id,out var state)&&state.Count>0)blocker=ModuleActivationBlocks.Cause(world,owner,paidAbility);
            if(blocker is null)continue;
            foreach(var paidEffect in world.Effects.Where(e=>e.Status=="active"&&e.SourceId==propulsion.SourceId&&e.AbilityId==propulsion.AbilityId&&e.CauseId==propulsion.CauseId)){
                EffectSystem.End(paidEffect,world.TimeUs,"PROPULSION_INHIBITED");paidEffect.EndCauseEffectId=blocker.Id;
            }
            var ability=world.Ships.Single(s=>s.Id==propulsion.SourceId).Abilities.Single(a=>a.Id==propulsion.AbilityId);
            var source=world.Ships.Single(s=>s.Id==propulsion.SourceId);FighterMwd.Stop(world,source,ability,propulsion,blocker);
            ability.Active=false;
            // Interrupted cycles do not impose an additional synthetic cooldown. A new command is required after release.
            if(!FighterMwd.IsMwd(ability))ability.ReadyAtUs=world.TimeUs;
        }
    }
    public static void Validate(WorldState world)
    {
        foreach(var effect in world.Effects)
        {
            if(effect.Status=="active"&&IsMwdEffect(world,effect)){
                var source=world.Ships.Single(s=>s.Id==effect.SourceId);
                if(ModuleActivationBlocks.Query(world,source).TryGetValue(effect.AbilityId,out var blocked)&&blocked.Count>0)
                    throw new EngineException("EFFECT_STATE","A module-blocked MWD cycle cannot remain active.");
            }
            if(effect.Status=="active"&&IsMwdEffect(world,effect)&&MwdBlocker(world,world.Ships.Single(s=>s.Id==effect.SourceId),world.Ships.Single(s=>s.Id==effect.SourceId).Abilities.Single(a=>a.Id==effect.AbilityId)) is not null)
                throw new EngineException("EFFECT_STATE","An inhibited MWD cycle cannot remain active.");
            if(effect.Status=="active"&&RequiresMaintainedLock(effect)&&!MaintainsLock(world,effect))
                throw new EngineException("EFFECT_STATE","Maintained constraint lost its source lock.");
            if(effect.EndReason=="SOURCE_LOCK_LOST"&&!RequiresMaintainedLock(effect))
                throw new EngineException("EFFECT_STATE","Unexpected maintained-lock ending.");
            if(SensorBoosting.ValidateEnding(world,effect))continue;
            if(effect.EndReason!="PROPULSION_INHIBITED"){
                if(effect.EndCauseEffectId is not null)throw new EngineException("EFFECT_STATE","Unexpected effect-end cause.");continue;
            }
            var blocker=world.Effects.FirstOrDefault(e=>e.Id==effect.EndCauseEffectId);
            var ability=world.Ships.Single(s=>s.Id==effect.SourceId).Abilities.Single(a=>a.Id==effect.AbilityId);
            if(effect.Status!="ended"||!IsMwd(ability)||effect.EndedAtUs>=effect.ExpiresAtUs
                ||blocker is null||!StopsMwd(blocker,ability)&&!ModuleActivationBlocks.HistoricalCause(world,world.Ships.Single(s=>s.Id==effect.SourceId),ability,blocker)||blocker.TargetId!=effect.TargetId||blocker.StartedAtUs>effect.EndedAtUs
                ||blocker.StartEventSequence>=effect.EndEventSequence||blocker.EndEventSequence is long end&&end<=effect.EndEventSequence)
                throw new EngineException("EFFECT_STATE","Interrupted propulsion lacks a valid inhibiting source in effect history.");
        }
    }
}
