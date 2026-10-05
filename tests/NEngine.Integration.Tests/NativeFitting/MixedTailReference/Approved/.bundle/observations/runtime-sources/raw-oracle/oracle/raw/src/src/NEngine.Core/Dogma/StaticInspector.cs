namespace NEngine.Core.Dogma;

public sealed record InspectorReading(double? Value,string Unit,string State,string? Reason,List<string> Sources);
public sealed record InspectorRepair(InspectorReading HpPerSecond,InspectorReading EhpPerSecond);
public sealed record InspectorCrystalReference(int TypeId,string? InstanceId,bool TakesDamage,decimal? Damage,decimal? Hitpoints,string Policy,string Scope)
{
    public string DamageUnit=>"hp";
}
public sealed record InspectorReloadItem(string ContributionId,OutputSource Source,InspectorReading Reading,
    string Policy,InspectorCrystalReference? Crystal,IReadOnlyList<string> AttributeKeys);
public sealed record StaticInspectorResult(string FitHash,string Metric,List<string> Selection,
    InspectorReading ReloadDps,Dictionary<string,InspectorReading> DamagePerSecond,
    Dictionary<string,InspectorReading> DamageFractions,Dictionary<string,InspectorRepair> Repairs,
    DamageProfile IncomingDamage)
{
    public string RuleVersion=>"static-inspector-v2";
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveStaticRemoteRepairResult? RemoteRepairInteraction { get; init; }
    public EveDataBinding? Source { get; init; }
    public OutputTarget? Target { get; init; }
    public string? CrystalReferencePolicy { get; init; }
    public List<InspectorReloadItem> ReloadItems { get; init; } = [];
    public List<OutputExclusion> ReloadExclusions { get; init; } = [];
    public InspectorReading? ReloadKnownSubtotal { get; init; }
    public string ReloadCompleteness=>ReloadDps.State=="available"?"complete_selected_reference":"incomplete_selected_reference";
    public string EngineVersion=>Simulation.EngineVersion;
    public string StaticRuleVersion=>EveFitting.RuleVersion;
    public string Scope=>"selected_fixed_attributes_single_target_no_travel_heat_resource_payment_or_crystal_wear";
    public string ReloadPolicy=>"full_magazines_unlimited_reserve_initial_spool_no_crystal_wear_no_finite_fighter_ability_repetition";
}

