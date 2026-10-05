using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveStasisProbeInput(string ModuleId,int ModuleTypeId,int ProbeTypeId,int MagazineCapacity,
    long CycleUs,long ReloadUs,long WarningUs,long DurationUs,double RadiusMeters,double SpeedPercent,double CapacitorCostGJ,double ChargeVolumeM3,
    IReadOnlyDictionary<string,DogmaTrace> Inputs)
{
    public LayeredDefense Defense {get;init;}=null!;
    public double SignatureRadiusMeters {get;init;}
}

public static class EveStasisProbe
{
    public static EveStasisProbeInput Read(DogmaGraph graph,string moduleId){
        var module=graph.Items.SingleOrDefault(i=>i.Id=="module."+moduleId);var charge=graph.Items.SingleOrDefault(i=>i.Id==module?.OtherId);
        if(module is null||module.CategoryId!=7||module.GroupId!=589||!module.Online||module.Overheated||charge is null||charge.CategoryId!=8||charge.GroupId!=4088||charge.OtherId!=module.Id)
            throw new EngineException("STASIS_PROBE_SOURCE","Cold online native sphere launcher and fixed stasis probe required.");
        EveDeployedProbeLoading.ValidateHull(graph,module,graph.Items.Single(i=>i.Id=="ship"));
        var eval=new DogmaEvaluator(graph);var traces=new Dictionary<string,DogmaTrace>(StringComparer.Ordinal);
        double Read(DogmaItem item,int id,int? unit,bool allowDefault=false){
            if(!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=unit||!allowDefault&&!item.Attributes.ContainsKey(id))throw new EngineException("STASIS_PROBE_ATTRIBUTE","Native parameter and expected unit required: "+item.Id+"/"+id);
            var t=eval.Evaluate(item.Id,id);if(!double.IsFinite(t.Value)||id!=20&&t.Value<0)throw new EngineException("STASIS_PROBE_ATTRIBUTE","Finite sourced parameter required.");traces.Add(t.Key,t);return t.Value;
        }
        long Time(DogmaItem item,int id){var value=Read(item,id,101);if(value is <=0 or >3600000)throw new EngineException("STASIS_PROBE_CLOCK","Positive bounded native clock required.");return checked((long)Math.Round(value*1000));}
        var capacity=Read(module,38,9);var volume=Read(charge,161,9);var cycle=Time(module,51);var reload=Time(module,1795);
        var warning=Time(charge,2262);var duration=Time(charge,2280);var radius=Read(charge,2279,1);var percent=Read(charge,20,124);var cost=Read(module,6,114,true);
        if(radius is <=0 or >1e9||percent is <=-100 or >=0||Read(charge,2138,119)!=2115||Read(module,56,null)!=1||Read(charge,137,115)!=589
            ||!EveWeaponBaseline.ChargeGroupAttributeIds.Any(id=>module.Attributes.TryGetValue(id,out var a)&&a.Value==4088))throw new EngineException("STASIS_PROBE_SOURCE","Compatible single probe and sourced web receiver required.");
        var body=EveProbeDefense.Read((id,unit,allowDefault)=>Read(charge,id,unit,allowDefault),"STASIS_PROBE_DEFENSE");
        return new(moduleId,module.TypeId,charge.TypeId,EveReload.MagazineCharges(capacity,volume),cycle,reload,warning,duration,radius,percent,cost,volume,traces){Defense=body.Defense,SignatureRadiusMeters=body.SignatureRadiusMeters};
    }
}
