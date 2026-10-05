using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record OutputTarget(string Id,double? DistanceMeters=null,double? SignatureMeters=null,double? SpeedMetersPerSecond=null,
    double? AngularRadiansPerSecond=null,double? BombDetonationDistanceMeters=null)
{
    public OutputTargetLayer? Layer { get; init; }
}
public sealed record OutputTargetLayer(string Name,DamageVector Resonances,double? VortonReceiverMultiplier=null)
{
    public double? FighterMissileReceiverMultiplier { get; init; }
    public string Scope=>"explicit_fixed_layer_resonances_not_layer_transition_repairs_or_combat_average";
}
public sealed record OutputSelection(string Metric,List<string> ContributionIds);
public sealed record OutputQuery
{
    public string? CrystalReferencePolicy { get; init; }
    public string? FighterBombReferencePolicy { get; init; }
    public OutputTarget? Target { get; init; }
    public List<OutputTarget> Targets { get; init; } = [];
    public OutputSelection? Selection { get; init; }
    public void Validate(){
        if(FighterBombReferencePolicy is not (null or "one-bomb-per-fitted-member-loaded-cycle-v1"))
            throw new EngineException("FIGHTER_BOMB_REFERENCE_POLICY","Use one-bomb-per-fitted-member-loaded-cycle-v1; no supply, survival or delivery timeline is inferred.");
        if(CrystalReferencePolicy is not (null or "fixed-installed-no-wear-v1"))
            throw new EngineException("CRYSTAL_REFERENCE_POLICY","Use the explicit fixed-installed-no-wear-v1 static reference policy; replacement/wear timing is not inferred.");
        if(Selection is {} s&&(s.ContributionIds is null||s.ContributionIds.Count>1024||s.ContributionIds.Any(string.IsNullOrWhiteSpace)
            ||s.ContributionIds.Distinct().Count()!=s.ContributionIds.Count||!OutputContributions.MetricNames.Contains(s.Metric)))
            throw new EngineException("OUTPUT_SELECTION","Select distinct contribution identities and a declared metric.");
        if(Targets is null||Targets.Count>256||Targets.Any(t=>t is null)||Targets.Select(t=>t.Id).Distinct(StringComparer.Ordinal).Count()!=Targets.Count)
            throw new EngineException("OUTPUT_TARGET_SAMPLES","At most 256 distinctly named static target samples required.");
        foreach(var t in Targets.Concat(Target is {} target?[target]:Array.Empty<OutputTarget>())){
        if(string.IsNullOrWhiteSpace(t.Id)||t.Id.Length>120
            ||new[]{t.DistanceMeters,t.SignatureMeters,t.SpeedMetersPerSecond,t.AngularRadiansPerSecond,t.BombDetonationDistanceMeters}.Any(v=>v is double n&&(!double.IsFinite(n)||n<0||n>1e9))||t.SignatureMeters==0)
            throw new EngineException("OUTPUT_TARGET","Explicit target identity and finite nonnegative geometry required; signature must be positive.");
        if(t.Layer is {} layer){
            if(layer.FighterMissileReceiverMultiplier is double fighterReceiver)FighterMissileReceiver.Validate(fighterReceiver);
            if(layer.Name is not("shield" or "armor" or "hull")||layer.Resonances is null)
                throw new EngineException("OUTPUT_TARGET_LAYER","Named shield, armor or hull layer with four explicit resonances required.");
            layer.Resonances.Validate();
            if(layer.VortonReceiverMultiplier is double receiver&&(!double.IsFinite(receiver)||receiver<0||receiver>1e6))
                throw new EngineException("OUTPUT_TARGET_RECEIVER","Finite nonnegative receiver multiplier required.");
        }
        }
    }
}
public sealed record OutputReadout(string State,double? Value,string Unit,string? AggregationKey,string? Reason)
{
    public List<string> Requirements { get; init; } = [];
}
public sealed record OutputSource(string FitId,int ShipTypeId,string InstanceId,int TypeId,string? SquadronId,string AbilityId,int? OfficialAbilityId,
    int? MemberCount,IReadOnlyList<string> MemberIds,bool Online,bool? Deployed,int? ChargeTypeId)
{
    public string? FighterLocation { get; init; }
    public int? FighterTubeIndex { get; init; }
    public string IdentityScope=>"static_fit_instance_not_live_battle_entity";
    public bool? Active { get; init; }
    public bool? Overheated { get; init; }
}
public sealed record OutputCalculation(string Operation,List<string> Inputs,string Output,string Authority);
public sealed record OutputApplication
{
    public string State { get; init; }="requires_target";
    public string? Reason { get; init; }
    public TurretProjection? TurretParameters { get; init; }
    public MissileApplicationSettings? MissileParameters { get; init; }
    public FighterAttackSettings? FighterParameters { get; init; }
    public EveBombPayload? BombParameters { get; init; }
    public EveVortonProjection? VortonParameters { get; init; }
    public MissileFlightProjection? MissileFlight { get; init; }
    public double? RangeMeters { get; init; }
    public TurretChance? TurretProcess { get; init; }
    public MissileApplicationResult? MissileProcess { get; init; }
    public FighterAttackResult? FighterProcess { get; init; }
    public EveFighterRocketApplication? RocketProcess { get; init; }
    public BombApplicationResult? BombProcess { get; init; }
    public bool? InRange { get; init; }
}
public sealed record OutputContribution(string Id,string Kind,OutputSource Source)
{
    public Dictionary<string,OutputComparison> Comparisons=>OutputComparisons.ForItem(this);
    public Dictionary<string,OutputLayerApplication> LayerApplications { get; set; } = [];
    public string Status { get; set; }="available";
    public string? Reason { get; set; }
    public bool FitAdmitted { get; init; }
    public Dictionary<string,OutputReadout> Metrics { get; init; } = [];
    public Dictionary<string,OutputReadout> Constraints { get; init; } = [];
    public DamageVector? PerMemberComponents { get; set; }
    public EveEntropicProjection? Entropic { get; set; }
    public EveCrystalProjection? Crystal { get; set; }
    public EveUtilityDroneProjection? UtilityDrone { get; set; }
    public EveFighterSacrificeProjection? Sacrifice { get; set; }
    public string? FighterBombReferencePolicy { get; set; }
    public IReadOnlyDictionary<int,DogmaTrace>? FighterSourceAttributes { get; set; }
    public OutputApplication Application { get; set; } = new();
    public List<string> Assumptions { get; init; } = [];
    public List<string> AttributeKeys { get; set; } = [];
    public List<string> UnresolvedAttributeKeys { get; set; } = [];
    public List<SdeRecordSource> Sources { get; init; } = [];
    public List<OutputCalculation> Calculation { get; init; } = [];
}
public sealed record OutputLayerApplication(string InputMetric,DamageVector AppliedBeforeResistances,OutputTargetLayer TargetLayer,
    DamageVector AfterResistances,string Authority="DamageVector.From/Scale/Multiply")
{
    public string Scope=>"fixed_layer_unlimited_hp_no_bleedthrough_repairs_or_supply";
}
public sealed record OutputTargetSample(OutputTarget Target,List<OutputContribution> Items,OutputAggregate? Selection)
{
    public OutputComparison? Comparison=>OutputComparisons.ForSelection(Items,Selection);
}
public sealed record OutputExclusion(string ContributionId,string State,string Reason);
public sealed record OutputAggregateGroup(string AggregationKey,string Unit,double Subtotal,List<string> ContributionIds,List<string> Assumptions);
public sealed record OutputAggregate(string Metric,string Status,double? Total,List<OutputAggregateGroup> Groups,List<OutputExclusion> Exclusions,
    List<OutputExclusion> NotSelected,bool CompleteSelection,bool WholeInventorySelected)
{
    public string Scope=>"selected_contributions_only_not_unqualified_total_combat_dps";
}
public sealed record OutputContributionAnalysis(EveDataBinding Source,string FitHash,List<OutputContribution> Items,OutputAggregate? Selection,
    List<EveEffectStatus> StaticBlockers)
{
    public OutputComparison? Comparison=>OutputComparisons.ForSelection(Items,Selection);
    public List<OutputTargetSample> Samples { get; init; } = [];
    public string RuleVersion=>OutputContributions.RuleVersion;
    public string TraceDictionary=>"analysis.attributes";
    public string Completeness=>StaticBlockers.Count>0?(Items.Any(i=>i.Metrics.Values.Any(v=>v.State=="available"))?"partial_static_dependencies":"blocked_static_dependencies"):Items.Any(i=>i.Status=="unsupported")?"partial_inventory":"enumerated_inventory";
    public string Scope=>"read_only_fixed_fit_potential_outputs_not_simulation_or_activation";
    public bool FullCombatSupported=>false;
}

