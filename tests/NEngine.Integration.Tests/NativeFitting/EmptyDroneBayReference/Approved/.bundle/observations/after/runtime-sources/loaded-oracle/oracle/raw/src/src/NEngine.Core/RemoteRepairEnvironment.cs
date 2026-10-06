using NEngine.Core.Dogma;
namespace NEngine.Core;

public sealed record RemoteRepairEnvironment(string Profile)
{
    public string RuleVersion { get; init; }=SystemRepairBonuses.RuleVersion;
    public double Percent=>SystemRepairBonuses.Percent(this);
    public string Scope=>"permanent_remote_shield_and_armor_module_amount_only_no_warp_or_target_count_penalties";
    public string MagnitudeSource=>"https://www.eveonline.com/news/view/patch-notes-version-22-02";
    public int TargetingDataBuild=>3503375;
    public string TargetingDataSha256=>"b4d083d3a1b220a614dbe4761ec7e8abcf6801b7153bd68b2be93c963fc2fe00";
}
public sealed record SystemRepairTarget(int DbuffId,string Layer,int AttributeId,IReadOnlyList<int> RequiredSkills);
public static class SystemRepairBonuses
{
    public const string RuleVersion="triglavian-permanent-remote-repair-2025-v1";
    public static IReadOnlyList<SystemRepairTarget> Targets { get; }=Array.AsReadOnly<SystemRepairTarget>([
        new(2538,"armor",84,Array.AsReadOnly(new[]{16069,24568})),new(2539,"shield",68,Array.AsReadOnly(new[]{3422,24571}))]);
    public static void Validate(RemoteRepairEnvironment? p){
        if(p is not null&&(p.RuleVersion!=RuleVersion||p.Profile is not("pochven" or "triglavian-minor-victory")))
            throw new EngineException("REMOTE_REPAIR_ENVIRONMENT","Select a documented permanent remote-module repair profile explicitly.");
    }
    public static double Percent(RemoteRepairEnvironment p){Validate(p);return p.Profile=="pochven"?30:15;}
    public static void ValidateWorld(WorldState w){
        Validate(w.RemoteRepairEnvironment);if(w.RemoteRepairEnvironment is null)return;
        foreach(var ship in w.Ships){
            if(ship.Abilities.Any(a=>a.Repair?.Targeting=="remote")&&!w.FittingGraphs.ContainsKey(ship.Id))
                throw new EngineException("REMOTE_REPAIR_ENVIRONMENT_SOURCE","Environmental module bonuses require native fitted repair sources; synthetic or drone repairs are not silently reclassified.");
            if(w.FittingGraphs.TryGetValue(ship.Id,out var b)&&b.Snapshot.Source.BuildNumber!=w.RemoteRepairEnvironment.TargetingDataBuild)
                throw new EngineException("REMOTE_REPAIR_ENVIRONMENT_BUILD","Targeting metadata is pinned to its matching dataset build.");
        }
    }
    public static void Overlay(DogmaGraph graph,ShipState ship,RemoteRepairEnvironment? p){
        if(p is null)return;Validate(p);
        foreach(var ability in ship.Abilities.Where(a=>a.Repair?.Targeting=="remote")){
            var target=Targets.SingleOrDefault(t=>t.Layer==ability.Repair!.Layer);if(target is null)continue;
            var module=graph.Items.Single(i=>i.Id=="module."+ability.Id);
            if(!target.RequiredSkills.Any(module.RequiredSkills.ContainsKey))
                throw new EngineException("REMOTE_REPAIR_ENVIRONMENT_TARGET","Repair module does not match the sourced required-skill selector.");
            if(!graph.Definitions.TryGetValue(20,out var percent)||percent.UnitId!=124||!graph.Definitions.TryGetValue(target.AttributeId,out var amount)||amount.UnitId!=113)
                throw new EngineException("REMOTE_REPAIR_ENVIRONMENT_UNITS","Existing runtime percentage carrier and HP attribute definitions required.");
            var id="environment.repair."+p.Profile+".dbuff"+target.DbuffId+"."+ability.Id;
            DogmaRuntimeSource.AddPercent(graph,id,p.Percent,"ccp_2025_01_16_permanent_system_bonus");
            // DBuff identities are not Dogma effect identities. No ship owns this permanent source.
            graph.Modifiers.Add(new(id,id,DogmaRuntimeSource.PercentAttribute,module.Id,target.AttributeId,6,false,0));
        }
    }
}
