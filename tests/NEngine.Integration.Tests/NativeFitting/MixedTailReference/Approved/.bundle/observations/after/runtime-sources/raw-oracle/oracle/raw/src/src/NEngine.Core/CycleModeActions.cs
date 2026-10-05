namespace NEngine.Core;

public sealed record CycleModeActionRule(int EffectId,string Action,string SourceBasis,string Policy);

/// <summary>Reviewed source-specific action rules; warp status alone is not an MJD blocker.</summary>
public static class CycleModeActions
{
    public const string RuleVersion="sourced-bastion-jump-block-experiment-v1";
    public const string CloakRuleVersion="sourced-sensor-array-cloak-block-experiment-v1";
    public static IReadOnlyList<CycleModeActionRule> Rules { get; }=Array.AsReadOnly(new[]{
        new CycleModeActionRule(6658,"shipMicroJump","SDE3503375_Bastion_description_cannot_jump_until_out_of_mode",RuleVersion),
        new CycleModeActionRule(12597,"cloak","SDE3503375_90475_description_cannot_cloak_while_active",CloakRuleVersion)});
    public static ModeCycleState? CloakBlocker(WorldState world,string ship)=>CycleModeRuntime.All(world).FirstOrDefault(c=>c.SourceId==ship
        &&CycleModeRuntime.ActiveAt(world,c)
        &&Rules.Any(r=>r.Action=="cloak"&&r.EffectId==world.FittingGraphs.GetValueOrDefault(ship)?.CycleModes.GetValueOrDefault(c.AbilityId)?.EffectId));
    public static bool BlocksMicroJump(WorldState world,ModeCycleState cycle){
        var native=world.FittingGraphs.GetValueOrDefault(cycle.SourceId);
        var effect=native?.CycleModes.GetValueOrDefault(cycle.AbilityId)?.EffectId
            ??(native?.Bastions.ContainsKey(cycle.AbilityId)==true?NEngine.Core.Dogma.EveBastionInputs.EffectId:(int?)null);
        return Rules.Any(r=>r.EffectId==effect&&r.Action=="shipMicroJump");
    }
    public static ModeCycleState? MicroJumpBlocker(WorldState world,string ship)=>CycleModeRuntime.All(world)
        .FirstOrDefault(c=>c.SourceId==ship&&c.Status=="active"&&BlocksMicroJump(world,c));
}
