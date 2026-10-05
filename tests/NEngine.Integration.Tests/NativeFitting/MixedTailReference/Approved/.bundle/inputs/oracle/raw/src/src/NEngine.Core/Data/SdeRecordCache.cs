using System.Text.Json;

namespace NEngine.Core.Data;

public sealed record SdeCacheOptions(int MaximumEntries=16384,long MaximumPayloadBytes=64*1024*1024);
public sealed record SdeCacheStatistics(long Hits,long Misses,long Loads,long LoadFailures,long CoalescedReads,long Evictions,long AdmissionBypasses,
    int Entries,long RetainedPayloadBytes,int PendingLoads,int MaximumEntries,long MaximumPayloadBytes);
internal sealed record SdeCachedRecord(JsonElement Row,int PayloadBytes);

/// <summary>Bounded retained payload; loaders run outside the lock and overlapping reads share one load.</summary>
internal sealed class SdeRecordCache
{
    private readonly object gate=new();
    private readonly SdeCacheOptions options;
    private readonly Dictionary<(string,int),(SdeCachedRecord Record,LinkedListNode<(string,int)> Node)> entries=[];
    private readonly LinkedList<(string,int)> recent=new();
    private readonly Dictionary<(string,int),Lazy<SdeCachedRecord>> pending=[];
    private long hits,misses,loads,failures,coalesced,evictions,bypasses,payloadBytes;
    public SdeRecordCache(SdeCacheOptions options)
    {
        if(options.MaximumEntries is <0 or >100000||options.MaximumPayloadBytes<0||options.MaximumPayloadBytes>1024L*1024*1024
            ||(options.MaximumEntries==0)!=(options.MaximumPayloadBytes==0))
            throw new EngineException("SDE_CACHE_OPTIONS","Use positive bounded entry/payload limits, or zero for both to disable retention.");
        this.options=options;
    }
    public SdeCacheStatistics Statistics
    {get{lock(gate)return new(hits,misses,loads,failures,coalesced,evictions,bypasses,entries.Count,payloadBytes,pending.Count,options.MaximumEntries,options.MaximumPayloadBytes);}}
    private void Touch(LinkedListNode<(string,int)> node){recent.Remove(node);recent.AddLast(node);}
    public JsonElement Read((string,int) key,Func<SdeCachedRecord> loader)
    {
        Lazy<SdeCachedRecord> ticket;
        lock(gate){
            if(entries.TryGetValue(key,out var hit)){hits++;Touch(hit.Node);return hit.Record.Row;}
            misses++;
            if(pending.TryGetValue(key,out var existing)){coalesced++;ticket=existing;}
            else{
                ticket=new(()=>{
                    lock(gate)loads++;
                    try{return loader();}catch{lock(gate)failures++;throw;}
                },LazyThreadSafetyMode.ExecutionAndPublication);
                pending.Add(key,ticket);
            }
        }
        SdeCachedRecord loaded;
        try{loaded=ticket.Value;}
        catch{
            lock(gate)if(pending.TryGetValue(key,out var current)&&ReferenceEquals(current,ticket))pending.Remove(key);
            throw;
        }
        lock(gate){
            var owns=pending.TryGetValue(key,out var current)&&ReferenceEquals(current,ticket);
            if(owns)pending.Remove(key);
            if(entries.TryGetValue(key,out var hit)){Touch(hit.Node);return hit.Record.Row;}
            if(options.MaximumEntries==0||loaded.PayloadBytes>options.MaximumPayloadBytes){if(owns)bypasses++;return loaded.Row;}
            while(entries.Count>=options.MaximumEntries||payloadBytes+loaded.PayloadBytes>options.MaximumPayloadBytes){
                var oldest=recent.First!;var old=entries[oldest.Value];payloadBytes-=old.Record.PayloadBytes;entries.Remove(oldest.Value);recent.RemoveFirst();evictions++;
            }
            var node=recent.AddLast(key);entries.Add(key,(loaded,node));payloadBytes+=loaded.PayloadBytes;return loaded.Row;
        }
    }
}
