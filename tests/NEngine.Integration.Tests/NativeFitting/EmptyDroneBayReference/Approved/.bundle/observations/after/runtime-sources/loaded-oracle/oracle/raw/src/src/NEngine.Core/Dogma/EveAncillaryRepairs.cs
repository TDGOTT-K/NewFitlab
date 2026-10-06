using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveAncillaryRepairProjection(int? ChargeTypeId,int ChargesPerCycle,int? MagazineCharges,
    int? FullMagazineCycles,double ReloadSeconds,double? FullMagazineRepairHp,double? ReloadAveragedHpPerSecond,
    double? ReloadAveragedCapacitorPerSecond,IReadOnlyList<string> AttributeKeys)
{
    public string ChargeState=>ChargeTypeId is null?"unfueled_reference":"selected_charge_reference";
    public string Scope=>"fixed_fitted_state_selected_charge_not_finite_inventory_or_actual_resource_payment";
    public string ReloadPolicy=>"full_magazines_wait_for_reload_unlimited_reserve_no_unfueled_cycles_during_reload";
}

/// <summary>Ancillary fuel binding and explicit static magazine reference, not runtime supply.</summary>
public static class EveAncillaryRepairs
{
    public static bool Recognized(int effect)=>effect is 4936 or 5275 or 6651 or 6652;
    public static bool Group(int group)=>group is 1156 or 1199 or 1697 or 1698;
    public static bool Armor(int group)=>group is 1199 or 1698;
    public static void Validate(DogmaGraph graph,DogmaItem module){
        var required=new List<(int Id,int? Unit)>{(56,null),(1795,101),(38,9)};
        if(Armor(module.GroupId))required.Add((1886,104));
        foreach(var (id,unit) in required){
            if(!module.Attributes.TryGetValue(id,out var v)||!double.IsFinite(v.Value)||v.Value<=0
                ||!graph.Definitions.TryGetValue(id,out var def)||def.UnitId!=unit)
                throw new EngineException("EVE_ANCILLARY_ATTRIBUTE","Explicit positive ancillary parameter required: "+module.Id+"/"+id);
        }
        if(!Armor(module.GroupId)&&(!module.Attributes.TryGetValue(128,out var size)||!double.IsFinite(size.Value)||size.Value<0||size.Value!=Math.Truncate(size.Value)
            ||!graph.Definitions.TryGetValue(128,out var sizeDefinition)||sizeDefinition.UnitId!=117))
            throw new EngineException("EVE_ANCILLARY_ATTRIBUTE","Explicit nonnegative integral shield fuel size required.");
        var rate=module.Attributes[56].Value;
        if(rate!=Math.Truncate(rate)||rate>100000)throw new EngineException("EVE_ANCILLARY_ATTRIBUTE","Bounded integral charge consumption required.");
    }
    public static void ValidatePair(SdeStore store,DogmaItem module,DogmaItem charge){
        var wanted=Armor(module.GroupId)?916:87;
        if(!Group(module.GroupId)||charge.CategoryId!=8||charge.GroupId!=wanted
            ||!EveWeaponBaseline.ChargeGroupAttributeIds.Any(id=>module.Attributes.TryGetValue(id,out var g)&&g.Value==wanted))
            throw new EngineException("EVE_ANCILLARY_CHARGE","Ancillary repair requires its source-declared paste or capacitor-charge group.");
        if(module.Attributes.TryGetValue(128,out var size)&&size.Value>0
            &&(!charge.Attributes.TryGetValue(128,out var chargeSize)||chargeSize.Value!=size.Value))
            throw new EngineException("EVE_ANCILLARY_CHARGE_SIZE","Selected capacitor charge must match the declared nonzero module charge size.");
        if(!module.Attributes.TryGetValue(38,out var capacity)||!charge.Attributes.TryGetValue(161,out var volume))
            throw new EngineException("EVE_ANCILLARY_ATTRIBUTE","Explicit module capacity and charge volume required.");
        var count=EveReload.MagazineCharges(capacity.Value,volume.Value);
        if(!module.Attributes.TryGetValue(56,out var rate)||rate.Value<=0||rate.Value!=Math.Truncate(rate.Value)||count<rate.Value)
            throw new EngineException("EVE_ANCILLARY_CAPACITY","A full magazine must contain at least one complete fueled activation.");
        if(!Armor(module.GroupId)){
            // Zero cost is sourced by the mounted charge's ordinary otherID effect804,
            // not assigned by the ancillary adapter or inferred from missing data.
            var effects=SdeCompiler.Array(store.Read("typeDogma",charge.TypeId),"dogmaEffects").ToArray();
            if(effects.Length!=1||SdeCompiler.Integer(effects[0],"effectID")!=804||!charge.Attributes.ContainsKey(317))
                throw new EngineException("EVE_ANCILLARY_CHARGE","Reviewed capacitor-charge cost modifier required.");
        }
    }
    public static void Bind(DogmaGraph graph,DogmaItem module,int effect){
        Validate(graph,module);
        if(Armor(module.GroupId)&&module.OtherId is not null)
            graph.Modifiers.Add(new(module.Id+".ancillary-fuel",module.Id,1886,module.Id,84,4,false,effect));
    }
    public static EveAncillaryRepairProjection Project(DogmaEvaluator evaluator,DogmaItem module,EveFitItem input,EveRepairProjection repair){
        var keys=new List<string>();
        double Read(string item,int attr,int? unit){var t=evaluator.Evaluate(item,attr);keys.Add(t.Key);
            if(t.UnitId!=unit||t.Origin=="declared_dogma_default"||!double.IsFinite(t.Value)||t.Value<=0)
                throw new EngineException("EVE_ANCILLARY_ATTRIBUTE",t.Key);
            return t.Value;
        }
        var rate=Read(module.Id,56,null);var reload=Read(module.Id,1795,101)/1000;
        if(rate!=Math.Truncate(rate)||rate>100000)throw new EngineException("EVE_ANCILLARY_ATTRIBUTE","Bounded integral charge consumption required.");
        int? count=null,cycles=null;double? hp=null,average=null,capAverage=null;
        if(input.ChargeTypeId is not null){
            count=EveReload.MagazineCharges(Read(module.Id,38,9),Read(module.OtherId!,161,9));cycles=count/(int)rate;
            if(cycles<1)throw new EngineException("EVE_ANCILLARY_CAPACITY","At least one complete fueled cycle required.");
            hp=AttributeEvaluator.Finite(cycles.Value*repair.Payload.Amount);
            var seconds=cycles.Value*repair.CycleSeconds+reload;
            average=AttributeEvaluator.Finite(hp.Value/seconds);capAverage=AttributeEvaluator.Finite(cycles.Value*repair.CapacitorPerCycle/seconds);
        }
        return new(input.ChargeTypeId,(int)rate,count,cycles,reload,hp,average,capAverage,keys);
    }
}
