using NEngine.Core.Dogma;

namespace NEngine.Core;

// One paid effect owns all five native rules, so no subset can outlive or apply without the others.
public sealed record WarpScramblerPayload(ModuleActivationBlock ModuleBlock,double VelocityMultiplier,int MwdStoppedEffectId,int JumpStoppedEffectId);
public static class WarpScrambler
{
    public const string RuleVersion="native-scrambler-bundle-experiment-v2";
    public static WarpScramblerPayload Payload(int blockStrength,double multiplier)=>new(new(3454,blockStrength),multiplier,6441,6442);
    public static void ValidatePayload(EffectPayload p){
        if(p.Scrambler is not {} s)return;
        if(p.Channel!=EffectChannel.WarpScrambleStatus||s.ModuleBlock is not {RequiredSkillTypeId:3454,Strength:>0 and <=1000000000}
            ||s.VelocityMultiplier!=1||s.MwdStoppedEffectId!=6441||s.JumpStoppedEffectId!=6442||p.ModuleBlock is not null)
            throw new EngineException("WARP_SCRAMBLER_PAYLOAD","Complete native scramble bundle with exact selector, velocity reset and fighter stop identities required.");
    }
    public static string? TargetFailure(WorldState w,ShipState target,EffectPayload p){
        if(p.Scrambler is null)return null;
        // Fighter receivers have their own sourced graph, never a borrowed ordinary hull graph.
        if(target.Fighter is not null)return FighterTackle.TargetFailure(target);
        if(target.Drone is not null)return "WARP_NATIVE_RECEIVER_REQUIRED";
        if(!w.FittingGraphs.TryGetValue(target.Id,out var b)||!b.Snapshot.Graph.Definitions.TryGetValue(1470,out var d)
            ||d.Name!="maxVelocityMultiplier"||d.UnitId!=104)return "WARP_VELOCITY_RECEIVER_REQUIRED";
        return ModuleActivationBlocks.ReceiverFailure(w,target);
    }
    public static void Overlay(DogmaGraph graph,IReadOnlyList<EffectState> effects){
        foreach(var e in effects.Where(e=>e.Scrambler is not null)){
            var id="external."+e.Id+".velocityReset";
            graph.Items.Add(new(){Id=id,OwnerId="character",ShipId="ship",Attributes=new(){[1470]=new(e.Scrambler!.VelocityMultiplier,"runtime_scrambler_velocity_reset")}});
            graph.Modifiers.Add(new(id,id,1470,"ship",1470,7,false,0,"default"));
        }
        // Do not synthesize 1470 -> 37. Only native modifiers may connect these attributes.
    }
    public static bool Stops(EffectState e,int effectId)=>e.Scrambler is {} s&&(effectId==s.MwdStoppedEffectId||effectId==s.JumpStoppedEffectId)||e.FocusedInterdiction is {EffectId:6848}&&effectId is 4921 or 6208;
    public static HashSet<(string Ship,string Ability)> Renewals(WorldState w)=>w.Effects
        .Where(e=>e.Scrambler is not null&&e.EndReason=="EXPIRED"&&e.EndedAtUs==w.TimeUs)
        .Where(e=>w.Ships.Any(s=>s.Id==e.SourceId&&s.Abilities.Any(a=>a.Id==e.AbilityId&&a.Active&&a.TargetId==e.TargetId&&ActivationScheduling.Due(a)<=w.TimeUs)))
        .Select(e=>(e.SourceId,e.AbilityId)).ToHashSet();
}
