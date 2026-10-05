using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NEngine.Core.Experiments;

namespace NEngine.Core.Jobs;

public sealed record BattleJobRequest(Scenario Scenario,Dictionary<string,string> Policies,int EndSeconds,SimulationBudget? WorkBudget=null);
public sealed record BattleRecoveryPoint(int Generation,long TimeUs,long EventSequence,long FirstEventSequence,string CheckpointHash,string EventsHash);
public sealed record BattleControllerFault(string? Team,bool TeamOmitted,long EventSequence,long TimeUs,ScriptDiagnostic Diagnostic);
public sealed record BattleJobState(string Id,string RequestHash,string EngineVersion,string BuildHash,string RuntimeId,
    int Attempt,long Revision,string Status,long TimeUs,long EventSequence,string? CheckpointHash=null,string? EventsHash=null,string? ErrorCode=null)
{
    public string ContractVersion { get; init; }=BattleJobs.Version;
    public SimulationBudget WorkBudget { get; init; }=new(BattleJobs.MaximumEvents,BattleJobs.MaximumBoundaries);
    public BattleRecoveryPoint? Recovery { get; init; }
    public long? LastObservedTimeUs { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<BattleControllerFault>? ControllerFaults { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ControllerFaultsOmittedCount { get; init; }
    public bool Complete=>Status=="complete";
    public bool CanResume=>CheckpointHash is not null&&(Status=="cancelled"||Status=="interrupted"&&Recovery is not null);
}
public sealed record BattleEventPage(int Attempt,int Offset,int NextOffset,bool HasMore,IReadOnlyList<CombatEvent> Events);

/// <summary>Durable jobs with one writer per ID. Cancellation commits a validated decision boundary.</summary>
public sealed partial class BattleJobs : IAsyncDisposable
{
    public const string Version="durable-battle-job-v4";
    public const int MaximumRequestBytes=16*1024*1024;
    public const int MaximumEvents=100000;
    public const int MaximumBoundaries=1_000_000;
    public const long MaximumEventBytes=64*1024*1024;
    private readonly string root,runtimeId;
    private readonly BattleStorage storage;
    private readonly Func<string,IExperimentController> factory;
    private readonly Func<string> runtime;
    private readonly SemaphoreSlim slots=new(2,2);
    private readonly object gate=new();
    private readonly List<Task> workers=[];
    private readonly CancellationTokenSource shutdown=new();
    private bool disposed;
    private static readonly JsonSerializerOptions Compact=new(Wire.Json){WriteIndented=false};
    [GeneratedRegex("\\A[a-zA-Z0-9][a-zA-Z0-9_-]{0,63}\\z",RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();
    public BattleJobs(string directory,string runtimeId,Func<string,IExperimentController> factory,Func<string> runtime,BattleStorageLimits? storageLimits=null){
        root=Path.GetFullPath(directory);this.runtimeId=runtimeId;this.factory=factory;this.runtime=runtime;
        storage=new BattleStorage(root,storageLimits);
    }
    private string Folder(string id){
        if(id is null||!IdPattern().IsMatch(id))throw new EngineException("JOB_ID","Use 1..64 ASCII letters, digits, underscore or hyphen.");
        return Path.Combine(root,"job-"+id);
    }
    private static string Attempt(string folder,int attempt)=>Path.Combine(folder,"attempt-"+attempt.ToString("D4",System.Globalization.CultureInfo.InvariantCulture));
    private static FileStream Lease(string folder)=>new(Path.Combine(folder,"writer.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    private static string HashFile(string path)=>Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
    private static T Read<T>(string path,int limit=MaximumRequestBytes){
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        if(stream.Length>limit)throw new EngineException("JOB_STORAGE_BUDGET","Stored document exceeds its budget.");
        using var reader=new StreamReader(stream,Encoding.UTF8,true);
        return Wire.Parse<T>(reader.ReadToEnd());
    }
    private static T StateAccess<T>(string folder,Func<T> action){
        FileStream? access=null;
        for(var attempt=0;access is null;attempt++){
            try{access=new FileStream(Path.Combine(folder,"state-access.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException)when(attempt<100){Thread.Sleep(2);}
        }
        using(access)return action();
    }
    private static BattleJobState ReadState(string folder)=>StateAccess(folder,()=>Read<BattleJobState>(Path.Combine(folder,"state.json"),65536));
    private void WriteState(string folder,BattleJobState state)=>StateAccess(folder,()=>{storage.Write(Path.Combine(folder,"state.json"),state,true);return true;});
    public BattleStorageUsage StorageUsage()=>storage.Usage();
    private void Current(BattleJobState state){
        if(state.ContractVersion!=Version||state.EngineVersion!=Simulation.EngineVersion||state.BuildHash!=Checkpoint.CurrentBuildHash||state.RuntimeId!=runtimeId||runtime()!=runtimeId)
            throw new EngineException("JOB_VERSION","Job requires its original engine and controller binaries.");
    }
    public BattleJobState Status(string id){
        var folder=Folder(id);var state=ReadState(folder);
        if(state.Id!=id||state.Attempt is <1 or >1000||state.Revision<1||state.Status is not ("queued" or "running" or "complete" or "cancelled" or "failed" or "interrupted"))
            throw new EngineException("JOB_STATE","Invalid job state.");
        if(state.Status is "queued" or "running"){
            FileStream lease;
            try{lease=Lease(folder);}catch(IOException){return state;}
            using(lease){
                state=ReadState(folder);
                if(state.Status is "queued" or "running"){
                    var recovery=state.Recovery;
                    state=state with{Status="interrupted",Revision=state.Revision+1,LastObservedTimeUs=state.TimeUs,
                        TimeUs=recovery?.TimeUs??state.TimeUs,EventSequence=recovery?.EventSequence??state.EventSequence,
                        CheckpointHash=recovery?.CheckpointHash,EventsHash=recovery?.EventsHash,ErrorCode="JOB_HOST_INTERRUPTED"};
                    WriteState(folder,state);
                }
            }
        }
        return state;
    }
    public BattleJobState Start(string id,BattleJobRequest input){
        var folder=Folder(id);
        if(input is null||input.Scenario is null||input.Policies is null||input.EndSeconds is <1 or >3600||input.Policies.Count>8
            ||input.Policies.Any(p=>string.IsNullOrWhiteSpace(p.Value)||p.Value.Length>65536))throw new EngineException("JOB_REQUEST","Scenario, up to eight bounded policies and 1..3600 end seconds required.");
        var json=Wire.Encode(input);
        if(Encoding.UTF8.GetByteCount(json)>MaximumRequestBytes)throw new EngineException("JOB_REQUEST_BUDGET","Job request exceeds 16 MiB.");
        var request=Wire.Parse<BattleJobRequest>(json);var hash=Wire.Hash(request);
        var budget=request.WorkBudget??new(MaximumEvents,MaximumBoundaries);budget.Validate();
        if(budget.MaximumEvents>MaximumEvents||budget.MaximumBoundaries>MaximumBoundaries)throw new EngineException("JOB_WORK_BUDGET","Requested limits cannot exceed host work limits.");
        if(File.Exists(Path.Combine(folder,"state.json"))){var existing=Status(id);if(existing.RequestHash!=hash)throw new EngineException("JOB_ID_CONFLICT","Job ID already names a different request.");return existing;}
        var world=WorldFactory.Create(request.Scenario);
        if(request.EndSeconds*Simulation.DecisionIntervalUs>(world.TimeLimitUs??3600_000_000L)||request.Policies.Keys.Any(t=>!world.Ships.Any(s=>s.Team==t)))
            throw new EngineException("JOB_REQUEST","Policy team or scenario horizon differs.");
        lock(gate){
            ObjectDisposedException.ThrowIf(disposed,this);
            if(!slots.Wait(0))throw new EngineException("JOB_BUSY","Two battle jobs already run on this host.");
            FileStream? lease=null;
            try{
                storage.AdmitJob(folder);lease=Lease(folder);
                if(File.Exists(Path.Combine(folder,"state.json"))){var existing=ReadState(folder);if(existing.RequestHash!=hash)throw new EngineException("JOB_ID_CONFLICT","Job ID already names a different request.");lease.Dispose();slots.Release();return existing;}
                if(Directory.EnumerateFileSystemEntries(folder).Any(p=>Path.GetFileName(p) is not ("writer.lock" or "state-access.lock")))throw new EngineException("JOB_INCOMPLETE_CREATION","Job ID contains incomplete creation evidence; choose a new ID.");
                var state=new BattleJobState(id,hash,Simulation.EngineVersion,Checkpoint.CurrentBuildHash,runtimeId,1,1,"queued",0,0){WorkBudget=budget};Current(state);
                storage.Write(Path.Combine(folder,"request.json"),request);WriteState(folder,state);
                Schedule(folder,request,state,null,lease);return state;
            }catch{lease?.Dispose();slots.Release();throw;}
        }
    }
    public BattleJobState Cancel(string id){
        var state=Status(id);if(state.Status is not ("queued" or "running"))return state;
        // Attempt-specific marker cannot cancel a subsequent explicitly resumed attempt.
        storage.Write(Path.Combine(Folder(id),"cancel-"+state.Attempt+".json"),new{state.Id,state.Attempt},true);
        return Status(id);
    }
    public BattleJobState Resume(string id,long expectedRevision){
        var folder=Folder(id);
        lock(gate){
            ObjectDisposedException.ThrowIf(disposed,this);
            if(!slots.Wait(0))throw new EngineException("JOB_BUSY","Two battle jobs already run on this host.");
            FileStream? lease=null;
            try{
                lease=Lease(folder);var state=ReadState(folder);Current(state);
                if(state.Revision!=expectedRevision)throw new EngineException("JOB_REVISION","Inspect the latest job revision before resuming.");
                if(!state.CanResume||state.Attempt>=1000)throw new EngineException("JOB_NOT_RESUMABLE","Only cancelled or interrupted jobs with a committed checkpoint can resume.");
                var request=Read<BattleJobRequest>(Path.Combine(folder,"request.json"));if(Wire.Hash(request)!=state.RequestHash||state.WorkBudget!=(request.WorkBudget??new(MaximumEvents,MaximumBoundaries)))throw new EngineException("JOB_HASH","Request or budget changed.");
                var checkpoint=LoadCheckpoint(folder,state);checkpoint.Validate(runtimeId);ValidateEventFile(folder,state);
                if(checkpoint.ScenarioHash!=Wire.Hash(request.Scenario)||Wire.Hash(checkpoint.Policies)!=Wire.Hash(request.Policies)||checkpoint.World.TimeUs!=state.TimeUs||checkpoint.World.EventSequence!=state.EventSequence)
                    throw new EngineException("JOB_HASH","Checkpoint does not match the job request and progress.");
                var origin=state;
                state=state with{Attempt=state.Attempt+1,Revision=state.Revision+1,Status="queued",CheckpointHash=null,EventsHash=null,ErrorCode=null,Recovery=null,LastObservedTimeUs=null,ControllerFaults=null,ControllerFaultsOmittedCount=0};
                // Commit the new attempt's empty suffix before exposing queued state.
                state=state with{Recovery=WriteRecoveryPoint(folder,state,checkpoint,[],CapacitorAccounting.Capture(checkpoint.World),checkpoint.World.EventSequence,checkpoint.World.TimeUs)};
                PreserveRecoveryBytes(Path.Combine(Attempt(folder,state.Attempt),"resume-origin.json"),Encoding.UTF8.GetBytes(Wire.Encode(origin)));
                WriteState(folder,state);Schedule(folder,request,state,checkpoint,lease);return state;
            }catch{lease?.Dispose();slots.Release();throw;}
        }
    }
    private void Schedule(string folder,BattleJobRequest request,BattleJobState state,Checkpoint? checkpoint,FileStream lease){
        workers.RemoveAll(t=>t.IsCompleted);
        workers.Add(Task.Run(()=>{try{Execute(folder,request,state,checkpoint);}finally{lease.Dispose();slots.Release();}}));
    }
    private void Execute(string folder,BattleJobRequest request,BattleJobState state,Checkpoint? initial){
        var controls=new Dictionary<string,IExperimentController>();var directory=Attempt(folder,state.Attempt);Simulation? sim=null;
        bool Cancelled()=>shutdown.IsCancellationRequested||File.Exists(Path.Combine(folder,"cancel-"+state.Attempt+".json"));
        void Publish(string status,string? error=null,string? checkpointHash=null,string? eventsHash=null){
            state=state with{Revision=state.Revision+1,Status=status,TimeUs=sim?.World.TimeUs??state.TimeUs,EventSequence=sim?.World.EventSequence??state.EventSequence,ErrorCode=error,CheckpointHash=checkpointHash,EventsHash=eventsHash,Recovery=status=="running"?state.Recovery:null};
            WriteState(folder,state);
        }
        try{
            Directory.CreateDirectory(directory);Current(state);
            foreach(var pair in request.Policies.OrderBy(p=>p.Key,StringComparer.Ordinal))controls.Add(pair.Key,factory(pair.Value));
            sim=new(initial?.World??WorldFactory.Create(request.Scenario),controls.ToDictionary(p=>p.Key,p=>(IController)p.Value),budget:state.WorkBudget);
            var opening=CapacitorAccounting.Capture(sim.World);var firstSequence=sim.World.EventSequence;var firstTime=sim.World.TimeUs;
            sim.RunUntil(sim.World.TimeUs);CheckFault();SaveRecovery();Publish("running");RetainRecovery(folder,state);
            while(sim.World.TimeUs<request.EndSeconds*Simulation.DecisionIntervalUs&&!Cancelled()){
                sim.RunUntil(sim.World.TimeUs+Simulation.DecisionIntervalUs);CheckFault();
                if(sim.World.TimeUs<request.EndSeconds*Simulation.DecisionIntervalUs&&sim.World.TimeUs-state.Recovery!.TimeUs>=RecoveryIntervalUs)SaveRecovery();
                Publish("running");RetainRecovery(folder,state);
            }
            Current(state);
            var cp=Checkpoint.Create(request.Scenario,sim.World,request.Policies,initial?.RunId,initial?.ParentRunId,runtimeId);cp.Validate(runtimeId);
            if(cp.EngineBuildHash!=state.BuildHash)throw new EngineException("JOB_VERSION","Engine changed before publication.");
            var eventPath=Path.Combine(directory,"events.jsonl");WriteEvents(eventPath,sim.Events);
            var encoded=Wire.Encode(cp);if(Encoding.UTF8.GetByteCount(encoded)>MaximumRequestBytes*4)throw new EngineException("JOB_CHECKPOINT_BUDGET","Checkpoint exceeds 64 MiB.");
            storage.Write(Path.Combine(directory,"checkpoint.json"),cp);
            storage.Write(Path.Combine(directory,"damage-accounting.json"),DamageAccounting.Analyze(sim.Events,firstSequence,sim.World.EventSequence,firstTime,sim.World.TimeUs));
            var closing=CapacitorAccounting.Capture(sim.World);
            storage.Write(Path.Combine(directory,"capacitor-opening.json"),opening);storage.Write(Path.Combine(directory,"capacitor-closing.json"),closing);
            storage.Write(Path.Combine(directory,"capacitor-accounting.json"),CapacitorAccounting.Analyze(opening,closing,sim.Events));
            // Workers must shut down successfully before a terminal success is published.
            foreach(var c in controls.Values)c.Dispose();controls.Clear();Current(state);
            Publish(sim.World.TimeUs==request.EndSeconds*Simulation.DecisionIntervalUs?"complete":"cancelled",checkpointHash:HashFile(Path.Combine(directory,"checkpoint.json")),eventsHash:HashFile(eventPath));
            void SaveRecovery(){
                var snapshot=Checkpoint.Create(request.Scenario,sim.World,request.Policies,initial?.RunId,initial?.ParentRunId,runtimeId);
                state=state with{Recovery=WriteRecoveryPoint(folder,state,snapshot,sim.Events,opening,firstSequence,firstTime)};
            }
            void CheckFault(){if(sim.Events.Any(e=>e.Kind=="ControllerFault"))throw new EngineException("JOB_CONTROLLER_FAULT","Controller fault invalidates this attempt.");}
        }catch(Exception e){
            // Failed attempts do not publish battle_events. Persist a bounded operator diagnostic in state instead.
            // Eight policy teams maximum; keep a byte-bounded prefix inside the existing 8KiB control document budget.
            if(e is EngineException {Code:"JOB_CONTROLLER_FAULT"}&&sim is not null)
            {
                var faults=sim.Events.Where(ev=>ev.Kind=="ControllerFault"&&ev.ScriptDiagnostic is not null).Take(8)
                    .Select(ev=>new BattleControllerFault(ev.SourceId is {Length:<=128}?ev.SourceId:null,ev.SourceId is {Length:>128},
                        ev.Sequence,ev.TimeUs,ev.ScriptDiagnostic!)).ToArray();
                var retained=new List<BattleControllerFault>();
                foreach(var fault in faults){
                    var candidate=retained.Append(fault).ToArray();
                    if(Encoding.UTF8.GetByteCount(Wire.Encode(candidate))>6144)break;
                    retained.Add(fault);
                }
                state=state with{ControllerFaults=retained,ControllerFaultsOmittedCount=faults.Length-retained.Count};
            }
            try{storage.Write(Path.Combine(directory,"failure.json"),new{code=e is EngineException engine?engine.Code:"JOB_FAILURE",exception=e.GetType().Name,message=e.Message,stack=e.StackTrace});}catch(Exception failure)when(failure is IOException or UnauthorizedAccessException or EngineException){}
            try{Publish("failed",e is EngineException engine?engine.Code:e is IOException or UnauthorizedAccessException?"JOB_STORAGE_IO":"JOB_FAILURE");}catch(Exception failure)when(failure is IOException or UnauthorizedAccessException){/* Readers detect an abandoned writer lease as interrupted. */}
        }finally{foreach(var c in controls.Values){try{c.Dispose();}catch{}}}
    }
    private static Checkpoint LoadCheckpoint(string folder,BattleJobState state){
        var path=Path.Combine(PublishedDirectory(folder,state),"checkpoint.json");
        if(state.CheckpointHash is null||!File.Exists(path)||new FileInfo(path).Length>MaximumRequestBytes*4||HashFile(path)!=state.CheckpointHash)throw new EngineException("JOB_HASH","Checkpoint changed or unavailable.");
        return Read<Checkpoint>(path,MaximumRequestBytes*4);
    }
    public Checkpoint CheckpointResult(string id){
        var state=Status(id);Current(state);if(state.Status is not ("complete" or "cancelled")&&!state.CanResume)throw new EngineException("JOB_RESULT_UNAVAILABLE","Only committed complete, cancelled or interrupted snapshots have results.");
        var folder=Folder(id);var cp=LoadCheckpoint(folder,state);cp.Validate(runtimeId);ValidateEventFile(folder,state);
        var request=Read<BattleJobRequest>(Path.Combine(folder,"request.json"));
        if(Wire.Hash(request)!=state.RequestHash||state.WorkBudget!=(request.WorkBudget??new(MaximumEvents,MaximumBoundaries))||cp.ScenarioHash!=Wire.Hash(request.Scenario)||Wire.Hash(cp.Policies)!=Wire.Hash(request.Policies)
            ||cp.World.TimeUs!=state.TimeUs||cp.World.EventSequence!=state.EventSequence||state.Complete&&cp.World.TimeUs!=request.EndSeconds*Simulation.DecisionIntervalUs)
            throw new EngineException("JOB_HASH","Published checkpoint does not match the request, progress or completion horizon.");
        return cp;
    }
    public BattleEventPage Events(string id,int offset=0,int limit=100){
        if(offset<0||offset>MaximumEvents||limit is <1 or >200)throw new EngineException("JOB_PAGE","Offset 0..100000 and limit 1..200 required.");
        var state=Status(id);Current(state);if(state.Status is not ("complete" or "cancelled")&&!state.CanResume)throw new EngineException("JOB_RESULT_UNAVAILABLE","Attempt is not published.");
        var path=ValidateEventFile(Folder(id),state);
        var lines=File.ReadLines(path).Skip(offset).Take(limit+1).ToArray();var items=new List<CombatEvent>();var bytes=0;
        foreach(var line in lines.Take(limit)){bytes+=Encoding.UTF8.GetByteCount(line);if(bytes>4*1024*1024)throw new EngineException("JOB_PAGE_BUDGET","Page exceeds 4 MiB; request fewer events.");items.Add(Wire.Parse<CombatEvent>(line));}
        return new(state.Attempt,offset,offset+items.Count,lines.Length>limit,items);
    }
    public async ValueTask DisposeAsync(){
        Task[] pending;lock(gate){if(disposed)return;disposed=true;shutdown.Cancel();pending=workers.ToArray();}
        await Task.WhenAll(pending);shutdown.Dispose();slots.Dispose();
    }
}
