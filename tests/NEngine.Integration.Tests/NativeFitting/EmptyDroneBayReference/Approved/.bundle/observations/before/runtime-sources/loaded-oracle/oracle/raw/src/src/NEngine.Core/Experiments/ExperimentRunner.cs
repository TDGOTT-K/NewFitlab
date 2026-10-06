using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NEngine.Core.Persistence;

namespace NEngine.Core.Experiments;

public sealed record ExperimentReceipt(string Directory,string OutcomeHash);
public sealed record ExperimentJob
{
    public int SchemaVersion { get; init; } = 1;
    public required string PlanHash { get; init; }
    public required string EngineVersion { get; init; }
    public required string EngineBuildHash { get; init; }
    public required string ControllerRuntimeId { get; init; }
    public string Status { get; init; } = "running";
    public int TotalRuns { get; init; }
    public Dictionary<string,ExperimentReceipt> Completed { get; init; } = [];
    public string? ActiveRun { get; init; }
    public int ActiveSeconds { get; init; }
    public ExperimentFailure? Failure { get; init; }
    public string? SummaryHash { get; init; }
}

/// <summary>Sequential bounded worker use, immutable attempts and verified restart at arm boundaries.</summary>
public sealed partial class ExperimentRunner(string runtimeId,Func<string,IExperimentController> createController,Func<string>? currentRuntimeId=null)
{
    private static readonly JsonSerializerOptions Compact=new(Wire.Json){WriteIndented=false};
    [GeneratedRegex("\\Apairs/[0-9]{4}/(control|variant)/attempt-[0-9]{4}\\z",RegexOptions.CultureInvariant)]
    private static partial Regex AttemptPathPattern();
    public ExperimentSummary Start(ExperimentPlan input,string directory,CancellationToken cancellationToken=default,Action<ExperimentJob>? progress=null)
    {
        ValidateRuntime();
        var plan=Wire.Clone(input);ExperimentAnalysis.Validate(plan);ExperimentAnalysis.Differences(plan);
        var root=Path.GetFullPath(directory);
        if(File.Exists(root)||Directory.Exists(root)&&Directory.EnumerateFileSystemEntries(root).Any())throw new EngineException("OUTPUT_EXISTS","Choose an empty experiment directory.");
        return FittingStore.Locked(Path.Combine(root,"state.json"),_=>{
            if(Directory.EnumerateFileSystemEntries(root).Any(p=>Path.GetFileName(p)!="state.json.lock"))throw new EngineException("OUTPUT_EXISTS","Experiment directory was claimed by another writer.");
            WriteNew(Path.Combine(root,"plan.json"),plan);
            var job=new ExperimentJob{PlanHash=Wire.Hash(plan),EngineVersion=Simulation.EngineVersion,EngineBuildHash=Checkpoint.CurrentBuildHash,
                ControllerRuntimeId=runtimeId,TotalRuns=plan.Seeds.Count*2};
            Wire.Write(Path.Combine(root,"state.json"),job);return Execute(root,plan,job,cancellationToken,progress);
        });
    }
    public ExperimentSummary Resume(string directory,CancellationToken cancellationToken=default,Action<ExperimentJob>? progress=null)
    {
        ValidateRuntime();
        var root=Path.GetFullPath(directory);
        if(!File.Exists(Path.Combine(root,"state.json")))throw new EngineException("EXPERIMENT_NOT_FOUND","No experiment state.");
        return FittingStore.Locked(Path.Combine(root,"state.json"),_=>{
            var plan=Wire.Read<ExperimentPlan>(Path.Combine(root,"plan.json"));var job=Status(root);
            ValidateIdentity(plan,job);return Execute(root,plan,job,cancellationToken,progress);
        });
    }
    public static ExperimentJob Status(string directory)
    {
        // Permit the running writer to replace the progress file atomically on Windows.
        using var stream=new FileStream(Path.Combine(Path.GetFullPath(directory),"state.json"),FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        using var reader=new StreamReader(stream,Encoding.UTF8);return Wire.Parse<ExperimentJob>(reader.ReadToEnd());
    }
    private void ValidateIdentity(ExperimentPlan plan,ExperimentJob job)
    {
        ExperimentAnalysis.Validate(plan);
        if(job.SchemaVersion!=1||job.PlanHash!=Wire.Hash(plan)||job.EngineVersion!=Simulation.EngineVersion||job.EngineBuildHash!=Checkpoint.CurrentBuildHash||job.ControllerRuntimeId!=runtimeId)
            throw new EngineException("EXPERIMENT_VERSION","Experiment requires its exact frozen plan, engine build and controller runtime.");
        if(job.TotalRuns!=plan.Seeds.Count*2||job.Status is not ("running" or "complete" or "failed" or "cancelled")||job.Completed.Count>job.TotalRuns)
            throw new EngineException("EXPERIMENT_STATE","Invalid experiment progress state.");
    }
    private void ValidateRuntime(){
        if(string.IsNullOrWhiteSpace(runtimeId)||runtimeId.Length>256)throw new EngineException("EXPERIMENT_RUNTIME","A bounded runtime identity is required.");
        if(currentRuntimeId is not null&&currentRuntimeId()!=runtimeId)throw new EngineException("EXPERIMENT_VERSION","Controller runtime changed during the experiment.");
    }
    private void RequireBuild(string buildHash){ValidateRuntime();if(Checkpoint.CurrentBuildHash!=buildHash)throw new EngineException("EXPERIMENT_VERSION","Engine binary changed during the experiment.");}
    private ExperimentSummary Execute(string root,ExperimentPlan plan,ExperimentJob initial,CancellationToken cancellationToken,Action<ExperimentJob>? progress)
    {
        var job=initial;
        var expected=plan.Seeds.SelectMany((seed,i)=>new[]{(Key:Key(i,"control"),Index:i,Seed:seed,Name:"control",Arm:plan.Control),
            (Key:Key(i,"variant"),Index:i,Seed:seed,Name:"variant",Arm:plan.Variant)}).ToArray();
        if(job.Completed.Keys.Any(key=>!expected.Any(e=>e.Key==key)))throw new EngineException("EXPERIMENT_STATE","Unknown completed run.");
        var outcomes=new Dictionary<string,ExperimentOutcome>();
        foreach(var run in expected.Where(e=>job.Completed.ContainsKey(e.Key)))outcomes[run.Key]=ReadReceipt(root,plan,run.Index,run.Name,job.Completed[run.Key]);
        if(job.Status=="complete"){
            if(outcomes.Count!=job.TotalRuns)throw new EngineException("EXPERIMENT_STATE","Complete experiment is missing runs.");
            var expectedSummary=Summarize(plan,job,outcomes);var saved=Wire.Read<ExperimentSummary>(Path.Combine(root,"summary.json"));
            if(job.SummaryHash!=Wire.Hash(saved)||Wire.Hash(saved)!=Wire.Hash(expectedSummary))throw new EngineException("EXPERIMENT_EVIDENCE","Summary differs from completed evidence.");
            return saved;
        }
        try
        {
            foreach(var run in expected.Where(e=>!job.Completed.ContainsKey(e.Key)))
            {
                job=job with{Status="running",ActiveRun=run.Key,ActiveSeconds=0,Failure=null,SummaryHash=null};Publish();
                var relative=NextAttempt(root,run.Index,run.Name);var attempt=Path.Combine(root,relative);Directory.CreateDirectory(attempt);
                var watch=Stopwatch.StartNew();
                var outcome=RunAttempt(plan,run.Arm,run.Name,run.Seed,attempt,job.EngineBuildHash,cancellationToken,seconds=>{
                    if(watch.ElapsedMilliseconds<1000)return;watch.Restart();job=job with{ActiveSeconds=seconds};Publish();
                });
                if(outcome.Status!="complete"){
                    job=job with{Status=outcome.Status,Failure=outcome.Failure};Publish();
                    throw new EngineException(outcome.Failure!.Code,outcome.Failure.Message);
                }
                job.Completed.Add(run.Key,new(relative,Wire.Hash(outcome)));outcomes.Add(run.Key,outcome);
                job=job with{ActiveRun=null,ActiveSeconds=0};Publish();
            }
            RequireBuild(job.EngineBuildHash);
            var summary=Summarize(plan,job,outcomes);var path=Path.Combine(root,"summary.json");
            if(File.Exists(path)){
                if(Wire.Hash(Wire.Read<ExperimentSummary>(path))!=Wire.Hash(summary))throw new EngineException("EXPERIMENT_EVIDENCE","An uncommitted summary differs; it was not overwritten.");
            }else WriteNew(path,summary);
            job=job with{Status="complete",SummaryHash=Wire.Hash(summary),ActiveRun=null,ActiveSeconds=0,Failure=null};Publish();return summary;
        }
        catch(Exception e)
        {
            if(job.Status=="running"){
                job=job with{Status=e is OperationCanceledException?"cancelled":"failed",Failure=Failure(e)};
                Wire.Write(Path.Combine(root,"state.json"),job);
            }
            throw;
        }
        void Publish(){Wire.Write(Path.Combine(root,"state.json"),job);progress?.Invoke(Wire.Clone(job));}
    }
    private ExperimentOutcome RunAttempt(ExperimentPlan plan,ExperimentArm arm,string name,ulong seed,string directory,string buildHash,CancellationToken cancellationToken,Action<int> progress)
    {
        var scenario=arm.Scenario with{Seed=seed};var controllers=new Dictionary<string,IExperimentController>();Simulation? simulation=null;Checkpoint? checkpoint=null;ExperimentFailure? failure=null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequireBuild(buildHash);
            foreach(var policy in arm.Policies.OrderBy(p=>p.Key,StringComparer.Ordinal))controllers.Add(policy.Key,createController(policy.Value)??throw new EngineException("EXPERIMENT_RUNTIME","Runtime returned no controller."));
            simulation=new(WorldFactory.Create(scenario),controllers.ToDictionary(p=>p.Key,p=>(IController)p.Value));
            for(var second=1;second<=plan.DurationSeconds;second++){
                cancellationToken.ThrowIfCancellationRequested();simulation.RunUntil(second*Simulation.DecisionIntervalUs);progress(second);
                var fault=simulation.Events.LastOrDefault(e=>e.Kind=="ControllerFault");
                if(fault is not null)throw new EngineException("EXPERIMENT_CONTROLLER_FAULT",fault.Reason??"Controller fault invalidated this run.");
            }
            RequireBuild(buildHash);
            checkpoint=Checkpoint.Create(scenario,simulation.World,arm.Policies,controllerRuntimeId:runtimeId);checkpoint.Validate(runtimeId);
            if(checkpoint.EngineBuildHash!=buildHash)throw new EngineException("EXPERIMENT_VERSION","Checkpoint build differs from the frozen job.");
        }
        catch(Exception e){failure=Failure(e);}
        finally{foreach(var controller in controllers.Values)try{controller.Dispose();}catch(Exception e){failure??=Failure(e);}}
        var eventPath=Path.Combine(directory,"events.jsonl");
        using(var stream=new FileStream(eventPath,FileMode.CreateNew,FileAccess.Write))
        using(var writer=new StreamWriter(stream,new UTF8Encoding(false)))foreach(var e in simulation?.Events??[])writer.WriteLine(JsonSerializer.Serialize(e,Compact));
        if(failure is null)WriteNew(Path.Combine(directory,"checkpoint.json"),checkpoint!);
        else if(simulation is not null)WriteNew(Path.Combine(directory,"failed-world.json"),simulation.World);
        var outcome=new ExperimentOutcome(seed,name,failure is null?"complete":failure.Code=="EXPERIMENT_CANCELLED"?"cancelled":"failed",
            failure is null?checkpoint!.StateHash:null,HashFile(eventPath),failure is null?ExperimentAnalysis.Measure(checkpoint!.World,plan.Metrics):null,failure);
        WriteNew(Path.Combine(directory,"outcome.json"),outcome);return outcome;
    }
    private ExperimentOutcome ReadReceipt(string root,ExperimentPlan plan,int index,string name,ExperimentReceipt receipt)
    {
        if(!AttemptPathPattern().IsMatch(receipt.Directory)||!receipt.Directory.StartsWith($"pairs/{index:D4}/{name}/",StringComparison.Ordinal))
            throw new EngineException("EXPERIMENT_EVIDENCE","Invalid receipt path.");
        var folder=Path.Combine(root,receipt.Directory);var outcome=Wire.Read<ExperimentOutcome>(Path.Combine(folder,"outcome.json"));
        if(Wire.Hash(outcome)!=receipt.OutcomeHash||outcome.Status!="complete"||outcome.Failure is not null||outcome.Seed!=plan.Seeds[index]||outcome.Arm!=name
            ||outcome.EventFileHash!=HashFile(Path.Combine(folder,"events.jsonl")))throw new EngineException("EXPERIMENT_EVIDENCE","Completed outcome or event log changed.");
        var checkpoint=Wire.Read<Checkpoint>(Path.Combine(folder,"checkpoint.json"));checkpoint.Validate(runtimeId);var arm=name=="control"?plan.Control:plan.Variant;
        if(checkpoint.ScenarioHash!=Wire.Hash(arm.Scenario with{Seed=plan.Seeds[index]})||checkpoint.StateHash!=outcome.StateHash||checkpoint.World.TimeUs!=plan.DurationSeconds*Simulation.DecisionIntervalUs
            ||Wire.Hash(checkpoint.Policies)!=Wire.Hash(arm.Policies)||Wire.Hash(outcome.Metrics)!=Wire.Hash(ExperimentAnalysis.Measure(checkpoint.World,plan.Metrics)))
            throw new EngineException("EXPERIMENT_EVIDENCE","Completed checkpoint does not describe the planned run.");
        return outcome;
    }
    private static ExperimentSummary Summarize(ExperimentPlan plan,ExperimentJob job,IReadOnlyDictionary<string,ExperimentOutcome> outcomes)
    {
        if(outcomes.Count!=plan.Seeds.Count*2)throw new EngineException("EXPERIMENT_INCOMPLETE","Every arm of every seed must be valid before aggregation.");
        var metrics=plan.Metrics.Select(metric=>{
            var pairs=plan.Seeds.Select((seed,i)=>{var control=outcomes[Key(i,"control")].Metrics![metric.Id];var variant=outcomes[Key(i,"variant")].Metrics![metric.Id];
                return new PairedValue(seed,control,variant,AttributeEvaluator.Finite(variant-control));}).ToArray();
            return new ExperimentMetricResult(metric,ExperimentAnalysis.Unit(metric.Kind),pairs,ExperimentAnalysis.Statistics(pairs));
        }).ToArray();
        return new(job.PlanHash,job.EngineVersion,job.EngineBuildHash,job.ControllerRuntimeId,ExperimentAnalysis.Differences(plan),metrics);
    }
    private static string Key(int index,string name)=>$"{index:D4}-{name}";
    private static string NextAttempt(string root,int index,string name)
    {
        for(var attempt=1;attempt<=9999;attempt++){
            var relative=$"pairs/{index:D4}/{name}/attempt-{attempt:D4}";
            if(!Directory.Exists(Path.Combine(root,relative))&&!File.Exists(Path.Combine(root,relative)))return relative;
        }
        throw new EngineException("EXPERIMENT_ATTEMPTS","Attempt budget exceeded.");
    }
    private static string HashFile(string path){using var file=File.OpenRead(path);return Convert.ToHexStringLower(SHA256.HashData(file));}
    private static void WriteNew<T>(string path,T value){if(File.Exists(path))throw new EngineException("OUTPUT_EXISTS",path);Wire.Write(path,value);}
    private static ExperimentFailure Failure(Exception e)=>new(e is OperationCanceledException?"EXPERIMENT_CANCELLED":e is EngineException engine?engine.Code:"EXPERIMENT_RUNTIME",e.Message);
}
