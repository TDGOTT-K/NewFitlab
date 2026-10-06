using System.Runtime.CompilerServices;
using System.Text.Json;
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

/// <summary>Bounded source-owned memoization. Cached bytes cannot be mutated by callers.</summary>
internal sealed class EveAnalysisCache
{
    private static readonly ConditionalWeakTable<SdeStore,EveAnalysisCache> Stores=new();
    private static readonly JsonSerializerOptions Compact=new(Wire.Json){WriteIndented=false};
    private readonly object gate=new();
    private readonly Dictionary<string,(byte[] Bytes,LinkedListNode<string> Node)> entries=[];
    private readonly LinkedList<string> recent=new();
    private long size;
    internal static EveAnalysisCache For(SdeStore store)=>Stores.GetValue(store,_=>new());
    internal EveFitAnalysis Get(string key,Func<EveFitAnalysis> calculate){
        byte[]? found=null;
        lock(gate){
            if(entries.TryGetValue(key,out var hit)){recent.Remove(hit.Node);recent.AddLast(hit.Node);found=hit.Bytes;}
        }
        if(found is not null)return JsonSerializer.Deserialize<EveFitAnalysis>(found,Wire.Json)!;
        var result=calculate();
        var bytes=JsonSerializer.SerializeToUtf8Bytes(result,Compact);
        if(bytes.Length>48*1024*1024)return result;
        lock(gate){
            if(entries.ContainsKey(key))return result;
            while(entries.Count>=24||size+bytes.Length>48*1024*1024){
                var oldest=recent.First!;size-=entries[oldest.Value].Bytes.Length;entries.Remove(oldest.Value);recent.RemoveFirst();
            }
            entries.Add(key,(bytes,recent.AddLast(key)));size+=bytes.Length;
        }
        return result;
    }
}
