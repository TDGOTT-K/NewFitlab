using System.Buffers.Binary;

namespace NEngine.Core;

public sealed record HackingDefenseOption(string Kind,double Coherence,double Strength);
public sealed record HackingCacheOptions(HackingDefenseOption Defense,string UtilityKind);
public sealed record HackingUtility(string Id,string SourceNodeId,string Kind);
public sealed record HackingTimedEffect(string Id,string Kind,string? TargetNodeId,int RemainingTurns);
public sealed record HackingAdvancedView(string Policy,double EffectiveVirusStrength,int ShieldCharges,int FreeUtilitySlots,
    IReadOnlyList<HackingUtility> Utilities,IReadOnlyList<HackingTimedEffect> TimedEffects);

/// <summary>Sourced magnitudes with explicitly experimental turn ordering and authored cache branches.</summary>
public static class HackingAdvanced
{
    public const string Policy="native-analyzer-authored-advanced-board-command-turn-effects-experiment-v2";
    public static bool KnownPolicy(string? policy)=>policy is Hacking.Policy or Policy;
    public static bool Utility(string kind)=>kind is "selfRepair" or "kernelRot" or "polymorphicShield" or "secondaryVector";
    public static bool Defense(string kind)=>kind is "firewall" or "antivirus" or "restoration" or "suppressor";
    public static string Kind(HackingNodeDefinition node,HackingNodeState state)=>state.ResolvedKind??node.Kind;
    public static void ValidateNode(HackingNodeDefinition n,string policy){
        var advanced=policy==Policy;var passive=n.Kind=="empty"||advanced&&(Utility(n.Kind)||n.Kind=="cache");
        var supported=passive||n.Kind is "core" or "firewall" or "antivirus"||advanced&&Defense(n.Kind);
        if(!supported||!double.IsFinite(n.Coherence)||!double.IsFinite(n.Strength)||n.Coherence<0||n.Strength<0||n.Coherence>1e6||n.Strength>1e6||(passive?n.Coherence!=0||n.Strength!=0:n.Coherence<=0))
            throw new EngineException("HACKING_BOARD","Supported node kind and finite bounded authored parameters required.");
        if(n.Kind=="cache"){
            var c=n.Cache;
            if(c?.Defense is null||!Defense(c.Defense.Kind)||!Utility(c.UtilityKind))throw new EngineException("HACKING_CACHE","Authored defensive and utility branches required; engine chooses equal-probability branch.");
            ValidateNode(new(n.Id,c.Defense.Kind,n.Neighbors,c.Defense.Coherence,c.Defense.Strength),policy);
        }else if(n.Cache is not null)throw new EngineException("HACKING_CACHE","Cache options only apply to cache nodes.");
    }
    public static double Strength(HackingSiteDefinition site,HackingSession s){
        var suppressors=s.Nodes.Count(n=>n.Revealed&&n.Coherence>0&&Kind(site.Nodes.Single(d=>d.Id==n.Id),n)=="suppressor");
        return suppressors==0?s.Sample.VirusStrength:Math.Max(10,s.Sample.VirusStrength-15*suppressors);
    }
    public static HackingAdvancedView View(HackingSiteDefinition site,HackingSession s)=>new(Policy,Strength(site,s),s.ShieldCharges,s.Sample.UtilitySlots-s.Utilities.Count,
        s.Utilities.Select(u=>u with{}).ToArray(),s.TimedEffects.Select(e=>e with{}).ToArray());
    public static bool CoreDisabled(HackingSiteDefinition site,HackingSession s)=>s.Nodes.Single(n=>n.Id==site.Nodes.Single(d=>d.Kind=="core").Id).Coherence==0;
    static double Roll(WorldState w,HackingSession s,string stream){
        var hash=Convert.FromHexString(Wire.Hash(new{policy=Policy,w.Seed,sessionId=s.Id,turn=s.Turns,stream}));
        return (BinaryPrimitives.ReadUInt64BigEndian(hash)>>11)/9007199254740992d;
    }
    static void Damage(HackingSession s,string id,double amount){var i=s.Nodes.FindIndex(n=>n.Id==id);s.Nodes[i]=s.Nodes[i] with{Coherence=Math.Max(0,s.Nodes[i].Coherence-amount)};}
    static void AfterTurn(WorldState w,HackingSiteDefinition site,HackingSession s){
        // Direct virus death/core success is terminal. Timed utilities run in activation order,
        // then each still-live restoration heals one other revealed live non-core defense.
        if(s.VirusCoherence==0||CoreDisabled(site,s))return;
        for(var i=0;i<s.TimedEffects.Count;i++){
            var e=s.TimedEffects[i];
            if(e.Kind=="selfRepair")s.VirusCoherence+=5+(int)(Roll(w,s,"repair:"+e.Id)*6);
            else if(e.Kind=="secondaryVector")Damage(s,e.TargetNodeId!,20);
            s.TimedEffects[i]=e with{RemainingTurns=e.RemainingTurns-1};
        }
        s.TimedEffects.RemoveAll(e=>e.RemainingTurns==0);
        if(CoreDisabled(site,s))return;
        foreach(var source in s.Nodes.Where(n=>n.Revealed&&n.Coherence>0&&Kind(site.Nodes.Single(d=>d.Id==n.Id),n)=="restoration").OrderBy(n=>n.Id,StringComparer.Ordinal).ToArray()){
            var candidates=s.Nodes.Where(n=>n.Id!=source.Id&&n.Revealed&&n.Coherence>0&&Defense(Kind(site.Nodes.Single(d=>d.Id==n.Id),n))).OrderBy(n=>n.Id,StringComparer.Ordinal).ToArray();
            if(candidates.Length==0)continue;
            var picked=candidates[(int)(Roll(w,s,"restore:"+source.Id)*candidates.Length)];var index=s.Nodes.FindIndex(n=>n.Id==picked.Id);s.Nodes[index]=picked with{Coherence=picked.Coherence+20};
        }
    }
    public static string? Prepare(WorldState w,HackingSiteDefinition site,HackingSession s,Intent command,out Action? commit){
        commit=null;if(s.Turns>=4096)return "HACKING_TURN_BUDGET";
        if(command.Kind=="UseHackingUtility"){
            var utility=s.Utilities.SingleOrDefault(u=>u.Id==command.HackingUtilityId);if(utility is null)return "HACKING_UTILITY_UNAVAILABLE";
            var targeted=utility.Kind is "kernelRot" or "secondaryVector";
            if(targeted){
                var target=s.Nodes.SingleOrDefault(n=>n.Id==command.HackingNodeId);
                if(target is null||!target.Revealed||target.Coherence<=0||!Hacking.Accessible(site,s,target.Id))return "HACKING_UTILITY_TARGET";
                var kind=Kind(site.Nodes.Single(n=>n.Id==target.Id),target);if(kind!="core"&&!Defense(kind))return "HACKING_UTILITY_TARGET";
            }else if(command.HackingNodeId is not null)return "HACKING_UTILITY_TARGET";
            commit=()=>{
                s.Turns++;s.Utilities.Remove(utility);
                switch(utility.Kind){
                    case "kernelRot":Damage(s,command.HackingNodeId!,s.Nodes.Single(n=>n.Id==command.HackingNodeId).Coherence*.5);break;
                    case "polymorphicShield":s.ShieldCharges+=2;break;
                    case "selfRepair":case "secondaryVector":s.TimedEffects.Add(new(utility.Id,utility.Kind,command.HackingNodeId,3));break;
                }
                AfterTurn(w,site,s);
            };return null;
        }
        if(command.Kind!="HackNode"||command.HackingUtilityId is not null)return "HACKING_COMMAND_PARAMETERS";
        var node=site.Nodes.SingleOrDefault(n=>n.Id==command.HackingNodeId);if(node is null)return "HACKING_NODE_UNKNOWN";
        var index=s.Nodes.FindIndex(n=>n.Id==node.Id);var state=s.Nodes[index];var nodeKind=Kind(node,state);
        if(!Hacking.Accessible(site,s,node.Id))return "HACKING_NODE_BLOCKED";
        if(state.Revealed&&Utility(nodeKind)&&!state.Collected){if(s.Utilities.Count>=s.Sample.UtilitySlots)return "HACKING_UTILITY_SLOTS_FULL";}
        else if(state.Revealed&&nodeKind!="cache"&&state.Coherence==0)return "HACKING_NODE_CLEARED";
        commit=()=>{
            s.Turns++;
            if(!state.Revealed)s.Nodes[index]=state with{Revealed=true};
            else if(nodeKind=="cache"){
                var cache=node.Cache!;
                s.Nodes[index]=Roll(w,s,"cache:"+node.Id)<.5?state with{ResolvedKind=cache.Defense.Kind,Coherence=cache.Defense.Coherence,ResolvedStrength=cache.Defense.Strength}
                    :state with{ResolvedKind=cache.UtilityKind,Coherence=0,ResolvedStrength=0};
            }else if(Utility(nodeKind)){
                s.Utilities.Add(new(s.Id+":utility:"+node.Id,node.Id,nodeKind));s.Nodes[index]=state with{Collected=true};
            }else{
                Damage(s,node.Id,Strength(site,s));
                if(s.Nodes[index].Coherence>0){
                    if(s.ShieldCharges>0)s.ShieldCharges--;else s.VirusCoherence=Math.Max(0,s.VirusCoherence-(state.ResolvedStrength??node.Strength));
                }
            }
            AfterTurn(w,site,s);
        };return null;
    }
}
