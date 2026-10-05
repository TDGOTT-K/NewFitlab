using System.Text;
using System.Text.Json;

namespace NEngine.Core.Jobs;

public sealed partial class BattleJobs
{
    public const long RecoveryIntervalUs=10_000_000;
    private static string RecoveryDirectory(string folder,int attempt,int generation){
        if(generation is <1 or >361)throw new EngineException("JOB_RECOVERY","Invalid recovery generation.");
        return Path.Combine(Attempt(folder,attempt),"recovery-"+generation.ToString("D4",System.Globalization.CultureInfo.InvariantCulture));
    }
    private static string PublishedDirectory(string folder,BattleJobState state)=>state.Status=="interrupted"&&state.Recovery is not null
        ?RecoveryDirectory(folder,state.Attempt,state.Recovery.Generation):Attempt(folder,state.Attempt);
    private void WriteEvents(string path,IEnumerable<CombatEvent> events,bool preserve=false){
        long bytes=0;
        using var stream=new MemoryStream();
        using(var writer=new StreamWriter(stream,new UTF8Encoding(false),leaveOpen:true)){
            foreach(var e in events){var line=JsonSerializer.Serialize(e,Compact);bytes+=Encoding.UTF8.GetByteCount(line)+2;
                if(bytes>MaximumEventBytes)throw new EngineException("JOB_EVENT_BUDGET","Event output exceeds 64 MiB.");writer.WriteLine(line);}
        }
        if(preserve)PreserveRecoveryBytes(path,stream.ToArray());else storage.WriteBytes(path,stream.ToArray());
    }
    private BattleRecoveryPoint WriteRecoveryPoint(string folder,BattleJobState state,Checkpoint snapshot,IReadOnlyList<CombatEvent> events,
        CapacitorLedgerSnapshot opening,long firstSequence,long firstTime){
        Current(state);snapshot.Validate(runtimeId);
        if(snapshot.EngineBuildHash!=state.BuildHash)throw new EngineException("JOB_VERSION","Recovery snapshot build differs.");
        var generation=(state.Recovery?.Generation??0)+1;
        var target=RecoveryDirectory(folder,state.Attempt,generation);
        if(Encoding.UTF8.GetByteCount(Wire.Encode(snapshot))>MaximumRequestBytes*4)throw new EngineException("JOB_CHECKPOINT_BUDGET","Recovery checkpoint exceeds 64 MiB.");
        // A failed resume admission can leave a partial bootstrap directory. Reuse only
        // byte-identical documents; never overwrite conflicting recovery evidence.
        WriteEvents(Path.Combine(target,"events.jsonl"),events,preserve:true);
        Document("checkpoint.json",snapshot);
        var closing=CapacitorAccounting.Capture(snapshot.World);
        Document("capacitor-opening.json",opening);Document("capacitor-closing.json",closing);
        Document("capacitor-accounting.json",CapacitorAccounting.Analyze(opening,closing,events));
        Document("damage-accounting.json",DamageAccounting.Analyze(events,firstSequence,snapshot.World.EventSequence,firstTime,snapshot.World.TimeUs));
        Current(state);
        return new(generation,snapshot.World.TimeUs,snapshot.World.EventSequence,firstSequence,
            HashFile(Path.Combine(target,"checkpoint.json")),HashFile(Path.Combine(target,"events.jsonl")));
        void Document<T>(string name,T value)=>PreserveRecoveryBytes(Path.Combine(target,name),Encoding.UTF8.GetBytes(Wire.Encode(value)));
    }
    private void PreserveRecoveryBytes(string path,byte[] bytes){
        if(File.Exists(path)){
            if(new FileInfo(path).Length!=bytes.Length||!File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))
                throw new EngineException("JOB_RECOVERY_CONFLICT","Existing recovery evidence differs; it cannot be overwritten.");
        }else storage.WriteBytes(path,bytes);
    }
    private static string ValidateEventFile(string folder,BattleJobState state){
        var path=Path.Combine(PublishedDirectory(folder,state),"events.jsonl");
        if(state.EventsHash is null||!File.Exists(path)||new FileInfo(path).Length>MaximumEventBytes||HashFile(path)!=state.EventsHash)
            throw new EngineException("JOB_HASH","Event log changed or unavailable.");
        if(state.Status=="interrupted"){
            var point=state.Recovery??throw new EngineException("JOB_RECOVERY","Missing committed recovery point.");
            if(point.TimeUs!=state.TimeUs||point.EventSequence!=state.EventSequence||point.CheckpointHash!=state.CheckpointHash||point.EventsHash!=state.EventsHash)
                throw new EngineException("JOB_RECOVERY","Recovery point and state disagree.");
            var sequence=point.FirstEventSequence;long time=-1;
            foreach(var line in File.ReadLines(path)){
                var e=Wire.Parse<CombatEvent>(line);
                if(e.Sequence!=++sequence||e.TimeUs<time||e.TimeUs>point.TimeUs)throw new EngineException("JOB_RECOVERY","Recovery event prefix is not contiguous.");
                time=e.TimeUs;
            }
            if(sequence!=point.EventSequence)throw new EngineException("JOB_RECOVERY","Recovery event prefix does not reach its checkpoint.");
        }
        return path;
    }
}