// Composition of existing authoritative projections, never a second game model.
public static class StaticInspector
{
    static InspectorReading Read(double? value,string unit,List<string> sources,string? reason=null)=>
        new(value,unit,reason is null?"available":"unavailable",reason,sources);
    static InspectorReloadItem ReloadItem(EveFitAnalysis a,OutputContribution item,string metric){
        var nominal=item.Metrics.GetValueOrDefault("nominalCycleDps");
        var reading=item.Metrics.GetValueOrDefault(metric);
        var rate=item.Metrics.GetValueOrDefault("reloadCycleDps");
        var policy="full-magazines-unlimited-reserve-initial-spool-v1";
        InspectorCrystalReference? crystal=null;
        string? reason=null;double? value=null;
        if(item.Kind is "drone" or "smartbomb" or "fighter_primary" or "fighter_missile_primary"){
            rate=nominal;policy="nonconsumable-primary-fixed-cycle-reference-v1";
        }
        if(item.Crystal is {} c){
            var instance=a.Inventory?.Crystals.SingleOrDefault(i=>i.Item.ModuleId==item.Source.InstanceId)?.Item;
            policy=c.FixedRuntimeSupported?"fixed-fitted-indestructible-crystal-v1":a.MetricContext.Output?.CrystalReferencePolicy??"crystal-wear-or-reference-policy-required";
            crystal=new(c.TypeId,instance?.Crystal.Id,c.TakesDamage,instance?.Wear.InitialDamage,instance?.Crystal.Settings.Hitpoints,policy,
                "fixed_present_instance_or_indestructible_fitted_type_no_wear_progression_replacement_or_combat_average");
            if(c.FixedRuntimeSupported)rate=nominal;
            else if(a.MetricContext.Output?.CrystalReferencePolicy=="fixed-installed-no-wear-v1"){
                if(instance is null)reason="CRYSTAL_INSTANCE_REQUIRED";
                else if(instance.Destroyed)reason="CRYSTAL_INSTANCE_EXHAUSTED";
                else rate=nominal;
            }
        }
        if(reason is null){
            if(rate?.State!="available"||rate.Value is null)reason=rate?.Reason??"RELOAD_PROJECTION_UNAVAILABLE";
            else if(metric=="reloadCycleDps")value=rate.Value; // Already includes the magazine duty factor.
            else if(reading?.State!="available"||reading.Value is null)reason=reading?.Reason??"TARGET_APPLICATION_UNAVAILABLE";
            else if(metric is "nominalCycleDps" or "loadedCycleDps")value=rate.Value;
            else if(metric is "appliedCycleDps" or "appliedLoadedCycleDps" or "effectiveCycleDps" or "effectiveLoadedCycleDps"){
                if(nominal?.State!="available"||nominal.Value is null)reason="NOMINAL_REFERENCE_UNAVAILABLE";
                else if(nominal.Value==0&&reading.Value==0)value=0;
                else{
                    var ratio=OutputComparisons.Compare(metric,"nominalCycleDps",reading,nominal).Ratio;
                    if(ratio.Value is double factor)value=AttributeEvaluator.Finite(rate.Value.Value*factor);
                    else reason=ratio.Reason??"APPLICATION_RATIO_UNAVAILABLE";
                }
            }else reason="REFERENCE_RELOAD_METRIC_UNSUPPORTED";
        }
        return new(item.Id,item.Source,Read(value,"hp/s",[item.Id],reason),policy,crystal,item.AttributeKeys);
    }
    public static StaticInspectorResult Build(EveFitAnalysis a){
        var output=a.OutputContributions;
        var metric=output?.Selection?.Metric??"nominalCycleDps";
        var ids=a.MetricContext.Output?.Selection?.ContributionIds??output?.Items.Where(i=>i.Source.Deployed!=false).Select(i=>i.Id).ToList()??[];
        var selected=output?.Items.Where(i=>ids.Contains(i.Id)).ToList()??[];
        var damage=DamageVector.Zero;double reload=0;var reloadItems=new List<InspectorReloadItem>();
        var exclusions=new List<OutputExclusion>();
        string? damageReason=output is null?"OUTPUT_UNAVAILABLE":output.StaticBlockers.Count>0&&ids.Count>0?"STATIC_OUTPUT_BLOCKERS":null;
        string? reloadReason=damageReason;
        if(!metric.EndsWith("Dps",StringComparison.Ordinal))damageReason=reloadReason="DPS_METRIC_REQUIRED";
        if(ids.Any(id=>selected.All(i=>i.Id!=id)))damageReason=reloadReason="SELECTION_MEMBER_UNAVAILABLE";
        foreach(var item in selected){
            var reading=item.Metrics.GetValueOrDefault(metric);
            if(reading?.State!="available"||reading.Value is null){damageReason=reading?.Reason??"METRIC_UNAVAILABLE";}
            else if(item.LayerApplications.TryGetValue(metric,out var layer))damage+=layer.AfterResistances;
            else if(item.PerMemberComponents is {} c){damage+=c.Total==0?DamageVector.Zero:DamageVector.From(reading.Value.Value,new(c.Em,c.Explosive,c.Kinetic,c.Thermal));}
            else damageReason="TYPED_DAMAGE_COMPONENTS_UNAVAILABLE";
            var reloadItem=ReloadItem(a,item,metric);reloadItems.Add(reloadItem);
            if(reloadItem.Reading.Value is double amount)reload=AttributeEvaluator.Finite(reload+amount);
            else{reloadReason=reloadItem.Reading.Reason??"RELOAD_PROJECTION_UNAVAILABLE";exclusions.Add(new(item.Id,reloadItem.Reading.State,reloadReason));}
        }
        foreach(var id in ids.Where(id=>selected.All(i=>i.Id!=id)))exclusions.Add(new(id,"unavailable","SELECTION_MEMBER_UNAVAILABLE"));
        if(reloadReason is not null&&exclusions.Count==0)exclusions.Add(new("selection","unavailable",reloadReason));
        var components=new Dictionary<string,double>{{"em",damage.Em},{"thermal",damage.Thermal},{"kinetic",damage.Kinetic},{"explosive",damage.Explosive}};
        var values=new Dictionary<string,InspectorReading>();var fractions=new Dictionary<string,InspectorReading>();
        foreach(var (key,value) in components){
            values[key]=Read(damageReason is null?AttributeEvaluator.Finite(value):null,"hp/s",ids,damageReason);
            var ratio=OutputComparisons.Compare(key,"total",new("available",value,"hp/s",null,null),new("available",damage.Total,"hp/s",null,null)).Ratio;
            fractions[key]=Read(damageReason is null?ratio.Value:null,"fraction",ids,damageReason??ratio.Reason);
        }
        var repairs=new Dictionary<string,InspectorRepair>();
        foreach(var name in new[]{"shield","armor","hull","passiveShield"}){
            var layerName=name=="passiveShield"?"shield":name;
            var rows=a.Repairs.Values.Where(r=>r.Payload.Targeting=="self"&&r.RemoteRange is null&&r.Payload.Layer==layerName).ToList();
            var sources=name=="passiveShield"?new List<string>{"ship"}:rows.Select(r=>r.InstanceId).ToList();
            string? reason=!a.StaticCoverageComplete?"STATIC_REPAIR_COVERAGE_INCOMPLETE":null;
            double? raw=name=="passiveShield"?a.ShieldRecharge?.PeakRecharge:AttributeEvaluator.Finite(rows.Sum(r=>r.ActiveHpPerSecond));
            if(raw is null)reason??="RECHARGE_UNAVAILABLE";
            var layer=a.Defense?.Layers.SingleOrDefault(l=>l.Layer==layerName);
            double? effective=null;string? effectiveReason=reason;
            if(reason is null&&raw is double amount&&layer is not null){
                var result=ShipMetrics.Layer(layerName,amount,layer.Resonances,a.MetricContext.IncomingDamage);
                effective=result.EffectiveHitpoints;
                if(effective is null)effectiveReason="IMMUNE_TO_INCOMING_PROFILE";
            }else effectiveReason??="DEFENSE_PROFILE_UNAVAILABLE";
            repairs[name]=new(Read(reason is null?raw:null,"hp/s",sources,reason),Read(effective,"ehp/s",sources,effectiveReason));
        }
        return new(a.FitHash,metric,ids,Read(reloadReason is null?AttributeEvaluator.Finite(reload):null,"hp/s",ids,reloadReason),values,fractions,repairs,a.MetricContext.IncomingDamage){
            RemoteRepairInteraction=a.RemoteRepairInteraction,
            Source=output?.Source,Target=a.MetricContext.Output?.Target,CrystalReferencePolicy=a.MetricContext.Output?.CrystalReferencePolicy,
            ReloadItems=reloadItems,ReloadExclusions=exclusions,
            ReloadKnownSubtotal=Read(ids.Count==0||reloadItems.Any(i=>i.Reading.State=="available")?reload:null,"hp/s",
                reloadItems.Where(i=>i.Reading.State=="available").Select(i=>i.ContributionId).ToList(),
                ids.Count>0&&reloadItems.All(i=>i.Reading.State!="available")?"NO_AVAILABLE_RELOAD_CONTRIBUTIONS":null)};
    }
}
