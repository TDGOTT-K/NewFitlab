using System.Collections.ObjectModel;

namespace NEngine.Core;

public sealed record ScriptFighterRearmStock(string AbilityId,int CapacityCharges,int LoadedCharges,int AvailableStockCharges,long TimePerChargeUs);
public sealed record ScriptFighterServiceProgress(ScriptValueState State,string? ReasonCode,string? Status,string? Id,
    long? StartedAtUs,long? DueAtUs,long? RemainingUs,IReadOnlyDictionary<string,int> ReservedCharges,
    int? InitiallyScheduledShieldMembers,int? ReplacementMembers);
public sealed record ScriptFighterService(ScriptSupport Support,string? ReasonCode,string? RuleVersion,
    long? BaseDurationUs,long? PerLivingMemberDurationUs,bool? RestoreShields,long? ReplacementTimePerMemberUs,
    IReadOnlyList<ScriptFighterRearmStock> Rearm,IReadOnlyList<string> AvailableReplacementMemberIds,ScriptFighterServiceProgress Progress);

/// <summary>Projection of own-team runtime inventory and pending service, never a readiness predictor.</summary>
public static class ScriptFighterServices
{
    static ScriptFighterServiceProgress Empty(ScriptValueState state,string? reason,string? status=null)=>new(state,reason,status,null,null,null,null,
        new ReadOnlyDictionary<string,int>(new Dictionary<string,int>()),null,null);
    public static ScriptFighterService Missing(ScriptSupport support,string reason)=>new(support,reason,null,null,null,null,null,[],[],
        Empty(support==ScriptSupport.unknown?ScriptValueState.unknown:ScriptValueState.notApplicable,reason));
    public static ScriptFighterService Describe(ShipState ship){
        if(ship.Fighter is not {} fighter)return Missing(ScriptSupport.unsupported,"NOT_FIGHTER_SQUADRON");
        if(fighter.Settings.Service is not {} settings)return Missing(ScriptSupport.unsupported,"FIGHTER_SERVICE_UNSUPPORTED");
        var progress=ship.Capabilities is null?Empty(ScriptValueState.unknown,"NOT_PROJECTED"):
            ship.Capabilities.FighterService is {} pending?new ScriptFighterServiceProgress(ScriptValueState.known,null,"pending",pending.Id,
                pending.StartedAtUs,pending.DueAtUs,pending.RemainingUs,new ReadOnlyDictionary<string,int>(new Dictionary<string,int>(pending.ReservedCharges)),pending.ShieldMembers,pending.ReplacementMembers):
                Empty(ScriptValueState.known,null,"idle");
        return new(ScriptSupport.supported,null,FighterServiceSystem.RuleVersion,settings.BaseDurationUs,settings.PerLivingMemberDurationUs,
            settings.RestoreShields,settings.ReplacementTimePerMemberUs,
            settings.Rearm.OrderBy(p=>p.Key,StringComparer.Ordinal).Select(p=>new ScriptFighterRearmStock(p.Key,p.Value.Capacity,
                ship.Abilities.Single(a=>a.Id==p.Key).Ammo,fighter.ServiceStock[p.Key],p.Value.TimePerChargeUs)).ToArray(),
            fighter.ReserveMemberIds.ToArray(),progress);
    }
}
