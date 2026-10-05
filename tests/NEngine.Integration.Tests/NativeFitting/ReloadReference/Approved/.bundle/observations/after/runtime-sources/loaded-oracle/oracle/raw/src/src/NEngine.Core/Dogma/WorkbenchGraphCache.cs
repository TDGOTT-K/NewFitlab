using System.Runtime.CompilerServices;
using System.Text.Json;
using NEngine.Core.Data;
namespace NEngine.Core.Dogma;
// Source-owned compiled snapshots. Public results are detached; graph consumers take owned copies.
internal sealed class WorkbenchGraphCache
{
 static readonly ConditionalWeakTable<SdeStore,WorkbenchGraphCache> Stores=new();
 static readonly JsonSerializerOptions Compact=new(Wire.Json){WriteIndented=false};
 readonly object gate=new();
 readonly Dictionary<string,(byte[] Analysis,DogmaGraph? Graph,long Size,LinkedListNode<string> Node)> entries=[];
 readonly LinkedList<string> recent=new();long bytes;
 internal static WorkbenchGraphCache For(SdeStore store)=>Stores.GetValue(store,_=>new());
 internal (EveFitAnalysis Analysis,DogmaGraph? Graph) Get(string key,Func<(EveFitAnalysis,DogmaGraph?)> build){
  lock(gate){if(entries.TryGetValue(key,out var hit)){recent.Remove(hit.Node);recent.AddLast(hit.Node);return (JsonSerializer.Deserialize<EveFitAnalysis>(hit.Analysis,Wire.Json)!,hit.Graph);}}
  var (analysis,graph)=build();var encoded=JsonSerializer.SerializeToUtf8Bytes(analysis,Compact);
  var size=encoded.Length+(graph is null?0:graph.Items.Sum(i=>i.Attributes.Count*96L+i.RequiredSkills.Count*48L)+graph.Modifiers.Count*192L+graph.Definitions.Count*160L);
  if(size>32*1024*1024)return (analysis,graph);
  lock(gate){
   if(!entries.ContainsKey(key)){
    while(entries.Count>=8||bytes+size>32*1024*1024){var first=recent.First!;bytes-=entries[first.Value].Size;entries.Remove(first.Value);recent.RemoveFirst();}
    entries.Add(key,(encoded,graph,size,recent.AddLast(key)));bytes+=size;
   }
  }
  return (analysis,graph);
 }
}
