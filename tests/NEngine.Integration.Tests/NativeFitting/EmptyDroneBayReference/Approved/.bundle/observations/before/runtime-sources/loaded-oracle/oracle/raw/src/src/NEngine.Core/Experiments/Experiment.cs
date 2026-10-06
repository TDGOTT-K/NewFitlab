using System.Text.Json;

namespace NEngine.Core.Experiments;

public interface IExperimentController : IController, IDisposable { }
public sealed record ExperimentArm(Scenario Scenario,Dictionary<string,string> Policies);
public sealed record ExperimentMetric(string Id,string Kind,string? ShipId=null,string? AbilityId=null);
public sealed record ExperimentPlan
{
    public int SchemaVersion { get; init; } = 1;
    public required string Id { get; init; }
    public required ExperimentArm Control { get; init; }
    public required ExperimentArm Variant { get; init; }
    public required List<ulong> Seeds { get; init; }
    public required int DurationSeconds { get; init; }
    public required List<ExperimentMetric> Metrics { get; init; }
}
public sealed record ExperimentValue(bool Present,string? Hash,string? Preview,bool Truncated);
public sealed record ExperimentDifference(string Path,ExperimentValue Control,ExperimentValue Variant);
public sealed record PairedValue(ulong Seed,double Control,double Variant,double Difference);
public sealed record PairedStatistics(int Count,double ControlMean,double VariantMean,double DifferenceMean,
    double? DifferenceSampleStandardDeviation,double MinimumDifference,double MaximumDifference,int Negative,int Zero,int Positive);
public sealed record ExperimentMetricResult(ExperimentMetric Query,string Unit,IReadOnlyList<PairedValue> Pairs,PairedStatistics Statistics);
public sealed record ExperimentFailure(string Code,string Message);
public sealed record ExperimentOutcome(ulong Seed,string Arm,string Status,string? StateHash,string? EventFileHash,
    IReadOnlyDictionary<string,double>? Metrics,ExperimentFailure? Failure);
public sealed record ExperimentSummary(string PlanHash,string EngineVersion,string EngineBuildHash,string ControllerRuntimeId,
    IReadOnlyList<ExperimentDifference> InputDifferences,IReadOnlyList<ExperimentMetricResult> Metrics,
    string Scope="paired_seed_descriptive_comparison_not_statistical_significance_or_game_accuracy",bool FullCombatSupported=false);

