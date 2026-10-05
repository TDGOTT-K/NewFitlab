using System.Text;

namespace NEngine.Core.Jobs;

public sealed record BattleStorageLimits(long MaximumBytes=1_073_741_824,int MaximumJobs=128)
{
    public string Version { get; init; }="battle-storage-quota-v1";
}
public sealed record BattleStorageUsage(BattleStorageLimits Limits,int Jobs,long PayloadBytes,long ControlBytes,long ReservedControlBytes,long AvailablePayloadBytes);

/// <summary>Shared-directory logical byte quota. Reserve control space so output exhaustion can still publish failure.</summary>
public sealed class BattleStorage
{
    public const long ControlReservePerJob=1_048_576;
    public const long RootControlReserve=4096;
    private readonly string root;
    public BattleStorageLimits Limits { get; }
    public BattleStorage(string directory,BattleStorageLimits? limits=null){
        root=Path.GetFullPath(directory);Directory.CreateDirectory(root);
        if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new EngineException("JOB_STORAGE_LINK","Quota root cannot be a link.");
        using var lease=Acquire();var path=Path.Combine(root,"quota.json");
        if(File.Exists(path)){
            if(new FileInfo(path).Length>RootControlReserve)throw new EngineException("JOB_STORAGE_CONFIG","Oversized quota configuration.");
            Limits=Wire.Read<BattleStorageLimits>(path);Validate(Limits);
            if(limits is not null&&limits!=Limits)throw new EngineException("JOB_STORAGE_CONFIG","All hosts sharing a job directory must use its persisted quota.");
        }else{
            Limits=limits??new();Validate(Limits);Wire.Write(path,Limits);
        }
    }
    private static void Validate(BattleStorageLimits limits){
        if(limits is null||limits.Version!="battle-storage-quota-v1"||limits.MaximumJobs is <1 or >1024
            ||limits.MaximumBytes<RootControlReserve+ControlReservePerJob||limits.MaximumBytes>16L*1024*1024*1024)
            throw new EngineException("JOB_STORAGE_CONFIG","Quota needs 1..1024 jobs and bounded bytes sufficient for one job control reserve (up to 16 GiB).");
    }
    private FileStream Acquire(){
        for(var i=0;;i++)try{return new(Path.Combine(root,"quota.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
        catch(IOException)when(i<500){Thread.Sleep(10);}
    }
    private string Relative(string path){
        var relative=Path.GetRelativePath(root,Path.GetFullPath(path));
        if(relative==".."||relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)||Path.IsPathRooted(relative))
            throw new EngineException("JOB_STORAGE_PATH","Output must remain in the quota directory.");
        return relative;
    }
    private static bool Control(string relative){
        var parts=relative.Split(Path.DirectorySeparatorChar);
        if(parts.Length==1)return parts[0] is "quota.json" or "quota.lock"||parts[0].StartsWith("quota.json.tmp-",StringComparison.Ordinal);
        if(parts.Length!=2||!parts[0].StartsWith("job-",StringComparison.Ordinal))return false;
        var name=parts[1];return name is "state.json" or "writer.lock" or "state-access.lock"||name.StartsWith("state.json.tmp-",StringComparison.Ordinal)
            ||name.StartsWith("cancel-",StringComparison.Ordinal)&&(name.EndsWith(".json",StringComparison.Ordinal)||name.Contains(".json.tmp-",StringComparison.Ordinal));
    }
    private BattleStorageUsage Scan(){
        long payload=0,control=0;var jobs=0;var pending=new Stack<string>();pending.Push(root);
        while(pending.TryPop(out var directory))foreach(var entry in Directory.EnumerateFileSystemEntries(directory)){
            var attributes=File.GetAttributes(entry);
            if((attributes&FileAttributes.ReparsePoint)!=0)throw new EngineException("JOB_STORAGE_LINK","Linked entries cannot participate in job quota accounting.");
            if((attributes&FileAttributes.Directory)!=0){if(directory==root&&Path.GetFileName(entry).StartsWith("job-",StringComparison.Ordinal))jobs++;pending.Push(entry);}
            else{var length=new FileInfo(entry).Length;if(Control(Relative(entry)))control=checked(control+length);else payload=checked(payload+length);}
        }
        var reserve=checked(RootControlReserve+jobs*ControlReservePerJob);
        return new(Limits,jobs,payload,control,reserve,Math.Max(0,Limits.MaximumBytes-reserve-payload));
    }
    public BattleStorageUsage Usage(){using var lease=Acquire();return Scan();}
    private long SafeDirectoryBytes(string directory){
        var relative=Relative(directory);var ancestor=root;
        foreach(var part in relative.Split(Path.DirectorySeparatorChar)){
            ancestor=Path.Combine(ancestor,part);
            if((File.GetAttributes(ancestor)&FileAttributes.ReparsePoint)!=0)throw new EngineException("JOB_STORAGE_LINK","Refuse linked storage ancestor.");
        }
        if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)throw new EngineException("JOB_STORAGE_LINK","Refuse linked storage.");
        long bytes=0;
        foreach(var entry in Directory.EnumerateFileSystemEntries(directory)){
            var attributes=File.GetAttributes(entry);
            if((attributes&FileAttributes.ReparsePoint)!=0)throw new EngineException("JOB_STORAGE_LINK","Refuse linked storage.");
            bytes+=attributes.HasFlag(FileAttributes.Directory)?SafeDirectoryBytes(entry):new FileInfo(entry).Length;
        }
        return bytes;
    }
    public long DirectoryBytes(string directory){using var lease=Acquire();return SafeDirectoryBytes(directory);}
    public long RemoveDirectories(IReadOnlyList<string> directories,bool dryRun){
        using var lease=Acquire();long bytes=0;
        foreach(var path in directories){
            var relative=Relative(path);var parts=relative.Split(Path.DirectorySeparatorChar);
            if(parts.Length!=3||!parts[0].StartsWith("job-",StringComparison.Ordinal)||!parts[1].StartsWith("attempt-",StringComparison.Ordinal)||!parts[2].StartsWith("recovery-",StringComparison.Ordinal))
                throw new EngineException("JOB_STORAGE_PATH","Only selected recovery directories may be compacted.");
            bytes+=SafeDirectoryBytes(path);
        }
        if(!dryRun)foreach(var path in directories)Directory.Delete(path,true);
        return bytes;
    }
    public void AdmitJob(string directory){
        var relative=Relative(directory);
        if(relative.Contains(Path.DirectorySeparatorChar)||!relative.StartsWith("job-",StringComparison.Ordinal))throw new EngineException("JOB_STORAGE_PATH","A direct job directory is required.");
        using var lease=Acquire();var usage=Scan();
        if(Directory.Exists(directory))return;
        if(usage.Jobs>=Limits.MaximumJobs)throw new EngineException("JOB_STORAGE_JOB_LIMIT","The shared directory job count limit is reached; existing results are preserved.");
        if(usage.PayloadBytes+usage.ReservedControlBytes+ControlReservePerJob>Limits.MaximumBytes)throw new EngineException("JOB_STORAGE_QUOTA","Insufficient shared quota for another job control reserve.");
        Directory.CreateDirectory(directory);
    }
    public void Write<T>(string path,T value,bool control=false)=>WriteBytes(path,Encoding.UTF8.GetBytes(Wire.Encode(value)),control);
    public void WriteBytes(string path,byte[] bytes,bool control=false){
        var relative=Relative(path);
        if(!relative.StartsWith("job-",StringComparison.Ordinal)||control!=Control(relative))throw new EngineException("JOB_STORAGE_PATH","Payload and control paths must be classified explicitly.");
        if(control&&bytes.Length>(Path.GetFileName(path)=="state.json"?8192:512))throw new EngineException("JOB_STORAGE_CONTROL","Control document exceeds its reserved size.");
        using var lease=Acquire();var usage=Scan();
        var parts=relative.Split(Path.DirectorySeparatorChar);
        if(parts.Length<2||!Directory.Exists(Path.Combine(root,parts[0])))throw new EngineException("JOB_STORAGE_PATH","Admit the job directory before writing any output.");
        if(control){if(usage.ControlBytes+bytes.LongLength>usage.ReservedControlBytes)throw new EngineException("JOB_STORAGE_CONTROL","Reserved control space is exhausted.");}
        else if(usage.PayloadBytes+usage.ReservedControlBytes+bytes.LongLength>Limits.MaximumBytes)
            throw new EngineException("JOB_STORAGE_QUOTA","Shared job quota is exhausted; retained attempts and temporary files remain charged.");
        // Count the complete temporary file while the previous destination still exists.
        var temp=path+".tmp-"+Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try{File.WriteAllBytes(temp,bytes);File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
