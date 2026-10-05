# T174冻结公开入口最短源码窗口

以下窗口与完整SHA已按原raw字节逐项核；只作有界阅读，不替代完整编译/运行身份。
它们不是捕获、manifest批准或源码门控例外，完整源码由T174合法独立bundle封存。

## oracle/raw/src/src/NEngine.Core/Dogma/EveFitting.cs

Full-file SHA256: e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16

Window 172-177

~~~csharp
    public EveFitAnalysis Analyze(EveFitRequest request,EveMetricContext? metricContext=null)
    {
        // Semantic errors must precede JSON cache-key serialization (which rejects NaN/Infinity).
        // Keep the original context/key: normalizing the key would change valid cache and selection identities.
        _=metricContext?.Normalize();
        if(!useAnalysisCache)return AnalyzeCore(request,metricContext,null);
~~~

Window 236-237

~~~csharp
    public EveCompiledFit Compile(EveFitRequest request,EveMetricContext? metricContext=null)
        =>CompileCore(request,metricContext,false);
~~~

Window 253-257

~~~csharp
        DogmaGraph? graph=null;
        var analysis=AnalyzeCore(request,metricContext,g=>graph=g);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||!allowResourceOverflow&&analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
            throw new EngineException("EVE_COMPILE_COVERAGE","Only admitted, resource-valid fixed fitting graphs can be compiled.");
        return new(graph!,analysis,new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,RuleVersion));
~~~

Window 847-852

~~~csharp
        double Read(string item,int attr,int? expectedUnit)
        {
            var trace=evaluator.Evaluate(item,attr);
            if (trace.UnitId!=expectedUnit) throw new EngineException("EVE_UNIT",trace.Key);
            return trace.Value;
        }
~~~

Window 913-923

~~~csharp
        var maximumDrones=Read("pilot",352,null);
        if(maximumDrones<0||maximumDrones!=Math.Truncate(maximumDrones))throw new EngineException("EVE_DRONE_COUNT","Integral nonnegative drone control limit required.");
        foreach(var row in new[]{new ResourceUsage("droneBay","m3",result.DroneEntities.Values.Sum(d=>d.VolumeCubicMeters),Read("ship",283,9)),
            new ResourceUsage("droneBandwidth","Mbit/s",result.DroneEntities.Values.Where(d=>d.Deployed).Sum(d=>d.BandwidthMegabitsPerSecond),Read("ship",1271,128)),
            new ResourceUsage("activeDrones","count",result.DroneEntities.Values.Count(d=>d.Deployed),maximumDrones)}){
            if(!double.IsFinite(row.Used)||!double.IsFinite(row.Capacity)||row.Used<0||row.Capacity<0)throw new EngineException("EVE_DRONE_VALUE",row.Id);
            result.Resources.Add(row);if(!row.WithinCapacity)result.Errors.Add(new("DRONE_LIMIT_EXCEEDED",row.Id){Details=new("/drones",request.ShipTypeId,ResourceId:row.Id,Used:row.Used,Limit:row.Capacity)});
        }
        var controlDistance=Read("pilot",458,1);
        if(!double.IsFinite(controlDistance)||controlDistance<0||controlDistance>1e9)throw new EngineException("EVE_DRONE_CONTROL_RANGE","Finite bounded native drone control distance required.");
        result.DroneBay=new(Read("ship",283,9),Read("ship",1271,128),checked((int)maximumDrones),controlDistance);
~~~

## oracle/raw/src/src/NEngine.Core/Dogma/EveCharacter.cs

Full-file SHA256: 609019e6db0309179b9cb8b6f8efcfb96a58b32384b3dfb34e0f09a3fac1e375

Window 1-15

~~~csharp
using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public static class EveCharacter
{
    public const int TypeId=EveTargetCounts.CharacterTypeId;
    public static DogmaValue Base(SdeStore store,DogmaGraph graph,int attribute){
        if(attribute is not (1267 or 1277 or 458)||!graph.Definitions.TryGetValue(attribute,out var definition)||definition.UnitId!=(attribute==458?1:(int?)null)||store.Read("types",TypeId).GetProperty("groupID").GetInt32()!=1)
            throw new EngineException("EVE_CHARACTER_ATTRIBUTE","Pinned generic character and admitted attribute definition required.");
        var rows=SdeCompiler.Array(store.Read("typeDogma",TypeId),"dogmaAttributes").Where(a=>SdeCompiler.Integer(a,"attributeID")==attribute).ToArray();
        if(rows.Length!=1||!rows[0].GetProperty("value").TryGetDouble(out var value)||!double.IsFinite(value)||value<=0)throw new EngineException("EVE_CHARACTER_ATTRIBUTE","Explicit positive generic character attribute required.");
        return new(value,$"sde_character_type_{TypeId}/{attribute}");
    }
}
~~~

## oracle/raw/src/src/NEngine.Core/Dogma/EveDroneInputs.cs

Full-file SHA256: f1b7966647e910012ee07df1e3d9901d42c4559ef3340aff978129c6fce4fff4

Window 5-5

~~~csharp
public sealed record EveDroneBayProjection(double CapacityCubicMeters,double BandwidthMegabitsPerSecond,int MaximumActive,double ControlRangeMeters);
~~~