public static class ExperimentAnalysis
{
    public const int MaximumSeeds=128;
    public static string Unit(string kind)=>kind switch{
        "ship_hitpoints"=>"hp","ship_capacitor"=>"gj","ship_x" or "ship_y" or "ship_z"=>"m","ship_speed"=>"m/s",
        "ship_destroyed" or "ability_activations" or "missiles_destroyed"=>"count",
        _=>throw new EngineException("EXPERIMENT_METRIC","Unsupported metric: "+kind)};
    public static void Validate(ExperimentPlan plan)
    {
        if(plan.SchemaVersion!=1||plan.Seeds is null||plan.Seeds.Count is <1 or >MaximumSeeds||plan.Seeds.Distinct().Count()!=plan.Seeds.Count
            ||plan.DurationSeconds is <1 or >3600||plan.Metrics is null||plan.Metrics.Count is <1 or >64||plan.Metrics.Select(m=>m.Id).Distinct().Count()!=plan.Metrics.Count)
            throw new EngineException("EXPERIMENT_PLAN","Use schema 1, unique seeds/metric IDs, 1..128 seeds, 1..64 metrics and 1..3600 seconds.");
        Fitting.FittingCompiler.CheckId(plan.Id);
        foreach(var arm in new[]{plan.Control,plan.Variant}){
            if(arm?.Scenario is null||arm.Policies is null||arm.Policies.Count>8||arm.Policies.Any(p=>string.IsNullOrWhiteSpace(p.Value)||p.Value.Length>65536))
                throw new EngineException("EXPERIMENT_POLICIES","Each arm needs an explicit scenario and at most eight bounded policy sources.");
            var world=WorldFactory.Create(arm.Scenario with{Seed=0});
            if(arm.Policies.Keys.Any(k=>!world.Ships.Any(s=>s.Team==k)))throw new EngineException("EXPERIMENT_POLICIES","Policy team does not exist.");
            foreach(var metric in plan.Metrics){
                Fitting.FittingCompiler.CheckId(metric.Id);Unit(metric.Kind);
                if(metric.Kind=="missiles_destroyed"){
                    if(metric.ShipId is not null||metric.AbilityId is not null)throw new EngineException("EXPERIMENT_METRIC","Missile destruction is a whole-world count.");
                }else{
                    var ship=world.Ships.SingleOrDefault(s=>s.Id==metric.ShipId)??throw new EngineException("EXPERIMENT_METRIC","Metric ship is absent in one arm.");
                    if(metric.Kind=="ability_activations" ? !ship.Abilities.Any(a=>a.Id==metric.AbilityId) : metric.AbilityId is not null)
                        throw new EngineException("EXPERIMENT_METRIC","Invalid ability selection.");
                }
            }
        }
    }
    public static Dictionary<string,double> Measure(WorldState world,IReadOnlyList<ExperimentMetric> metrics)
        =>metrics.ToDictionary(m=>m.Id,m=>{
            if(m.Kind=="missiles_destroyed")return (double)world.Missiles.Count(p=>p.Status=="destroyed");
            var ship=world.Ships.Single(s=>s.Id==m.ShipId);
            return AttributeEvaluator.Finite(m.Kind switch{
                "ship_hitpoints"=>ship.Hitpoints,"ship_capacitor"=>ship.Capacitor,"ship_destroyed"=>ship.Destroyed?1d:0d,
                "ship_x"=>ship.Position.X,"ship_y"=>ship.Position.Y,"ship_z"=>ship.Position.Z,"ship_speed"=>ship.Velocity.Length(),
                "ability_activations"=>ship.Abilities.Single(a=>a.Id==m.AbilityId).Activations,
                _=>throw new EngineException("EXPERIMENT_METRIC",m.Kind)});
        });
    public static PairedStatistics Statistics(IReadOnlyList<PairedValue> values)
    {
        if(values.Count==0)throw new EngineException("EXPERIMENT_EMPTY","No completed pairs.");
        if(values.Select(v=>v.Seed).Distinct().Count()!=values.Count)throw new EngineException("EXPERIMENT_VALUE","Repeated seeds are not independent pairs.");
        double control=0,variant=0,mean=0,m2=0;var count=0;
        foreach(var pair in values){
            if(!double.IsFinite(pair.Control)||!double.IsFinite(pair.Variant)||!double.IsFinite(pair.Difference)||pair.Difference!=pair.Variant-pair.Control)
                throw new EngineException("EXPERIMENT_VALUE","Nonfinite or inconsistent pair.");
            count++;control=AttributeEvaluator.Finite(control+(pair.Control-control)/count);variant=AttributeEvaluator.Finite(variant+(pair.Variant-variant)/count);
            var delta=pair.Difference-mean;mean=AttributeEvaluator.Finite(mean+delta/count);m2=AttributeEvaluator.Finite(m2+delta*(pair.Difference-mean));
        }
        return new(count,control,variant,mean,count<2?null:Math.Sqrt(Math.Max(0,m2/(count-1))),values.Min(v=>v.Difference),values.Max(v=>v.Difference),
            values.Count(v=>v.Difference<0),values.Count(v=>v.Difference==0),values.Count(v=>v.Difference>0));
    }
    public static IReadOnlyList<ExperimentDifference> Differences(ExperimentPlan plan)
    {
        // These seeds are intentionally overridden identically by each pair. Everything else remains visible.
        var control=JsonSerializer.SerializeToElement(plan.Control with{Scenario=plan.Control.Scenario with{Seed=0}},Wire.Json);
        var variant=JsonSerializer.SerializeToElement(plan.Variant with{Scenario=plan.Variant.Scenario with{Seed=0}},Wire.Json);
        var result=new List<ExperimentDifference>();Visit(control,variant,"");return result;
        void Visit(JsonElement? a,JsonElement? b,string path){
            if(result.Count>=10000)throw new EngineException("EXPERIMENT_DIFFERENCES","Input difference budget exceeded.");
            if(a is {} x&&b is {} y){
                if(Wire.Hash(x)==Wire.Hash(y))return;
                if(x.ValueKind==JsonValueKind.Object&&y.ValueKind==JsonValueKind.Object){
                    var xa=x.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value);var ya=y.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value);
                    foreach(var key in xa.Keys.Union(ya.Keys).Order(StringComparer.Ordinal))Visit(xa.TryGetValue(key,out var xv)?xv:null,ya.TryGetValue(key,out var yv)?yv:null,
                        path+"/"+key.Replace("~","~0",StringComparison.Ordinal).Replace("/","~1",StringComparison.Ordinal));return;
                }
                if(x.ValueKind==JsonValueKind.Array&&y.ValueKind==JsonValueKind.Array){
                    for(var i=0;i<Math.Max(x.GetArrayLength(),y.GetArrayLength());i++)Visit(i<x.GetArrayLength()?x[i]:null,i<y.GetArrayLength()?y[i]:null,path+"/"+i);return;
                }
            }
            result.Add(new(path,View(a),View(b)));
        }
    }
    private static ExperimentValue View(JsonElement? value)
    {
        if(value is not {} v)return new(false,null,null,false);
        var text=v.GetRawText();return new(true,Wire.Hash(v),text.Length<=160?text:text[..160],text.Length>160);
    }
}
