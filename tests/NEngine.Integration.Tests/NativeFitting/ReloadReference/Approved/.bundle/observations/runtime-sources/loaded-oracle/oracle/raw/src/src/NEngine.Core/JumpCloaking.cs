namespace NEngine.Core;

/// <summary>Protection granted by a completed stargate/wormhole transit, not by a fitted module.</summary>
public sealed record JumpCloakingState(string TransitId,string Origin,long StartedAtUs,long ExpiresAtUs)
{
    public string RuleVersion { get; init; }=JumpCloaking.RuleVersion;
    public long? EndedAtUs { get; init; }
    public string? EndReason { get; init; }
}
public enum JumpCloakingAction { Observe, Move, Warp, ActivateModuleCloak, ExternalDamage, ExternalDisplacement, ExternalDecloak }
public sealed record JumpCloakingTransition(JumpCloakingState State,bool Changed,string? Rejection);

/// <summary>
/// Pure transition kernel. The world must supply a verified completed transit and dispatch actions;
/// this kernel does not itself hide entities, suppress damage, move ships, or schedule arrivals.
/// </summary>
public static class JumpCloaking
{
    public const string RuleVersion="jump-cloak-lifecycle-experiment-v1";
    public const long DurationUs=60_000_000;
    public static JumpCloakingState Begin(string transitId,string origin,long completedAtUs){
        if(completedAtUs<0||completedAtUs>long.MaxValue-DurationUs)
            throw new EngineException("JUMP_CLOAK_TIME","Completed transit requires a representable protection interval.");
        var state=new JumpCloakingState(transitId,origin,completedAtUs,completedAtUs+DurationUs);
        Validate(state,completedAtUs);return state;
    }
    public static void Validate(JumpCloakingState state,long now){
        if(state is null||state.RuleVersion!=RuleVersion||string.IsNullOrWhiteSpace(state.TransitId)||state.TransitId.Length>256
            ||state.Origin is not("stargate" or "wormhole")||now<0||state.StartedAtUs<0||state.StartedAtUs>now
            ||state.StartedAtUs>long.MaxValue-DurationUs||state.ExpiresAtUs!=state.StartedAtUs+DurationUs
            ||(state.EndedAtUs is null)!=(state.EndReason is null)
            ||state.EndedAtUs is long end&&(end<state.StartedAtUs||end>now||end>state.ExpiresAtUs
                ||state.EndReason is not("expired" or "move" or "warp")
                ||state.EndReason=="expired"&&end!=state.ExpiresAtUs
                ||state.EndReason!="expired"&&end>=state.ExpiresAtUs))
            throw new EngineException("JUMP_CLOAK_STATE","Transit origin, protection interval and termination must agree.");
    }
    // Queries use the absolute deadline even when an expiry event has not yet been materialized.
    public static bool Protected(JumpCloakingState state,long now){Validate(state,now);return state.EndedAtUs is null&&now<state.ExpiresAtUs;}
    public static JumpCloakingTransition Advance(JumpCloakingState state,long now){
        Validate(state,now);
        return state.EndedAtUs is null&&now>=state.ExpiresAtUs
            ?new(state with{EndedAtUs=state.ExpiresAtUs,EndReason="expired"},true,null):new(state,false,null);
    }
    public static JumpCloakingTransition Apply(JumpCloakingState state,long now,JumpCloakingAction action){
        if(!Enum.IsDefined(action))throw new EngineException("JUMP_CLOAK_ACTION","Known jump protection action required.");
        var current=Advance(state,now);state=current.State;
        if(state.EndedAtUs is not null)return current;
        return action switch{
            JumpCloakingAction.Move=>new(state with{EndedAtUs=now,EndReason="move"},true,null),
            JumpCloakingAction.Warp=>new(state with{EndedAtUs=now,EndReason="warp"},true,null),
            JumpCloakingAction.ActivateModuleCloak=>new(state,false,"OTHER_CLOAK_ACTIVE"),
            JumpCloakingAction.ExternalDamage or JumpCloakingAction.ExternalDisplacement or JumpCloakingAction.ExternalDecloak=>new(state,false,"JUMP_CLOAK_PROTECTED"),
            _=>current
        };
    }
}
