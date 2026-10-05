using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveProbeLifetimeInput(string ModuleId,int ModuleTypeId,int ProbeTypeId,ProbeLifetimeSettings Settings,IReadOnlyDictionary<string,DogmaTrace> Inputs)
{
    public string Scope=>"fitted_probe_count_and_lifetime_kernel_no_native_battle_admission";
    public bool NativeBattleSupported=>false;
}

/// <summary>Reads actual fitted values. Does not infer launch payment or cargo return routing.</summary>
public static class EveProbeLifetime
{
    public static EveProbeLifetimeInput Read(DogmaGraph graph,string module){
        var node=graph.Items.SingleOrDefault(i=>i.Id=="module."+module);
        if(node is null||node.CategoryId!=7||node.GroupId!=481||!node.Online||node.OtherId is null)
            throw new EngineException("PROBE_LIFETIME_SOURCE","Online native probe launcher with loaded probe required.");
        var probe=graph.Items.SingleOrDefault(i=>i.Id==node.OtherId);
        if(probe is null||probe.CategoryId!=8||probe.GroupId!=479||probe.OtherId!=node.Id
            ||!EveWeaponBaseline.ChargeGroupAttributeIds.Any(id=>node.Attributes.TryGetValue(id,out var attr)&&attr.Value==479))
            throw new EngineException("PROBE_LIFETIME_SOURCE","Reciprocal compatible native probe charge required.");
        foreach(var (item,id,unit) in new[]{(node,38,9),(probe,161,9),(node,51,101),(probe,281,101)}){
            if(!item.Attributes.ContainsKey(id)||!graph.Definitions.TryGetValue(id,out var definition)||definition.UnitId!=unit)
                throw new EngineException("PROBE_LIFETIME_ATTRIBUTE","Explicit fitted source and expected native unit required: "+item.Id+"/"+id);
        }
        var eval=new DogmaEvaluator(graph);var traces=new Dictionary<string,DogmaTrace>(StringComparer.Ordinal);
        double Read(DogmaItem item,int id){
            var t=eval.Evaluate(item.Id,id);
            if(!double.IsFinite(t.Value)||t.Value<=0)throw new EngineException("PROBE_LIFETIME_ATTRIBUTE","Positive finite probe parameter required: "+t.Key);
            traces.Add(t.Key,t);return t.Value;
        }
        var capacity=Read(node,38);var volume=Read(probe,161);
        var interval=Read(node,51);var lifetime=Read(probe,281);
        if(interval>3_600_000||lifetime>86_400_000)throw new EngineException("PROBE_LIFETIME_ATTRIBUTE","Native times exceed kernel bounds.");
        var settings=new ProbeLifetimeSettings(probe.TypeId,EveReload.MagazineCharges(capacity,volume),checked((long)Math.Round(interval*1000)),checked((long)Math.Round(lifetime*1000)));
        ProbeLifecycle.ValidateSettings(settings);return new(module,node.TypeId,probe.TypeId,settings,traces);
    }
}
