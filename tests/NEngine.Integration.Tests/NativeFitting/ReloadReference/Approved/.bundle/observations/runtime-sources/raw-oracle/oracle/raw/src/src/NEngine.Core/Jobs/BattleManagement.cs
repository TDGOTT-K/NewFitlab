namespace NEngine.Core.Jobs;

public sealed record BattleJobEntry(string Id,string State,long? Revision,int? Attempt,long? TimeUs,long Bytes,string? ErrorCode);
public sealed record BattleJobPage(IReadOnlyList<BattleJobEntry> Items,string? NextAfterId,BattleStorageUsage Storage);
public sealed record BattleCompactResult(string JobId,long Revision,bool DryRun,int Directories,long ReclaimableBytes,long ReclaimedBytes,string Policy);
public sealed record BattleManifestShip(string Id,string Team,Vec3 Position,Vec3 Velocity);
public sealed record BattleJobManifest(BattleJobState Job,string ScenarioHash,string PoliciesHash,int EndSeconds,ulong Seed,string Profile,IReadOnlyList<BattleManifestShip> Ships);

public sealed partial class BattleJobs
{
    public BattleJobPage List(string? afterId=null,int limit=20){
        if(limit is <1 or >100)throw new EngineException("JOB_PAGE","Limit must be 1..100.");
        if(afterId is not null)_=Folder(afterId);
        var ids=Directory.GetDirectories(root,"job-*").Select(Path.GetFileName).Select(n=>n![4..])
            .Where(id=>IdPattern().IsMatch(id)&&(afterId is null||string.CompareOrdinal(id,afterId)>0)).Order(StringComparer.Ordinal).Take(limit+1).ToArray();
        var rows=new List<BattleJobEntry>();
        foreach(var id in ids.Take(limit)){
            var bytes=storage.DirectoryBytes(Folder(id));
            try{var s=Status(id);rows.Add(new(id,s.Status,s.Revision,s.Attempt,s.TimeUs,bytes,s.ErrorCode));}
            catch(Exception e)when(e is EngineException or IOException or System.Text.Json.JsonException){rows.Add(new(id,"unavailable",null,null,null,bytes,e is EngineException ee?ee.Code:"JOB_UNREADABLE"));}
        }
        return new(rows,ids.Length>limit?rows[^1].Id:null,storage.Usage());
    }
    public BattleJobManifest Manifest(string id){
        var state=Status(id);var request=Read<BattleJobRequest>(Path.Combine(Folder(id),"request.json"));
        if(Wire.Hash(request)!=state.RequestHash)throw new EngineException("JOB_HASH","Request does not match job identity.");
        return new(state,Wire.Hash(request.Scenario),Wire.Hash(request.Policies),request.EndSeconds,request.Scenario.Seed,request.Scenario.Profile,
            request.Scenario.Ships.Select(s=>new BattleManifestShip(s.Id,s.Team,s.Position,s.Velocity)).ToArray());
    }
    // Called only after the new recovery reference has been atomically published.
    // Retain the current and previous generation, including any uncommitted later evidence.
    private string[] ObsoleteRecovery(string folder,BattleJobState state,bool terminalCleanup){
        var attempt=Attempt(folder,state.Attempt);
        if(!Directory.Exists(attempt))return [];
        var all=Directory.GetDirectories(attempt,"recovery-*").Where(d=>int.TryParse(Path.GetFileName(d)[9..],out _)).ToArray();
        if(terminalCleanup&&state.Status is "complete" or "cancelled"){
            // A final snapshot is the replacement authority. Never discard recovery if it is corrupt.
            if(state.CheckpointHash is null||state.EventsHash is null||HashFile(Path.Combine(attempt,"checkpoint.json"))!=state.CheckpointHash
                ||HashFile(Path.Combine(attempt,"events.jsonl"))!=state.EventsHash)throw new EngineException("JOB_HASH","Final snapshot must be valid before compacting its recovery generations.");
            return all;
        }
        if(terminalCleanup&&state.Status=="failed")return all; // Failed jobs have no published resumable result.
        if(state.Recovery is not {} point)return [];
        return all.Where(d=>int.Parse(Path.GetFileName(d)[9..])<point.Generation-1).ToArray();
    }
    private void RetainRecovery(string folder,BattleJobState state){
        try{storage.RemoveDirectories(ObsoleteRecovery(folder,state,false),false);}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){/* Retention failure must not relabel a valid run as combat failure. */}
    }
    public BattleCompactResult CompactRecovery(string id,long expectedRevision,bool dryRun=true){
        var folder=Folder(id);var before=Status(id);
        if(before.Status is "queued" or "running")throw new EngineException("JOB_ACTIVE","Wait or cancel before explicit compaction.");
        using var lease=Lease(folder);var state=ReadState(folder);
        if(state.Revision!=expectedRevision)throw new EngineException("JOB_REVISION","Job changed; inspect and preview compaction again.");
        if(state.Status is "queued" or "running")throw new EngineException("JOB_ACTIVE","Active job cannot be compacted.");
        var paths=ObsoleteRecovery(folder,state,true);var bytes=storage.RemoveDirectories(paths,dryRun);
        return new(id,state.Revision,dryRun,paths.Length,bytes,dryRun?0:bytes,
            "completed/cancelled: verified final result retained; failed: request/state/failure retained; interrupted: latest two committed recovery generations retained; older attempts untouched");
    }
}
