using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record MiningSurveyHit(string SiteId,long SampledAtUs,int ResourceTypeId,long? RemainingUnits,decimal? RemainingVolumeCubicMeters);
public sealed record MiningSurveyRun(string Id,string EntityId,Intent Command,long StartedAtUs,Vec3 OriginMeters,double UpgradeValue)
{
    public long DueAtUs=>StartedAtUs+MiningSurvey.DurationUs;
    public string Status {get;set;}="pending";
    public string? ReasonCode {get;set;}
    public long? EndedAtUs {get;set;}
    public List<MiningSurveyHit> Results {get;init;}=[];
    public List<string> Visited {get;init;}=[];
}
public sealed record MiningSurveySnapshot(string Id,string CommandId,long StartedAtUs,long DueAtUs,Vec3 OriginMeters,double UpgradeValue,
    string Status,string? ReasonCode,long? EndedAtUs,IReadOnlyList<MiningSurveyHit> Results);
public sealed record MiningSurveyView(string EntityId,ScriptSupport Support,string ReasonCode,ScriptAvailability Availability,
    ScriptNumber UpgradeValue,int OmittedRuns,IReadOnlyList<MiningSurveySnapshot> Runs);

/// <summary>Opt-in anchored wave experiment. Native scan valuation and tier semantics are not certified.</summary>
public static class MiningSurvey
{
    public const string Policy="native-integrated-surveyor-anchored-wave-quantity-upgrade-experiment-v1";
    public const long DurationUs=10_000_000;
    public const double RangeMeters=250_000;
    public static string? Failure(WorldState w,ShipState s){
        if(w.MiningSurveyPolicy!=Policy)return "MINING_SURVEY_NOT_ENABLED";
        if(s.Drone is not null||s.Fighter is not null||!w.FittingGraphs.TryGetValue(s.Id,out var b))return "MINING_SURVEY_NATIVE_SHIP_REQUIRED";
        var graph=NativeModeRuntime.Graph(w,s,b);
        if(!graph.Definitions.ContainsKey(5978))return "MINING_SURVEY_INTEGRATED_SOURCE_UNKNOWN";
        if(new DogmaEvaluator(graph).Evaluate("ship",5978).Value!=1)return "MINING_SURVEY_NOT_SUPPORTED";
        if(!graph.Definitions.ContainsKey(5979))return "MINING_SURVEY_UPGRADE_SOURCE_UNKNOWN";
        if(!DroneSystem.InSpace(s))return "MINING_SURVEY_NOT_IN_SPACE";
        if(NativeCloaking.Hidden(s))return "MINING_SURVEY_CLOAKED_UNVERIFIED";
        return null;
    }
    public static double Upgrade(WorldState w,ShipState s){
        var graph=NativeModeRuntime.Graph(w,s,w.FittingGraphs[s.Id]);
        CommandBursts.Overlay(graph,w.Effects.Where(e=>e.TargetId==s.Id&&e.Status=="active"&&e.CommandBurst is not null).ToArray());
        // Retain the fitted value, including fractional burst strength. Do not silently clamp or round tiers.
        return new DogmaEvaluator(graph).Evaluate("ship",5979).Value;
    }
    public static long Arrival(MiningSurveyRun run,CollectionSiteState site)=>run.StartedAtUs+(long)Math.Ceiling((site.Definition.Position-run.OriginMeters).Length()/RangeMeters*DurationUs);
    public static long Next(WorldState w,long next){
        foreach(var r in w.MiningSurveys.Where(r=>r.Status=="pending")){
            if(r.DueAtUs>w.TimeUs)next=Math.Min(next,r.DueAtUs);
            foreach(var site in w.CollectionSites.Where(s=>s.Definition.Kind is "ore" or "ice"&&!r.Visited.Contains(s.Definition.Id))){
                var due=Arrival(r,site);if(due>w.TimeUs&&due<=r.DueAtUs)next=Math.Min(next,due);
            }
        }
        return next;
    }
    public static void ValidateDefinition(WorldState w){
        if(w.MiningSurveyPolicy is not null&&(w.MiningSurveyPolicy!=Policy||w.CollectionEnvironment is null))
            throw new EngineException("MINING_SURVEY_POLICY","Explicit survey experiment and finite collection environment required.");
    }
    public static void Validate(WorldState w,WorldState initial){
        if(w.MiningSurveyPolicy!=initial.MiningSurveyPolicy||w.MiningSurveys is null||w.MiningSurveyPolicy is null&&w.MiningSurveys.Count!=0)
            throw new EngineException("CHECKPOINT_MINING_SURVEY","Survey policy and histories must match scenario; enabled worlds require full replay.");
    }
    public static IReadOnlyList<MiningSurveyView> Observe(WorldState w,string team)=>w.MiningSurveyPolicy is null?[]:w.Ships.Where(s=>s.Team==team).Select(s=>{
        var failure=Failure(w,s);var enabled=failure is null;var runs=w.MiningSurveys.Where(r=>r.EntityId==s.Id).ToArray();
        var support=failure is "MINING_SURVEY_INTEGRATED_SOURCE_UNKNOWN" or "MINING_SURVEY_UPGRADE_SOURCE_UNKNOWN"?ScriptSupport.unknown:failure is "MINING_SURVEY_NATIVE_SHIP_REQUIRED" or "MINING_SURVEY_NOT_SUPPORTED"?ScriptSupport.unsupported:ScriptSupport.supported;
        return new MiningSurveyView(s.Id,support,failure??Policy,new(enabled&&!runs.Any(r=>r.Status=="pending")?ScriptAvailabilityState.ready:ScriptAvailabilityState.blocked,failure??(runs.Any(r=>r.Status=="pending")?"MINING_SURVEY_BUSY":"READY")),enabled?ScriptNumber.Known(Upgrade(w,s)):ScriptNumber.Read(null,failure!),Math.Max(0,runs.Length-8),runs.TakeLast(8).Select(r=>new MiningSurveySnapshot(r.Id,r.Command.CommandId,r.StartedAtUs,r.DueAtUs,r.OriginMeters with{},r.UpgradeValue,r.Status,r.ReasonCode,r.EndedAtUs,r.Results.Select(h=>h with{}).ToArray())).ToArray());
    }).ToArray();
}