/// <summary>Presentation contributions over authoritative projections; no fitting, damage or stacking formulas live here.</summary>
public static partial class OutputContributions
{
    public const string RuleVersion="output-contributions-v5";
    public static readonly string[] MetricNames=["perMemberDamage","volleyDamage","cycleSeconds","nominalCycleDps","loadedCycleDps","reloadCycleDps","sustainedDps","actualAverageDps","appliedPerMemberDamage","appliedVolley","appliedCycleDps","appliedLoadedCycleDps","effectivePerMemberDamage","effectiveVolley","effectiveCycleDps","effectiveLoadedCycleDps"];
    const string Nominal="nominal_fitted_initial_spool_cycle_single_target_raw_v1";
    const string Loaded="loaded_fitted_initial_spool_cycle_single_target_raw_no_supply_v1";
    const string Reload="full_magazines_unlimited_reserve_fitted_initial_spool_cycle_raw_v1";
    static OutputReadout Available(double value,string unit,string? basis=null)=>new("available",AttributeEvaluator.Finite(value),unit,basis,null);
    static OutputReadout Missing(string state,string reason,string unit)=>new(state,null,unit,null,reason);
    static string Unit(string metric)=>metric.EndsWith("Dps",StringComparison.Ordinal)?"hp/s":metric=="cycleSeconds"?"s":"hp";
    static OutputContribution Row(EveFitRequest fit,EveFitAnalysis result,string id,string kind,string instance,int type,string ability,int? official=null,
        EveFitFighter? fighter=null,bool online=true,bool? deployed=null,int? charge=null){
        var module=id.StartsWith("module.",StringComparison.Ordinal)?fit.Items.Single(i=>i.Id==instance):null;
        var row=new OutputContribution(id,kind,new(fit.Id,fit.ShipTypeId,instance,type,fighter?.Id,ability,official,
            fighter?.MemberIds.Count??1,fighter?.MemberIds??[],online,deployed,charge){Active=module?.Active,Overheated=module?.Overheated,FighterLocation=fighter?.Location,FighterTubeIndex=fighter?.TubeIndex}){FitAdmitted=result.StaticCoverageComplete&&result.Errors.Count==0&&!result.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")};
        foreach(var metric in MetricNames)row.Metrics[metric]=Missing("not_applicable","METRIC_NOT_APPLICABLE",Unit(metric));
        row.Metrics["sustainedDps"]=Missing("requires_policy","TIME_SUPPLY_CAPACITOR_AND_USE_POLICY_REQUIRED","hp/s");
        row.Metrics["actualAverageDps"]=Missing("requires_combat_record","BATTLE_DAMAGE_LEDGER_AND_TIME_WINDOW_REQUIRED","hp/s");
        row.Metrics["appliedVolley"]=Missing("requires_target","COMMON_TARGET_GEOMETRY_REQUIRED","hp");
        row.Metrics["appliedCycleDps"]=Missing("requires_target","COMMON_TARGET_AND_CYCLE_BASIS_REQUIRED","hp/s");
        row.Constraints["loadedCharges"]=Missing("unknown","STATIC_FIT_HAS_NO_LIVE_AMMUNITION_INVENTORY","count");
        row.Constraints["availableReserve"]=Missing("unknown","STATIC_FIT_HAS_NO_LIVE_SUPPLY_INVENTORY","count");
        row.Constraints["magazineCapacity"]=Missing("not_applicable","NO_MAGAZINE_PROJECTED_FOR_THIS_ABILITY","count");
        row.Constraints["sourceChargeCapacity"]=Missing("not_applicable","NO_ABILITY_CHARGE_CAPACITY_PROJECTED","count");
        row.Constraints["independentCooldownSeconds"]=Missing("not_applicable","NO_SEPARATE_COOLDOWN_PROJECTED","s");
        row.Constraints["reloadSeconds"]=Missing("not_applicable","NO_MAGAZINE_RELOAD_PROJECTED","s");
        row.Constraints["sourceRearmTimeSeconds"]=Missing("not_applicable","NO_ABILITY_REARM_TIME_PROJECTED","s");
        row.Constraints["serviceDuration"]=Missing("not_applicable","NO_DOCKING_SERVICE_PROJECTED","s");
        row.Assumptions.Add("fixed_fitted_attributes_no_activation_resource_payment_or_state_change");
        row.Assumptions.Add("per_target_before_resistances_no_aoe_or_chain_target_count_multiplier");
        if(!row.FitAdmitted)row.Assumptions.Add("fitting_errors_or_coverage_require_resolution_before_combat_admission");
        if(deployed==false)row.Assumptions.Add("potential_of_stowed_unit_not_current_deployed_output");
        return row;
    }
    static void Cycle(OutputContribution row,double volley,double cycle,double dps,double perMember,bool finite=false){
        row.Metrics["perMemberDamage"]=Available(perMember,"hp");row.Metrics["volleyDamage"]=Available(volley,"hp","single_activation_raw_per_target_v1");
        row.Metrics["cycleSeconds"]=Available(cycle,"s");row.Metrics["loadedCycleDps"]=Available(dps,"hp/s",Loaded);
        row.Metrics["nominalCycleDps"]=finite?Missing("requires_policy","FINITE_ABILITY_USE_LOADED_CYCLE_BASIS","hp/s"):Available(dps,"hp/s",Nominal);
        row.Assumptions.Add(finite?"loaded_cycle_rate_does_not_imply_available_charges_or_long_term_repetition":"fitted_initial_spool_nominal_cycle_ignores_reload_resources_and_travel");
        row.Calculation.Add(new("reference_authoritative_cycle_projection",["volleyDamage","cycleSeconds"],"loadedCycleDps",row.Kind));
    }
    static void Trace(OutputContribution row,SdeStore store,DogmaEvaluator evaluator,params string[] nodes){
        var traces=evaluator.Traces();var keys=traces.Keys.Where(k=>nodes.Any(n=>k.StartsWith(n+"/",StringComparison.Ordinal))).ToHashSet(StringComparer.Ordinal);
        var pending=new Queue<string>(keys);
        while(pending.TryDequeue(out var key))if(traces.TryGetValue(key,out var trace))foreach(var dep in trace.Dependencies)if(keys.Add(dep))pending.Enqueue(dep);
        row.AttributeKeys=keys.Order(StringComparer.Ordinal).ToList();
        row.Sources.Add(store.Source("types",row.Source.TypeId));row.Sources.Add(store.Source("typeDogma",row.Source.TypeId));
        foreach(var type in new[]{row.Source.ChargeTypeId,row.Application.BombParameters?.TypeId}.OfType<int>().Distinct()){
            row.Sources.Add(store.Source("types",type));row.Sources.Add(store.Source("typeDogma",type));
        }
        row.Calculation.Insert(0,new("authoritative_dogma_base_modifiers_stacking_final",row.AttributeKeys,"fitted_attributes",EveFitting.RuleVersion));
    }
    public static OutputAggregate Aggregate(IReadOnlyList<OutputContribution> rows,OutputSelection selection){
        new OutputQuery{Selection=selection}.Validate();
        if(rows.Select(r=>r.Id).Distinct(StringComparer.Ordinal).Count()!=rows.Count)throw new EngineException("OUTPUT_IDENTITY","Contribution identities must be unique within one aggregation inventory.");
        var selected=selection.ContributionIds.ToHashSet(StringComparer.Ordinal);var excluded=new List<OutputExclusion>();var usable=new List<(OutputContribution Row,OutputReadout Value)>();
        foreach(var id in selection.ContributionIds){
            var row=rows.SingleOrDefault(r=>r.Id==id);
            if(row is null){excluded.Add(new(id,"unknown","CONTRIBUTION_ID_NOT_FOUND"));continue;}
            var value=row.Metrics[selection.Metric];
            if(value.State!="available"||value.Value is null){excluded.Add(new(id,value.State,value.Reason??row.Reason??"READOUT_UNAVAILABLE"));continue;}
            if(value.AggregationKey is null){excluded.Add(new(id,"not_additive","READOUT_HAS_NO_ADDITIVE_BASIS"));continue;}
            usable.Add((row,value));
        }
        var groups=usable.GroupBy(x=>(x.Value.AggregationKey!,x.Value.Unit)).Select(g=>new OutputAggregateGroup(g.Key.Item1,g.Key.Unit,
            AttributeEvaluator.Finite(g.Sum(x=>x.Value.Value!.Value)),g.Select(x=>x.Row.Id).ToList(),g.SelectMany(x=>x.Row.Assumptions).Distinct().ToList())).ToList();
        var notSelected=rows.Where(r=>!selected.Contains(r.Id)).Select(r=>new OutputExclusion(r.Id,"not_selected","EXCLUDED_BY_DISPLAY_SELECTION")).ToList();
        var complete=excluded.Count==0&&groups.Count==1;
        return new(selection.Metric,complete?"complete_selection":groups.Count>1?"incompatible_bases":usable.Count>0?"partial_selection":selected.Count==0?"empty_selection":"unavailable",
            complete?groups[0].Subtotal:null,groups,excluded,notSelected,complete,notSelected.Count==0&&excluded.Count==0);
    }
    public static OutputContributionAnalysis Blocked(SdeStore store,EveFitRequest fit,EveFitAnalysis analysis){
        var items=new List<OutputContribution>();
        foreach(var m in fit.Items)items.Add(Row(fit,analysis,"module."+m.Id+"/unresolved","unresolved_module",m.Id,m.TypeId,"unresolved",online:m.Online,charge:m.ChargeTypeId));
        foreach(var d in fit.Drones)items.Add(Row(fit,analysis,"drone."+d.Id+"/attack","drone",d.Id,d.TypeId,"attack",deployed:d.Deployed));
        foreach(var f in fit.Fighters)items.Add(Row(fit,analysis,"fighter."+f.Id+"/unresolved","unresolved_fighter",f.Id,f.TypeId,"unresolved",fighter:f,deployed:f.Deployed));
        foreach(var row in items){row.Status="blocked_static_dependencies";row.Reason="UNSUPPORTED_EFFECT_TARGET_SCOPE_NOT_PROVEN_ISOLATED";
            row.Application=new(){State=row.Status,Reason=row.Reason};
            foreach(var key in MetricNames)row.Metrics[key]=Missing("blocked_static_dependencies",row.Reason,Unit(key));}
        return new(new(analysis.BuildNumber,analysis.SourceSha256,store.Manifest.IndexSha256,EveFitting.RuleVersion),analysis.FitHash,items,
            analysis.MetricContext.Output?.Selection is {} s?Aggregate(items,s):null,analysis.Coverage.Where(c=>c.Status=="unsupported_static").ToList());
    }
}
