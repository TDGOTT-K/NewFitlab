using NEngine.Core.Data;
namespace NEngine.Core.Dogma;

public sealed record EveFighterLocationRow(string SquadronId,int TypeId,string SquadronClass,int MemberCount,bool Deployed,string? Location,int? TubeIndex);
public sealed record EveFighterQuotaReading(int KnownCount,int? TotalCount,int? Limit,string State,string Reason,List<string> SquadronIds,List<string> AttributeKeys);
public sealed record EveFighterOccupancy(EveFighterQuotaReading LoadedTubes,EveFighterQuotaReading DeployedSquadrons,
    Dictionary<string,EveFighterQuotaReading> LoadedClasses,Dictionary<string,EveFighterQuotaReading> DeployedClasses,
    IReadOnlyList<EveFighterLocationRow> Squadrons,List<string> UnresolvedLocationIds)
{
    public string RuleVersion=>"fighter-position-occupancy-v2";
    public string Scope=>"read_only_declared_fit_locations_not_runtime_launch_or_recall";
    public string LoadedClassRuleState=>"enforced_user_confirmed";
    public string LoadedClassRuleReason=>"CLASS_LIMIT_APPLIES_AT_TUBE_LOADING_STANDBY_AND_DEPLOYED";
    public string LoadedClassRuleSource=>"user_relayed_veteran_confirmation_2026-09-19_not_official_certification";
    public string LegacyPolicy=>"legacy_deployed_counts_as_loaded_lower_bound_without_inventing_tube_identity_legacy_stowed_location_unknown";
    public string InventoryVolumePolicy=>"existing_fitted_roster_bay_volume_accounting_retained";
}
public static class EveFighterOccupancies
{
    public static EveFighterOccupancy Build(EveFitAnalysis analysis){
        var rows=analysis.FighterEntities.Values.Select(f=>new EveFighterLocationRow(f.InstanceId,f.TypeId,f.SquadronClass,f.MemberIds.Count,f.Deployed,f.Location,f.TubeIndex)).ToArray();
        var unresolved=rows.Where(f=>f.Location is null).Select(f=>f.SquadronId).ToList();
        var bay=analysis.FighterBay!;
        EveFighterQuotaReading Read(IEnumerable<EveFighterLocationRow> items,int? limit,List<string> keys,bool loaded,string? squadronClass=null){
            var selected=items.ToArray();var missing=loaded?rows.Count(r=>r.Location is null&&!r.Deployed&&(squadronClass is null||r.SquadronClass==squadronClass)):0;int? total=missing==0?selected.Length:null;
            var state=limit is int bound&&selected.Length>bound?"exceeded":missing>0?"incomplete_locations":limit is null?"unknown_limit":"within_limit";
            var reason=state=="exceeded"?"QUOTA_EXCEEDED":missing>0?"LEGACY_STOWED_LOCATION_UNSPECIFIED":limit is null?"LIMIT_UNAVAILABLE":"DECLARED_COUNT_WITHIN_FITTED_LIMIT";
            return new(selected.Length,total,limit,state,reason,selected.Select(r=>r.SquadronId).ToList(),keys);
        }
        var loaded=rows.Where(f=>f.Location=="tube"||f.Deployed).ToArray();var deployed=rows.Where(f=>f.Deployed).ToArray();
        var loadedClasses=new Dictionary<string,EveFighterQuotaReading>();var deployedClasses=new Dictionary<string,EveFighterQuotaReading>();
        foreach(var (kind,attr) in new[]{("light",2217),("support",2218),("heavy",2219)}){
            loadedClasses[kind]=Read(loaded.Where(f=>f.SquadronClass==kind),bay.ClassLimits.For(kind),["ship/"+attr],true,kind);
            deployedClasses[kind]=Read(deployed.Where(f=>f.SquadronClass==kind),bay.ClassLimits.For(kind),["ship/"+attr],false);
        }
        return new(Read(loaded,bay.MaximumSquadrons,["ship/2216"],true),Read(deployed,bay.MaximumSquadrons,["ship/2216"],false),loadedClasses,deployedClasses,rows,unresolved);
    }
}