public sealed partial class Simulation
{
    private string? StartMiningSurvey(ShipState s,Intent command){
        if(command.TargetId is not null||command.AbilityId is not null||command.AimPoint is not null||command.EndAimPoint is not null||EntityCommandPolicy.ExtraMovement(command))return "MINING_SURVEY_ARGUMENTS";
        if(MiningSurvey.Failure(World,s) is string error)return error;
        if(World.MiningSurveys.Any(r=>r.EntityId==s.Id&&r.Status=="pending"))return "MINING_SURVEY_BUSY";
        if(World.MiningSurveys.Count>=4096)return "MINING_SURVEY_HISTORY_BUDGET";
        var upgrade=MiningSurvey.Upgrade(World,s);if(!double.IsFinite(upgrade)||upgrade<0)return "MINING_SURVEY_UPGRADE_INVALID";
        var run=new MiningSurveyRun("survey:"+(World.EventSequence+1),s.Id,Wire.Clone(command),World.TimeUs,s.Position with{},upgrade);
        World.MiningSurveys.Add(run);SurveyEvent(CombatEventKind.MiningSurveyStarted,run);return null;
    }
    private void SurveyEvent(CombatEventKind kind,MiningSurveyRun run){
        var ev=Emit(kind,run.EntityId,entity:run.Id,cause:run.Command.CommandId,reason:run.ReasonCode??MiningSurvey.Policy);
        Events[^1]=ev with{MiningSurvey=Wire.Clone(run)};
    }
    private void ResolveMiningSurveys(){
        foreach(var r in World.MiningSurveys.Where(r=>r.Status=="pending").OrderBy(r=>r.EntityId,StringComparer.Ordinal).ThenBy(r=>r.Id,StringComparer.Ordinal)){
            var ship=World.Ships.Single(s=>s.Id==r.EntityId);var failure=MiningSurvey.Failure(World,ship);
            if(failure is not null){r.Status="cancelled";r.ReasonCode=failure;r.EndedAtUs=World.TimeUs;SurveyEvent(CombatEventKind.MiningSurveyEnded,r);continue;}
            foreach(var site in World.CollectionSites.Where(s=>s.Definition.Kind is "ore" or "ice"&&!r.Visited.Contains(s.Definition.Id)).OrderBy(s=>s.Definition.Id,StringComparer.Ordinal)){
                var due=MiningSurvey.Arrival(r,site);if(due>World.TimeUs||due>r.DueAtUs)continue;
                r.Visited.Add(site.Definition.Id);var stack=site.Remaining.Single();if(stack.Value==0)continue;
                r.Results.Add(new(site.Definition.Id,World.TimeUs,stack.Key,r.UpgradeValue>=1?stack.Value:null,r.UpgradeValue>=1?CollectionSites.Volume(stack.Value,World.CollectionEnvironment!.Items[stack.Key].UnitVolumeCubicMeters):null));
                SurveyEvent(CombatEventKind.MiningSurveySampled,r);
            }
            if(World.TimeUs>=r.DueAtUs){r.Status="completed";r.EndedAtUs=World.TimeUs;SurveyEvent(CombatEventKind.MiningSurveyEnded,r);}
        }
    }
}
