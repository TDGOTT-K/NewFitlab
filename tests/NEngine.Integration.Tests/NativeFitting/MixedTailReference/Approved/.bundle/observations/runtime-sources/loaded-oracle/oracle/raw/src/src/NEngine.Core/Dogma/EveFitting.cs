using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveFitItem
{
    public EveItemMutation? Mutation { get; init; }
    public required string Id { get; init; }
    public int TypeId { get; init; }
    public int? ChargeTypeId { get; init; }
    public int SlotIndex { get; init; }
    public bool Online { get; init; } = true;
    public bool Active { get; init; }
    public bool Overheated { get; init; }
}
public sealed record EveFitRequest
{
    public EveFitInventory? Inventory { get; init; }
    public int SchemaVersion { get; init; } = 1;
    public required string Id { get; init; }
    public required int BuildNumber { get; init; }
    public string? Name { get; init; }
    public List<string> Tags { get; init; } = [];
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? Notes { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? FolderId { get; init; }
    public required int ShipTypeId { get; init; }
    public int? TacticalModeTypeId { get; init; }
    public required string OmittedSkills { get; init; }
    public Dictionary<int, int> Skills { get; init; } = [];
    public List<EveFitItem> Items { get; init; } = [];
    public List<EveFitSubsystem> Subsystems { get; init; } = [];
    public List<EveFitDrone> Drones { get; init; } = [];
    public List<EveFitFighter> Fighters { get; init; } = [];
    public List<EveFitImplant> Implants { get; init; } = [];
    public List<EveFitBooster> Boosters { get; init; } = [];
}
public sealed record EveEffectStatus(string SourceId, int EffectId, string Name, string Status, string? Reason = null, int? MatchedTargets = null);
public sealed record EveWeaponProjection(string InstanceId, int TypeId, int ChargeTypeId, string Mechanism,
    double CycleSeconds, double VolleyDamage, double NominalDps, Dictionary<string, double> Components)
{
    public EveVortonProjection? Vorton { get; init; }
    public EveEntropicProjection? Entropic { get; init; }
    public TurretProjection? Turret { get; init; }
    public MissileApplicationSettings? MissileApplication { get; init; }
    public MissileFlightProjection? MissileFlight { get; init; }
    public EveReloadProjection? Reload { get; init; }
    public EveCrystalProjection? Crystal { get; init; }
    public string? ReloadUnsupportedReason { get; init; }
}
public sealed record EveFitAnalysis
{
    public EveMetricReadoutSet MetricReadouts { get; init; } = EveMetricReadouts.Empty;
    [JsonIgnore]
    internal Dictionary<string,string[]> MetricResourceSourceKeys { get; init; } = [];
    public EveFitValidity Validity=>EveFitValidity.Project(this);
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveStaticCommandBurstProjection? StaticCommandBursts { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveStaticPhenomenaProjection? StaticPhenomena { get; init; }
    public StaticInspectorResult Inspector=>StaticInspector.Build(this);
    public List<EveStaticDependencyIssue> StaticDependencyIssues { get; init; } = [];
    public string ValidationState=>StaticCoverageComplete?"complete_static_checks":"partial_static_dependencies";
    public List<EveCapacitorContribution> CapacitorContributions { get; init; } = [];
    public RechargeMetrics? CapacitorRecharge { get; init; }
    public string? CapacitorUnavailableReason { get; init; }
    public Dictionary<string,EveCapacitorInjectorProjection> CapacitorInjectors { get; init; } = [];
    public EveStaticInventoryProjection? Inventory { get; init; }
    public OutputContributionAnalysis? OutputContributions { get; init; }
    public List<EveSubsystemProjection> Subsystems { get; init; } = [];
    public EveTacticalModeProjection? TacticalMode { get; init; }
    public EveFighterBayProjection? FighterBay { get; set; }
    public EveFighterOccupancy? FighterOccupancy=>FighterBay is not null?EveFighterOccupancies.Build(this):null;
    public Dictionary<string,EveFighterProjection> Fighters { get; init; } = [];
    public Dictionary<string,EveFighterEntityProjection> FighterEntities { get; init; } = [];
    public Dictionary<string,EveFighterMissilePrimary> FighterMissilePrimaries { get; init; } = [];
    public Dictionary<string,FitIssue> FighterReadoutIssues { get; init; } = [];
    public Dictionary<string,EveFighterBombProjection> FighterBombs { get; init; } = [];
    public string? FighterPrimaryNominalDpsUnavailableReason=>!StaticCoverageComplete?"STATIC_COVERAGE_INCOMPLETE":FighterReadoutIssues.Keys.Any(id=>FighterEntities[id].Deployed)?"FIGHTER_PRIMARY_PROJECTION_INCOMPLETE":null;
    public double? FighterPrimaryNominalDps=>FighterPrimaryNominalDpsUnavailableReason is null?AttributeEvaluator.Finite(Fighters.Values.Where(f=>f.Deployed).Sum(f=>f.PrimaryNominalDps)+FighterMissilePrimaries.Values.Where(f=>FighterEntities[f.InstanceId].Deployed).Sum(f=>f.NominalDps)):null;
    public EveDroneBayProjection? DroneBay { get; set; }
    public IReadOnlyDictionary<string,EveCapabilityStatus> BayReadouts=>new Dictionary<string,EveCapabilityStatus>{
        ["droneBay"]=DroneBay is not null?new("available","FITTED_PROJECTION_ZERO_CAPACITY_REMAINS_A_VALUE"):
            new("unknown","DRONE_BAY_PROJECTION_UNAVAILABLE_DO_NOT_INFER_ABSENCE"),
        ["fighterBay"]=FighterBay is not null?new("available","FITTED_PROJECTION_ZERO_CAPACITY_REMAINS_A_VALUE"):
            !StaticCoverageComplete?new("unknown","STATIC_DEPENDENCIES_PREVENT_BAY_PROJECTION"):
            new("not_applicable","NO_DECLARED_FIGHTER_BAY_OR_INSTALLED_FIGHTER_ROSTER")};

    public Dictionary<string,EveMutationProjection> Mutations { get; init; } = [];
    public EveNaniteParameters? NaniteRepair { get; init; }
    public TargetCountLimits? TargetCountLimits { get; init; }
    public string RuleVersion { get; init; } = EveFitting.RuleVersion;
    public required int BuildNumber { get; init; }
    public required string SourceSha256 { get; init; }
    public required string FitHash { get; init; }
    public string Scope { get; init; } = "nominal_dps_resources_defense_recharge";
    public EveMetricContext MetricContext { get; init; } = new();
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveWeaponInteractionResult? WeaponInteraction { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveSensorInteractionResult? SensorInteraction { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveEwarInteractionResult? EwarInteraction { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveStaticEcmResult? EcmInteraction { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EveStaticRemoteRepairResult? RemoteRepairInteraction { get; init; }
    public DefenseMetrics? Defense { get; init; }
    public double? SignatureRadiusMeters { get; init; }
    public EveMotionProjection? Motion { get; init; }
    public string? MotionUnsupportedReason { get; init; }
    public RechargeMetrics? ShieldRecharge { get; init; }
    public CapacitorMetrics? Capacitor { get; init; }
    public bool FullFittingSupported { get; init; } = false;
    public bool FullCombatSupported { get; init; } = false;
    public bool StaticCoverageComplete => Coverage.All(c => c.Status != "unsupported_static");
    public List<FitIssue> Errors { get; init; } = [];
    public List<FitIssue> Warnings { get; init; } = [];
    public List<EveEffectStatus> Coverage { get; init; } = [];
    public List<EveSemanticBinding> SemanticBindings {get;init;}=[];
    public List<ResourceUsage> Resources { get; init; } = [];
    public Dictionary<string,EveBombLauncherProjection> BombLaunchers { get; init; } = [];
    public Dictionary<string,EveSmartbombProjection> Smartbombs { get; init; } = [];
    public Dictionary<string, EveWeaponProjection> Weapons { get; init; } = [];
    public Dictionary<string,EveDroneProjection> Drones { get; init; } = [];
    public Dictionary<string,EveDroneEntityProjection> DroneEntities { get; init; } = [];
    public Dictionary<string,EveUtilityDroneProjection> UtilityDrones { get; init; } = [];
    public List<EveImplantProjection> Implants { get; init; } = [];
    public List<EveBoosterProjection> Boosters { get; init; } = [];
    public Dictionary<string,EveRepairProjection> Repairs { get; init; } = [];
    public Dictionary<string,EveEwarProjection> Ewar { get; init; } = [];
    public Dictionary<string,EveEnergyProjection> Energy { get; init; } = [];
    public Dictionary<string,EveDisruptionProjection> Disruption { get; init; } = [];
    public Dictionary<string,EveSensorBoostProjection> SensorBoosts { get; init; } = [];
    public Dictionary<string,EveEcmProjection> Ecm { get; init; } = [];
    public Dictionary<string,EveNullifierProjection> Nullifiers { get; init; } = [];
    public Dictionary<string,EveInterdictionEmitterProjection> InterdictionEmitters { get; init; } = [];
    public Dictionary<string,EveWarpStabilizerProjection> WarpStabilizers { get; init; } = [];
    public Dictionary<string,EveWarpDisruptionProjection> WarpDisruption { get; init; } = [];
    public double? EcmStrengthMultiplier { get; init; }
    public SensorStrengths? SensorStrengths { get; init; }
    public double? SensorBoostStrengthMultiplier { get; init; }
    public double? WeaponDisruptionStrengthMultiplier { get; init; }
    public double? SensorDampeningStrengthMultiplier { get; init; }
    public double? EnergyWarfareMultiplier { get; init; }
    public EveEwarReceiver? EwarReceiver { get; init; }
    public RemoteAssistanceSettings? RemoteAssistance { get; init; }
    [JsonIgnore]
    public bool HasOnlineDefenderInterception=>Coverage.Any(c=>c.EffectId==103&&c.Status=="outside_static_projection"&&c.Reason==EveDefenderStock.InterceptionScope);
    [JsonIgnore]
    public string? WeaponNominalDpsUnavailableReason=>!StaticCoverageComplete?"STATIC_COVERAGE_INCOMPLETE":BombLaunchers.Count>0?"BOMB_REACTIVATION_POLICY_REQUIRED":HasOnlineDefenderInterception?EveDefenderStock.InterceptionScope:Coverage.Any(c=>c.Reason==EveBreacherPodLoading.OutputUnavailable&&c.Status=="outside_static_projection")?EveBreacherPodLoading.OutputUnavailable:null;
    public string? NominalDpsUnavailableReason=>!StaticCoverageComplete?"STATIC_COVERAGE_INCOMPLETE":FighterEntities.Values.Any(f=>f.Deployed)?"FIGHTER_TOTAL_DPS_POLICY_REQUIRED":WeaponNominalDpsUnavailableReason;
    public double? WeaponNominalDps=>WeaponNominalDpsUnavailableReason is null?AttributeEvaluator.Finite(Weapons.Values.Sum(w=>w.NominalDps)+Smartbombs.Values.Sum(w=>w.NominalDps)):null;
    public double? DroneNominalDps=>StaticCoverageComplete?AttributeEvaluator.Finite(Drones.Values.Where(d=>d.Deployed).Sum(d=>d.NominalDps)):null;
    public double? NominalDps => NominalDpsUnavailableReason is null ? AttributeEvaluator.Finite(WeaponNominalDps!.Value+DroneNominalDps!.Value) : null;
    public double? MaximumNominalDps=>NominalDpsUnavailableReason is null?AttributeEvaluator.Finite(Weapons.Values.Sum(w=>w.Entropic?.MaximumDps??w.NominalDps)+Smartbombs.Values.Sum(w=>w.NominalDps)+DroneNominalDps!.Value):null;
    public double? ColdSustainedDps => NominalDpsUnavailableReason is null&&Weapons.Values.All(w=>w.Reload is not null||w.Crystal?.FixedRuntimeSupported==true)
        ? AttributeEvaluator.Finite(Weapons.Values.Sum(w=>w.Reload?.ColdSustainedDps??w.NominalDps)+Smartbombs.Values.Sum(w=>w.NominalDps)+DroneNominalDps!.Value):null;
    public Dictionary<string, DogmaTrace> Attributes { get; init; } = [];
}

public sealed class EveFitting(SdeStore store,bool useAnalysisCache=true,bool compactAnalysis=false)
{
    public const string RuleVersion = "eve-static-dogma-v130";
    private static readonly Dictionary<int, (string Slot, int Capacity)> Slots = new() {
        [12] = ("high",14), [13] = ("mid",13), [11] = ("low",12), [2663] = ("rig",1137) };
    internal static (string Slot,int Capacity)? SlotMarker(int effect)=>Slots.TryGetValue(effect,out var slot)?slot:null;
    public EveFitAnalysis Analyze(EveFitRequest request,EveMetricContext? metricContext=null)
    {
        // Semantic errors must precede JSON cache-key serialization (which rejects NaN/Infinity).
        // Keep the original context/key: normalizing the key would change valid cache and selection identities.
        _=metricContext?.Normalize();
        if(!useAnalysisCache)return AnalyzeCore(request,metricContext,null);
        if(compactAnalysis){
            var context=(metricContext??new EveMetricContext()).Normalize();context.Output?.Validate();
            var baseContext=context with{Output=null};
            var compiled=WorkbenchGraphCache.For(store).Get(Wire.Hash(new{request,baseContext}),()=>{
                DogmaGraph? graph=null;var basis=AnalyzeCore(request,baseContext,g=>graph=g);return (basis,graph);
            });
            var basis=compiled.Analysis;
            // Unknown dependency footprints retain the original conservative path.
            if(compiled.Graph is null||!basis.StaticCoverageComplete)return new EveFitting(store).Analyze(request,context);
            if(context.Output is null)return basis;
            var result=basis with{MetricContext=context};
            var evaluator=new DogmaEvaluator(compiled.Graph);
            evaluator.SeedValidatedTraces(basis.Attributes.Values);
            return result with{OutputContributions=OutputContributions.Build(store,request,result,compiled.Graph,evaluator)};
        }
        // Output selection changes only reduction/inspector views, not the Dogma graph.
        // Reuse the source-owned, detached base analysis across editor and display queries.
        if(metricContext?.Output?.Selection is {} selection){
            metricContext.Output.Validate();
            var query=metricContext.Output with{Selection=null};
            var empty=query.Target is null&&query.Targets.Count==0&&query.CrystalReferencePolicy is null&&query.FighterBombReferencePolicy is null;
            var basis=Analyze(request,metricContext with{Output=empty?null:query});
            if(basis.OutputContributions is {} output)
                return basis with{MetricContext=metricContext,OutputContributions=output with{
                    Selection=OutputContributions.Aggregate(output.Items,selection),
                    Samples=output.Samples.Select(s=>s with{Selection=OutputContributions.Aggregate(s.Items,selection)}).ToList()}};
            return basis with{MetricContext=metricContext};
        }
        return EveAnalysisCache.For(store).Get(Wire.Hash(new{request,metricContext=metricContext??new EveMetricContext(),compactAnalysis}),()=>AnalyzeCore(request,metricContext,null));
    }
    public EveAttributeInspection InspectAttributes(EveFitRequest request,List<EveAttributeQuery> queries,EveMetricContext? context=null){
        if(queries is null||queries.Count is <1 or >256||queries.Any(q=>q is null||string.IsNullOrWhiteSpace(q.ItemId)||q.ItemId.Length>160||q.AttributeId<=0)
            ||queries.Select(q=>(q.ItemId,q.AttributeId)).Distinct().Count()!=queries.Count)
            throw new EngineException("ATTRIBUTE_QUERY","Use 1..256 distinct object/attribute queries.");
        DogmaGraph? graph=null;var analysis=AnalyzeCore(request,context,g=>graph=g);
        var evaluator=graph is null?null:new DogmaEvaluator(graph);var rows=new List<EveAttributeReadout>();var traces=new Dictionary<string,DogmaTrace>();
        void Include(DogmaTrace t){if(!traces.TryAdd(t.Key,t))return;foreach(var key in t.Dependencies){
            if(analysis.Attributes.TryGetValue(key,out var known))Include(known);
            else if(analysis.StaticCoverageComplete&&evaluator is not null){var slash=key.LastIndexOf('/');Include(evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture)));}
        }}
        foreach(var q in queries){
            var node=graph?.Items.SingleOrDefault(n=>n.Id==q.ItemId);DogmaTrace? trace=null;
            var metadata=store.Contains("dogmaAttributes",q.AttributeId)?EveMetadata.Attribute(store,q.AttributeId):null;
            var key=q.ItemId+"/"+q.AttributeId;string state,reason;
            if(metadata is null){state="unavailable";reason="ATTRIBUTE_DEFINITION_UNKNOWN";}
            else if(!analysis.StaticCoverageComplete&&!analysis.Attributes.ContainsKey(key)){state="blocked_static_dependencies";reason="NO_PROVEN_UNAFFECTED_ATTRIBUTE";}
            else if(node is null){state="unavailable";reason="ATTRIBUTE_OBJECT_UNKNOWN";}
            else{
                try{
                    trace=analysis.Attributes.GetValueOrDefault(key)??evaluator!.Evaluate(q.ItemId,q.AttributeId);
                    if(trace.Origin=="declared_dogma_default"&&!q.AllowDeclaredDefault){trace=null;state="requires_policy";reason="DECLARED_DEFAULT_READ_NOT_REQUESTED";}
                    else{state=trace.Origin=="declared_dogma_default"?"available_declared_default":"available";reason="";Include(trace);}
                }catch(EngineException e){state="unsupported";reason=e.Code;trace=null;}
            }
            rows.Add(new(q,state,reason.Length==0?null:reason,node?.TypeId>0?node.TypeId:null,trace,metadata));
        }
        var manifest=store.Manifest;return new(new(analysis.BuildNumber,analysis.SourceSha256,manifest.IndexSha256,RuleVersion),analysis.FitHash,analysis.StaticCoverageComplete,rows,traces,analysis.Errors,analysis.Warnings,analysis.Coverage);
    }
    public EveCompiledFit Compile(EveFitRequest request,EveMetricContext? metricContext=null)
        =>CompileCore(request,metricContext,false);
    // Offline transitions may remove power/CPU providers. Retain the resulting warning;
    // ordinary compilation and combat admission must still reject resource overflow.
    internal EveCompiledFit CompileOnlineTransition(EveFitRequest request)
        =>CompileCore(request,null,true);
    private EveCompiledFit CompileCore(EveFitRequest request,EveMetricContext? metricContext,bool allowResourceOverflow)
    {
        if(metricContext?.AreaEffectMode is not null)throw new EngineException("EVE_COMPILE_STATIC_CONTEXT","Assumed self reception cannot grant runtime graph admission.");
        if(metricContext?.ReactiveArmorMode is not null)throw new EngineException("EVE_COMPILE_STATIC_CONTEXT","Initial reactive armor is a static query assumption, not a runtime graph state.");
        if(metricContext?.CommandBurstSources is {Count:>0})throw new EngineException("EVE_COMPILE_STATIC_CONTEXT","Assumed static command burst reception cannot grant runtime graph admission.");
        if(metricContext?.PhenomenaSources is {Count:>0})throw new EngineException("EVE_COMPILE_STATIC_CONTEXT","Assumed phenomena reception cannot grant runtime graph admission.");
        if(metricContext?.EcmSources is {Count:>0})throw new EngineException("EVE_COMPILE_STATIC_CONTEXT","Fixed-target ECM probability is static query context, not runtime graph state.");
        if(metricContext?.RemoteRepairSources is {Count:>0}||metricContext?.RemoteRepairDroneSources is {Count:>0})throw new EngineException("EVE_COMPILE_STATIC_CONTEXT","Received remote repair rates are static query context, not runtime delivery.");
        if(metricContext?.RemoteTrackingSources is {Count:>0} || metricContext?.WeaponDisruptionSources is {Count:>0})throw new EngineException("EVE_COMPILE_STATIC_CONTEXT","Weapon interaction overlays are static-analysis context, not runtime graph state.");
        if(metricContext?.RemoteSensorSources is {Count:>0}||metricContext?.SensorDampeningSources is {Count:>0}||metricContext?.EwarSources is {Count:>0})
            throw new EngineException("EVE_COMPILE_STATIC_CONTEXT","Incoming sensor and EWAR effects are static query assumptions, not runtime graph state.");
        DogmaGraph? graph=null;
        var analysis=AnalyzeCore(request,metricContext,g=>graph=g);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||!allowResourceOverflow&&analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
            throw new EngineException("EVE_COMPILE_COVERAGE","Only admitted, resource-valid fixed fitting graphs can be compiled.");
        return new(graph!,analysis,new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,RuleVersion));
    }
    private EveFitAnalysis AnalyzeCore(EveFitRequest request,EveMetricContext? metricContext,Action<DogmaGraph>? capture)
    {
        request=Wire.Clone(request);
        static void Collection<T>(IReadOnlyList<T>? values,string path,int maximum,string code="EVE_FIT_INPUT"){
            if(values is null||values.Count>maximum)throw new EngineException(code,"Use an explicit non-null collection with at most "+maximum+" entries.",new(FieldPath:path));
            for(var i=0;i<values.Count;i++)if(values[i] is null)throw new EngineException(code,"Collection entries must not be null.",new(FieldPath:path+"/"+i));
        }
        Collection(request.Items,"/items",128);Collection(request.Drones,"/drones",128);
        Collection(request.Fighters,"/fighters",128);Collection(request.Implants,"/implants",32);Collection(request.Boosters,"/boosters",32);
        EveBoosters.ValidateInput(request.Boosters);
        Collection(request.Subsystems,"/subsystems",4,"EVE_SUBSYSTEM_INPUT");Collection(request.Tags,"/tags",32,"EVE_FIT_METADATA");
        if(request.Skills is null||request.Skills.Count>1000)throw new EngineException("EVE_FIT_INPUT","Use an explicit non-null skill map with at most 1000 entries.",new(FieldPath:"/skills"));
        for(var i=0;i<request.Fighters.Count;i++){
            var fighter=request.Fighters[i];var path="/fighters/"+i+"/memberIds";
            if(fighter.MemberIds is null||fighter.MemberIds.Count is <1 or >12||fighter.MemberIds.Distinct(StringComparer.Ordinal).Count()!=fighter.MemberIds.Count)
                throw new EngineException("EVE_FIGHTER_MEMBERS","One to twelve distinct, stable member identities required.",new(path,fighter.TypeId,fighter.Id));
            for(var j=0;j<fighter.MemberIds.Count;j++){
                try{FittingCompiler.CheckId(fighter.MemberIds[j]);}
                catch(EngineException e) when(e.Code=="INVALID_ID"){
                    throw new EngineException(e.Code,e.Message,new(path+"/"+j,fighter.TypeId,fighter.Id));
                }
            }
        }
        for(var i=0;i<request.Items.Count;i++)MutationShape(request.Items[i].Mutation,"/items/"+i+"/mutation",request.Items[i].TypeId,request.Items[i].Id);
        for(var i=0;i<request.Drones.Count;i++)MutationShape(request.Drones[i].Mutation,"/drones/"+i+"/mutation",request.Drones[i].TypeId,request.Drones[i].Id);
        if(request.Inventory is {} inputInventory){
            Collection(inputInventory.Cargo,"/inventory/cargo",512,"FIT_INVENTORY_INPUT");
            Collection(inputInventory.Magazines,"/inventory/magazines",128,"FIT_INVENTORY_INPUT");
            Collection(inputInventory.Crystals,"/inventory/crystals",512,"FIT_INVENTORY_INPUT");
            if(inputInventory.SpecialHolds is {} specialHolds){
                Collection(specialHolds,"/inventory/specialHolds",3,"FIT_INVENTORY_SPECIAL_HOLD");
                for(var i=0;i<specialHolds.Count;i++)Collection(specialHolds[i].Cargo,"/inventory/specialHolds/"+i+"/cargo",512,"FIT_INVENTORY_SPECIAL_HOLD");
            }
            if(inputInventory.SpareModules is {} spareModules){
                Collection(spareModules,"/inventory/spareModules",128,"FIT_INVENTORY_INPUT");
                for(var i=0;i<spareModules.Count;i++)MutationShape(spareModules[i].Mutation,"/inventory/spareModules/"+i+"/mutation",spareModules[i].TypeId,spareModules[i].Id);
            }
        }
        static void MutationShape(EveItemMutation? mutation,string path,int typeId,string id){
            if(mutation is not null&&mutation.Attributes is null)
                throw new EngineException("EVE_MUTATION_INPUT","Versioned finite absolute rolled attributes required.",new(path+"/attributes",typeId,id));
        }
        var context=(metricContext??new EveMetricContext()).Normalize();
        if (request.SchemaVersion != 1 || request.BuildNumber != store.Manifest.Source.BuildNumber
            || request.OmittedSkills != "untrained"
            || request.Skills.Any(s => s.Value is < 0 or > 5)) throw new EngineException("EVE_FIT_INPUT", "Use a pinned build and explicit untrained policy for omitted skills.");
        FittingCompiler.CheckId(request.Id);
        EveFitMetadata.Validate(request);
        if(request.Name is not null&&(string.IsNullOrWhiteSpace(request.Name)||request.Name.Length>120)
            ||request.Tags.Count>32||request.Tags.Distinct().Count()!=request.Tags.Count||request.Tags.Any(t=>string.IsNullOrWhiteSpace(t)||t.Length>80))
            throw new EngineException("EVE_FIT_METADATA","Invalid display name or tags.");
        var identities=request.Items.Select(i=>i.Id).Concat(request.Drones.Select(i=>i.Id)).Concat(request.Fighters.Select(i=>i.Id)).Concat(request.Implants.Select(i=>i.Id)).Concat(request.Boosters.Select(i=>i.Id)).ToArray();
        identities=identities.Concat(request.Subsystems.Select(s=>s.Id)).ToArray();
        if (identities.Distinct().Count()!=identities.Length) throw new EngineException("INSTANCE_ID", "Repeated fitting instance.");
        var definitions = EveSourceTemplates.For(store).Definitions(()=>EveDogmaAttributes.Load(store));
        var graph = new DogmaGraph { Definitions = definitions };
        var active = new Dictionary<string,bool>();
        graph.Items.Add(new() { Id="pilot",OwnerId="pilot",ShipId="ship",Attributes=new(){[192]=EveTargetCounts.CharacterBase(store,graph),[1267]=EveCharacter.Base(store,graph,1267),[1277]=EveCharacter.Base(store,graph,1277),[458]=EveCharacter.Base(store,graph,458)} });
        var source = store.Manifest.Source;
        var result = new EveFitAnalysis { BuildNumber=source.BuildNumber,SourceSha256=source.Sha256,FitHash=Wire.Hash(request),MetricContext=context };
        var ship = Add("ship",request.ShipTypeId,"pilot",true,false,false);
        if (ship.CategoryId != 6) throw new EngineException("EVE_SHIP_CATEGORY", "A ship hull is required.");
        try{EveSubsystems.ValidateHull(store,ship,request.Subsystems);}
        catch(EngineException e) when(e.Code=="EVE_SUBSYSTEM_REQUIRED" && request.Subsystems.Count<4){
            result.Errors.Add(new(e.Code,e.Message,"ship"));
        }
        var subsystemSlots=new HashSet<int>();
        foreach(var input in request.Subsystems){
            FittingCompiler.CheckId(input.Id);
            var node=Add("subsystem."+input.Id,input.TypeId,"ship",true,false,false);
            result.Subsystems.Add(EveSubsystems.Validate(store,ship,node,input.Id,subsystemSlots));
        }
        EveTacticalModes.Validate(store,ship,request.TacticalModeTypeId);
        if(request.TacticalModeTypeId is int modeType)Add("mode",modeType,"ship",true,false,false);
        var modules = new Dictionary<string, (EveFitItem Input, DogmaItem Node, int[] Effects)>();
        foreach (var item in request.Items)
        {
            FittingCompiler.CheckId(item.Id);
            if (item.SlotIndex < 0 || item.SlotIndex > 31 || item.Overheated && !item.Online || item.Active && !item.Online)
                throw new EngineException("EVE_ITEM_STATE", item.Id);
            var module = Add("module."+item.Id,item.TypeId,"ship",item.Online,item.Active,item.Overheated);
            if (module.CategoryId != 7) throw new EngineException("EVE_MODULE_CATEGORY", item.Id);
            if(EveHullInstallation.Check(graph,ship,module,item.Id,request.Items.IndexOf(item)) is {} hullIssue)result.Errors.Add(hullIssue);
            if(module.GroupId==589)EveDeployedProbeLoading.ValidateHull(graph,module,ship);
            if(item.Mutation is null&&store.Read("types",item.TypeId).TryGetProperty("isDynamicType",out var dynamic)&&dynamic.ValueKind==JsonValueKind.True)
                throw new EngineException("EVE_MUTATION_REQUIRED","A dynamic module type requires its original item, mutaplasmid and complete rolled values.");
            if(item.Mutation is not null)result.Mutations.Add(item.Id,EveMutations.Apply(store,module,item));
            var effects = Effects(module).Select(e => SdeCompiler.Integer(e,"effectID")).ToArray();
            if(item.Active||item.Overheated){
                var stateDiscovery=EveModuleConfigurations.Describe(store,item.TypeId,module.GroupId);
                if(item.Active&&stateDiscovery.States["active"].State=="not_applicable")
                    result.Errors.Add(new("MODULE_ACTIVE_NOT_APPLICABLE","Requested Active on a module with no declared activation effect.",item.Id));
                if(item.Active&&stateDiscovery.States["active"].State=="unknown")
                    result.Errors.Add(new("MODULE_ACTIVE_STATE_UNRESOLVED","Requested Active has ambiguous or unresolved activation metadata.",item.Id));
                if(item.Overheated&&stateDiscovery.States["overheated"].State=="not_applicable")
                    result.Errors.Add(new("MODULE_OVERHEAT_NOT_APPLICABLE","Requested Overheated on a module with no declared overload effect.",item.Id));
            }
            modules.Add(item.Id,(item,module,effects));
            if (item.ChargeTypeId is int chargeId)
            {
                var charge = Add("charge."+item.Id,chargeId,module.Id,item.Online,item.Active,item.Overheated);
                if (charge.CategoryId != 8) throw new EngineException("EVE_CHARGE_CATEGORY", item.Id);
                module.OtherId=charge.Id; charge.OtherId=module.Id;
                if(EveDefenderStock.Candidate(module,charge))EveDefenderStock.ValidatePair(store,module,charge);
                else if(effects.Any(EveDisruption.Recognized))EveDisruption.ValidateScript(store,graph,module,charge,effects.First(EveDisruption.Recognized));
                else if(effects.Any(EveSensorBoost.Recognized)||effects.Any(EveLocalSensorBoost.Recognized))EveSensorBoost.ValidateScript(store,graph,module,charge);
                else if(effects.Any(EveTrackingScripts.Recognized))EveTrackingScripts.ValidatePair(store,module,charge);
                else if(EveFlexScripts.Group(module.GroupId))EveFlexScripts.ValidatePair(store,module,charge);
                else if(module.GroupId==4807)EveBreacherPodLoading.ValidatePair(store,module,charge);
                else if(module.GroupId==862)EveBombInputs.ValidatePair(store,graph,module,charge);
                else if(module.GroupId==76)EveCapacitorInjector.ValidatePair(store,module,charge);
                else if(EveAncillaryRepairs.Group(module.GroupId))EveAncillaryRepairs.ValidatePair(store,module,charge);
                else if(module.GroupId==899)EveFocusedInterdiction.ValidatePair(store,module,charge);
                else if(module.GroupId==1770)EveCommandBurst.ValidateSourcePair(store,module,charge);
                else if(module.GroupId==481)EveProbeLoading.ValidatePair(store,module,charge);
                else if(module.GroupId==589)EveDeployedProbeLoading.ValidatePair(store,module,charge);
                else if(module.GroupId==483)MiningCrystals.ValidatePair(store,module,charge);
                else EveWeaponBaseline.Analyze(store,item.TypeId,chargeId); // Weapon ammunition admission, never the final fit value.
            }
        }
        // Fitting activation is a declared state, not a guarantee of runtime fuel/payment.
        // An active compressor still needs an active industrial core on this same fitted ship.
        var activeIndustrialCore=modules.Values.Any(m=>m.Input.Online&&m.Input.Active&&m.Node.GroupId==515&&m.Effects.Any(e=>e is 4575 or 8119));
        foreach(var m in modules.Values.Where(m=>m.Input.Online&&m.Input.Active&&m.Node.GroupId==4174&&m.Effects.Contains(EveCompressor.EffectId)))
            if(m.Node.Attributes.TryGetValue(3265,out var requirement)&&requirement.Value==1&&!activeIndustrialCore)
                result.Errors.Add(new("COMPRESSOR_ACTIVE_CORE_REQUIRED","Active compressor requires an active industrial core on the fitted ship.",m.Input.Id){Details=new("/items/"+request.Items.IndexOf(m.Input)+"/active",m.Input.TypeId,m.Input.Id,Dependencies:[m.Node.Id+"/3265"])});
        var drones=new Dictionary<string,(EveFitDrone Input,DogmaItem Node)>();
        var utilityDrones=new Dictionary<string,EveDroneRole>();
        foreach(var input in request.Drones){
            // Controlled drones are owner-scoped entities, not modules fitted at ship location.
            // ShipId retains the carrier binding; inventory/deployment resources are explicit below.
            // This prevents module-only LocationRequiredSkill modifiers (e.g. Mining) leaking into drones.
            FittingCompiler.CheckId(input.Id);var node=Add("drone."+input.Id,input.TypeId,null,true,input.Deployed,false);
            if(EveUtilityDrones.Validate(store,node) is {} role)utilityDrones.Add(input.Id,role);
            if(input.Mutation is null&&store.Read("types",input.TypeId).TryGetProperty("isDynamicType",out var dynamic)&&dynamic.ValueKind==JsonValueKind.True)
                throw new EngineException("EVE_MUTATION_REQUIRED","A dynamic drone type requires its original item, mutaplasmid and complete rolled values.");
            if(input.Mutation is not null)result.Mutations.Add(input.Id,EveMutations.Apply(store,node,input.Id,input.TypeId,input.Mutation));
            drones.Add(input.Id,(input,node));
        }
        var fighters=new Dictionary<string,(EveFitFighter Input,DogmaItem Node)>();
        var fighterBombs=new Dictionary<string,(DogmaItem Node,EveFighterBombResult Source)>();
        foreach(var input in request.Fighters){
            EveFighters.ValidateInput(input);var node=Add("fighter."+input.Id,input.TypeId,null,true,input.Deployed,false);
            _=EveFighterEntities.Validate(store,input.TypeId);fighters.Add(input.Id,(input,node));
            if(node.Attributes.ContainsKey(2324)){
                var bomb=EveFighterBomb.Analyze(store,input.TypeId);
                var charge=Add("fighterBomb."+input.Id,bomb.BombTypeId,node.Id,true,false,false);
                node.OtherId=charge.Id;charge.OtherId=node.Id;
                fighterBombs.Add(input.Id,(charge,bomb));
            }
        }
        var implantSlots=new HashSet<int>();
        foreach(var implant in request.Implants){
            FittingCompiler.CheckId(implant.Id);var node=Add("implant."+implant.Id,implant.TypeId,"pilot",true,false,false);
            var slot=EveImplants.Slot(graph,node);result.Implants.Add(new(implant.Id,implant.TypeId,slot));
            if(!implantSlots.Add(slot))result.Errors.Add(new("IMPLANT_SLOT_OCCUPIED",$"Implant slot {slot} is already occupied.",implant.Id));
        }
        var boosters=new Dictionary<string,(EveFitBooster Input,DogmaItem Node,int Slot,Dictionary<int,int> Chances)>();
        var boosterSlots=new HashSet<int>();
        foreach(var input in request.Boosters){
            FittingCompiler.CheckId(input.Id);var node=Add("booster."+input.Id,input.TypeId,"pilot",true,false,false);
            var slot=EveBoosters.Slot(graph,node);var chances=new Dictionary<int,int>();
            foreach(var reference in Effects(node)){
                var eid=SdeCompiler.Integer(reference,"effectID");var effect=store.Read("dogmaEffects",eid);
                if(EveBoosters.ChanceAttribute(effect) is int chance)chances.Add(eid,chance);
            }
            EveBoosters.ValidateSelection(input,request.Boosters.IndexOf(input),chances);
            if(!boosterSlots.Add(slot))result.Errors.Add(new("BOOSTER_SLOT_OCCUPIED",$"Booster slot {slot} is already occupied.",input.Id));
            boosters.Add(node.Id,(input,node,slot,chances));
        }
        // Required skills enter even at zero so per-level hull attributes cannot retain an accidental one-level bonus.
        var pending = new Queue<int>(request.Skills.Keys.Concat(graph.Items.SelectMany(i=>i.RequiredSkills.Keys)).Distinct());
        var seen = new HashSet<int>();
        while (pending.TryDequeue(out var id))
        {
            if (!seen.Add(id)) continue;
            if (seen.Count > 1000) throw new EngineException("EVE_SKILL_GRAPH", "Skill dependency budget exceeded.");
            var skill = Add("skill."+id,id,"pilot",true,false,false);
            if (skill.CategoryId != 16) throw new EngineException("EVE_SKILL_CATEGORY", id.ToString());
            skill.Attributes[280] = new(request.Skills.GetValueOrDefault(id),request.Skills.ContainsKey(id)?"pilot_skill_level":"omitted_skill_policy_untrained");
            foreach (var prerequisite in skill.RequiredSkills.Keys) pending.Enqueue(prerequisite);
        }
        // Internal ability payloads retain selector skills but are not pilot-installed ammunition.
        foreach (var item in graph.Items.Where(i=>i.TypeId!=0 && !fighterBombs.Values.Any(b=>b.Node.Id==i.Id) && (i.CategoryId!=16 || request.Skills.GetValueOrDefault(i.TypeId)>0)))
            foreach (var (skill,level) in item.RequiredSkills)
                if (request.Skills.GetValueOrDefault(skill)<level) result.Errors.Add(new("SKILL_REQUIRED",$"{item.Id} requires {skill} level {level}.",item.Id){
                    Details=new("/skills/"+skill,item.TypeId,item.Id,"skill_level",request.Skills.GetValueOrDefault(skill),level,skill,[item.Id,"skill."+skill])});

        foreach (var item in graph.Items.Where(i=>i.TypeId!=0).ToArray())
        foreach (var reference in Effects(item))
        {
            var eid = SdeCompiler.Integer(reference,"effectID"); var effect = store.Read("dogmaEffects",eid);
            var name = effect.GetProperty("name").GetString()!; var category = SdeCompiler.Integer(effect,"effectCategoryID");
            void Status(string status,string? reason=null,int? targets=null)=>result.Coverage.Add(new(item.Id,eid,name,status,reason,targets));
            var isBooster=boosters.TryGetValue(item.Id,out var booster);
            var selected=!isBooster||!booster.Chances.ContainsKey(eid)||booster.Input.EnabledSideEffects.Contains(eid);
            if(isBooster&&category!=0){Status("unsupported_static","BOOSTER_EFFECT_CATEGORY");continue;}
            if(item.CategoryId==20&&!isBooster){
                if(EveImplants.NonCombatEffect(effect) is {} noncombat){Status(noncombat.Status,noncombat.Reason);continue;}
                if(category is 1 or 2 or 5){Status("unsupported_static","IMPLANT_ACTIVATION_UNSUPPORTED");continue;}
            }
            if (eid==132 && item.CategoryId==16) { Status("external_skill_state","Trained level is an explicit pilot input; training progression is outside this projection."); continue; }
            if (Slots.ContainsKey(eid) || eid is 16 or 40 or 42) { Status("installation_marker"); continue; }
            if(item.CategoryId==18&&utilityDrones.Values.Any(r=>r.EffectId==eid)&&EveUtilityDrones.Definition(item.GroupId,eid) is not null){
                Status("outside_static_projection","Verified utility drone source parameters; target application and native battle lifecycle remain explicit unsupported capabilities.");continue;
            }
            if(item.CategoryId==7&&item.GroupId==53&&eid==10){
                try{EveCrystals.ValidateActivation(item,effect,reference.GetProperty("isDefault").GetBoolean());Status("outside_static_projection","Energy turret activation; installed crystal lifecycle is projected separately.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==32&&eid is 3772 or 3773 or 3774){
                try{var added=EveSubsystems.Modifiers(item,eid,effect);graph.Modifiers.AddRange(added);Status(eid==3772?"installation_marker":"applied_static",EveSubsystems.RuleVersion,added.Count);}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&item.GroupId==862&&eid==101){
                try{EveBombInputs.ValidateLauncher(store,graph,item);Status("outside_static_projection","Verified bomb launcher source; flight, utility and cooldown lifecycle require a native runtime adapter.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==8&&EveBombInputs.ChargeGroup(item.GroupId)&&eid==2971){Status("outside_static_projection","Verified bomb payload inputs; signature application, layered body, utility and flight lifecycle are not yet assembled.");continue;}
            if(item.CategoryId==7&&item.GroupId==76&&eid==48){
                try{EveCapacitorInjector.Validate(item,effect);Status("outside_static_projection","Capacitor injection requires explicit finite supply and cycle policy.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(eid==38){
                try{EveSmartbomb.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());Status("outside_static_projection","Verified smartbomb source; spatial delivery requires an explicit runtime policy.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(eid==8037){
                try{EveVorton.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());Status("outside_static_projection","Verified Vorton source; nominal DPS counts one target, receiver application and arcs require runtime admission.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(eid==6995){
                try{EveEntropic.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());Status("outside_static_projection","Verified entropic cold damage and ramp inputs; stateful cycles require the native runtime policy.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&EveLocalSensorBoost.Recognized(eid)){
                try{EveLocalSensorBoost.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());
                    if(active.GetValueOrDefault(item.Id)){var sensorModifiers=EveLocalSensorBoost.Modifiers(item);graph.Modifiers.AddRange(sensorModifiers);Status("applied_static","Validated local sensor modifiers.",sensorModifiers.Count);}else Status("inactive_state");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&EveEnergy.Recognized(eid)){
                try{EveEnergy.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());
                    Status("outside_static_projection","Verified energy source inputs; target conditions, distance and delivery require a runtime adapter.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}
                continue;
            }
            if(item.CategoryId==7&&EveEwar.Recognized(eid)){
                try{EveEwar.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());
                    Status("outside_static_projection","Verified targeted EWAR source inputs; target application, resistance and lifecycle require a runtime adapter.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}
                continue;
            }
            if(item.CategoryId==8&&item.GroupId==908&&eid is 6848 or 6849){
                try{EveFocusedInterdiction.ValidateTarget(effect,eid);Status("outside_static_projection","Focused target selectors retained; no target application or combat admission.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&eid==3380){
                try{EveInterdictionEmitter.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());if(active.GetValueOrDefault(item.Id)){graph.Modifiers.AddRange(EveInterdictionEmitter.Modifiers(item));Status("applied_static",EveInterdictionEmitter.RuleVersion,2);}else Status("inactive_state");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&eid==8117){
                try{EveNullifier.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());if(active.GetValueOrDefault(item.Id)){graph.Modifiers.AddRange(EveNullifier.Modifiers(item));Status("applied_static","native-nullifier-input-v1",1);}else Status("inactive_state");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&eid==8121){
                try{EveWarpStabilizer.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());
                    if(active.GetValueOrDefault(item.Id)){graph.Modifiers.AddRange(EveWarpStabilizer.Modifiers(item));Status("applied_static",EveWarpStabilizer.RuleVersion,1);}else Status("inactive_state");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&EveWarpDisruption.Recognized(eid)){
                try{EveWarpDisruption.Validate(store,graph,item,effect,reference.GetProperty("isDefault").GetBoolean());Status("outside_static_projection","Verified warp disruption source and target rules; warp state, immunity and propulsion stopping require runtime adapters.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&EveDisruption.Recognized(eid)){
                try{EveDisruption.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());
                    Status("outside_static_projection","Verified disruption source and fixed script inputs; target application needs a runtime adapter.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}
                continue;
            }
            if(item.CategoryId==7&&EveSensorBoost.Recognized(eid)){
                try{EveSensorBoost.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());Status("outside_static_projection","Verified remote sensor assistance source and fixed script inputs; target application belongs to runtime.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&EveEcm.Recognized(eid)){
                try{EveEcm.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());Status("outside_static_projection","Verified racial ECM source inputs; fixed-target probability requires explicit receiving context, delivery and lifecycle require runtime.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&EveRepairs.Recognized(eid)){
                try{
                    EveRepairs.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());
                    if(EveAncillaryRepairs.Recognized(eid))EveAncillaryRepairs.Bind(graph,item,eid);
                    Status("outside_static_projection","Verified repair input projection; target application and HP restoration belong to the combat repair scheduler.");
                }catch(EngineException e){Status("unsupported_static",e.Code);}
                continue;
            }
            if(item.CategoryId==87&&eid is 6465 or 6431 or 6441 or 6442 or 6485 or 6434 or 6435 or 6436 or 6437 or 6439 or 6464){
                if(SdeCompiler.Array(effect,"modifierInfo").Any())Status("unsupported_static","FIGHTER_ABILITY_MODIFIERS_UNSUPPORTED");
                else Status("outside_static_projection","Fitted primary weapon is projected separately; other abilities and their timing require runtime policy.");
                continue;
            }
            if(eid==2971&&fighterBombs.Values.Any(b=>b.Node.Id==item.Id)){
                Status("outside_static_projection","Sourced internal fighter bomb; projectile lifecycle requires an explicit battle adapter.");continue;
            }
            if(item.CategoryId==7&&item.GroupId==1770&&eid is 6732 or 6733 or 6734 or 6735 or 6736){
                try{
                    if(active.GetValueOrDefault(item.Id)){
                        EveStaticCommandBurst.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());
                        if(item.OtherId is null)Status("outside_static_projection","Unloaded command burst cannot emit; no activation demand or receiver effect.");
                        else if(context.AreaEffectMode=="assume_self_reception")Status("outside_static_projection","Explicit self reception is bound after complete source validation; no emission lifecycle.");
                        else Status("unsupported_static","COMMAND_BURST_STATIC_RECEIVERS_REQUIRE_RUNTIME");
                    }else {EveCommandBurst.ValidateEffect(effect,eid);Status("inactive_state","Verified source; emission and recipient buffs require the runtime experiment.");}
                }
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==8&&item.TypeId==EveDefenderStock.ChargeTypeId&&eid==103){
                var launcher=graph.Items.SingleOrDefault(i=>i.Id==item.OtherId);
                if(launcher is null||!EveDefenderStock.Pair(launcher.TypeId,item.TypeId)||name!="defenderMissileLaunching"||category!=1){
                    Status("unsupported_static","EVE_DEFENDER_SOURCE");continue;
                }
                Status(item.Online?"outside_static_projection":"inactive_state",EveDefenderStock.InterceptionScope);continue;
            }
            if((item.CategoryId==7&&item.GroupId==4807&&eid==101)||(item.CategoryId==8&&item.GroupId==4808&&eid==12174)){
                Status(item.Online?"outside_static_projection":"inactive_state",EveBreacherPodLoading.OutputUnavailable);continue;
            }
            if (category==4 && !item.Online || category==5 && !item.Overheated
                || category is 1 or 2 && (!active.GetValueOrDefault(item.Id) || !reference.GetProperty("isDefault").GetBoolean()&&!(EveStaticJumpPortal.Recognized(eid)&&EveStaticJumpPortal.ReviewedEffect(store,item.TypeId,item.GroupId)==eid)))
            { Status("inactive_state"); continue; }
            if(item.CategoryId==7&&eid==6753&&context.AreaEffectMode=="assume_self_reception"){
                Status("outside_static_projection","Explicit self reception is bound after complete phenomena source validation; no emission lifecycle.");continue;
            }
            if(item.CategoryId==7&&EveStaticMicroJump.Recognized(eid)){
                try{EveStaticMicroJump.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());graph.Modifiers.Add(EveStaticMicroJump.Signature(item.Id+"."+eid+".signature",item.Id,eid));Status("applied_static","Microjump preparation signature only; displacement and interruption require runtime.",1);}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&eid==6063){
                try{EveStaticEntosis.ValidateSensors(graph,item,effect);graph.Modifiers.AddRange(EveStaticEntosis.SensorModifiers(item));
                    Status("unsupported_static","ENTOSIS_SELF_SENSORS_BOUND_ASSISTANCE_AND_EXECUTION_UNVERIFIED",4);}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&eid==EveReactiveArmor.EffectId){
                try{
                    EveReactiveArmor.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());
                    if(context.ReactiveArmorMode!="initial")throw new EngineException("REACTIVE_ARMOR_POLICY_REQUIRED","Choose context.reactiveArmorMode=initial for a sourced initial snapshot; adaptive redistribution remains unsupported.");
                    graph.Modifiers.AddRange(EveReactiveArmor.Modifiers(item.Id));Status("applied_static",EveReactiveArmor.Scope,4);
                }catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&eid==EveEmergencyHullEnergizer.EffectId){
                try{EveEmergencyHullEnergizer.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());graph.Modifiers.AddRange(EveEmergencyHullEnergizer.Modifiers(item.Id));Status("applied_static","Active single-use hull protection snapshot only; burnout and time evolution are not simulated.",4);}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&eid==EveBreachControl.EffectId){
                try{EveBreachControl.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());graph.Modifiers.Add(EveBreachControl.Modifier(item.Id));Status("applied_static","Breach control self damage multiplier only; no breacher pod lifecycle or four-channel EHP conversion.",1);}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==7&&EveStaticUtilityActivation.Recognized(eid)){
                try{EveStaticUtilityActivation.Validate(graph,item,effect,reference.GetProperty("isDefault").GetBoolean());Status("outside_static_projection",eid==EveCompressor.EffectId?"Compressor local parameters only; active core required, discharge binding and item conversion unavailable.":EveStaticUtilityActivation.RuleVersion+": local parameters and assumed-cycle capacitor only; target outcome requires runtime.");}
                catch(EngineException e){Status("unsupported_static",e.Code);}continue;
            }
            if(item.CategoryId==8&&item.GroupId is 394 or 395 or 396&&eid==104&&name=="fofMissileLaunching"&&category==1){
                Status("outside_static_projection","Static auto-targeting missile payload; automatic target acquisition is not simulated.");continue;
            }
            if(item.CategoryId==8&&item.GroupId==479&&eid==3793&&name=="probeLaunching"&&category==1){
                Status("outside_static_projection","Scanner probe loading only; deployment and scanning are not simulated.");continue;
            }
            if(item.CategoryId==8&&EveDeployedProbeLoading.ChargeGroup(item.GroupId)&&eid==127&&name=="torpedoLaunching"&&category==1){
                Status("outside_static_projection",EveDeployedProbeLoading.Family(item.GroupId)+": static loading only; independent deployment and field lifecycle require a runtime adapter.");continue;
            }
            if(item.CategoryId==7&&item.GroupId==589&&eid==101&&name=="useMissiles"&&category==1){
                Status("outside_static_projection","Sphere-launcher deployment is not a missile damage formula or a static field effect.");continue;
            }
            if (eid is 9 or 34 or 101 && category is 1 or 2) { Status("outside_static_projection","Weapon activation lifecycle is not simulated by this query."); continue; }
            if(eid==10&&item.CategoryId==18&&item.GroupId==100){Status("outside_static_projection","Drone attack lifecycle is outside this static projection.");continue;}
            if (category is not (0 or 1 or 2 or 4 or 5)) { Status("unsupported_static","EFFECT_CATEGORY"); continue; }
            var modifiers = SdeCompiler.Array(effect,"modifierInfo").ToArray();
            if (modifiers.Length==0)
            {
                if(eid==848&&item.CategoryId==16&&item.TypeId==11579){
                    if(category!=0||name!="cloakingTargetingDelayBonusPostPercentCloakingTargetingDelayBonusForShipModulesRequiringCloaking"){
                        Status("unsupported_static","EVE_CLOAK_SKILL_METADATA");continue;
                    }
                    var targets=DogmaScope.Select(graph.Items,item,"shipID","LocationRequiredSkillModifier",skillId:11579);
                    foreach(var target in targets)graph.Modifiers.Add(new($"{item.Id}.{eid}.{target.Id}",item.Id,619,target.Id,560,6,false,eid));
                    Status(targets.Count==0?"resolved_no_targets":"applied_static","Cloaking skill targeting-delay attribute only; no invisibility or decloak runtime.",targets.Count);continue;
                }
                if (eid is 6730 or 6731)
                {
                    try {
                        var propulsion = EvePropulsion.Compile(graph,item,eid);
                        graph.Modifiers.AddRange(propulsion);
                        Status("applied_static",EvePropulsion.RuleVersion,propulsion.Count);
                    }
                    catch (EngineException e) { Status("unsupported_static",e.Code); }
                    continue;
                }
                // Explicit adapters for conventional missile-family damage skills; unknown imperative effects remain blocked.
                if(eid==1851&&item.CategoryId==16&&item.TypeId is 20209 or 20210 or 20211 or 20212 or 20213 or 25718&&category==0&&name=="selfRof")
                {
                    // Missile specializations: source descriptions restrict the bonus to modules requiring
                    // this skill. Effect 163 already scales rofBonus (293) by level; do not scale twice.
                    var targets=DogmaScope.Select(graph.Items,item,"charID","OwnerRequiredSkillModifier",skillId:item.TypeId).Where(t=>t.CategoryId==7).ToArray();
                    foreach(var target in targets)graph.Modifiers.Add(new($"{item.Id}.{eid}.{target.Id}",item.Id,293,target.Id,51,6,false,eid));
                    Status(targets.Length==0?"resolved_no_targets":"applied_static","Missile specialization cycle bonus only on modules requiring the specific skill.",targets.Length);
                }
                else if (eid is 660 or 661 or 662 or 668 && item.CategoryId==16 && item.TypeId is 3320 or 3321 or 3322 or 3324 or 3325 or 3326 or 25719)
                {
                    var attr = eid switch {660=>114,661=>116,662=>118,_=>117};
                    var targets=DogmaScope.Select(graph.Items,item,"charID","OwnerRequiredSkillModifier",skillId:item.TypeId);
                    foreach (var target in targets)
                        graph.Modifiers.Add(new($"{item.Id}.{eid}.{target.Id}",item.Id,292,target.Id,attr,6,false,eid));
                    Status(targets.Count==0?"resolved_no_targets":"applied_static","Explicit missile-family damage adapter.",targets.Count);
                }
                else if(eid==1730&&item.CategoryId==16&&item.TypeId is 24241 or 33699 or 3441 or 23594 or 12484 or 12485 or 12486 or 12487 or 60515){
                    var targets=DogmaScope.Select(graph.Items,item,"charID","OwnerRequiredSkillModifier",skillId:item.TypeId).Where(t=>t.CategoryId==18&&t.GroupId==100).ToArray();
                    foreach(var target in targets)graph.Modifiers.Add(new($"{item.Id}.{eid}.{target.Id}",item.Id,292,target.Id,64,6,false,eid));
                    Status(targets.Length==0?"resolved_no_targets":"applied_static","Explicit combat drone operation/specialization damage adapter, selected by actual required skill.",targets.Length);
                }
                else Status("unsupported_static","IMPERATIVE_EFFECT_ADAPTER_MISSING");
                continue;
            }
            var additions = new List<DogmaModifier>();
            try
            {
                for (var i=0;i<modifiers.Length;i++)
                {
                    var m=modifiers[i];
                    var op=DogmaDeclarativeModifiers.Operation(m);
                    var targets=EveSemanticTargets.Resolve(store,graph,item,eid,i,m,result.SemanticBindings);
                    foreach (var target in targets)
                        additions.Add(DogmaDeclarativeModifiers.Bind(item,eid,i,m,target,op,item.CategoryId==7&&item.Id!="mode"&&category!=5));
                }
                if(selected){graph.Modifiers.AddRange(additions); Status(additions.Count==0?"resolved_no_targets":"applied_static",targets:additions.Count);}
                else Status("inactive_side_effect","Explicit static planning selection; consumption rolls are separate.",additions.Count);
            }
            catch (EngineException e) { Status("unsupported_static",e.Code); }
        }
        var burstSources=context.CommandBurstSources?.ToList()??[];
        var phenomenaSources=context.PhenomenaSources?.ToList()??[];
        if(context.AreaEffectMode=="assume_self_reception"){
            var area=modules.Values.Where(m=>m.Effects.Contains(6753)||m.Node.GroupId==1770&&m.Effects.Any(EveStaticCommandBurst.Recognized)).ToArray();
            var areaIds=area.Select(m=>m.Input.Id).ToHashSet(StringComparer.Ordinal);
            // Freeze only area-source activation flags for source parameter compilation.
            // The authored request and all other fitting states stay intact.
            var sourceFit=request with{Items=request.Items.Select(i=>areaIds.Contains(i.Id)?i with{Active=false}:i).ToList()};
            foreach(var (input,node,effects) in area.Where(m=>m.Input.Online&&m.Input.Active)){
                var localSource=new EveStaticCommandBurstSource("self:"+input.Id,sourceFit,input.Id);
                if(effects.Contains(6753))phenomenaSources.Add(localSource);
                else if(input.ChargeTypeId is not null)burstSources.Add(localSource);
            }
        }
        if(burstSources.Count>0)result=result with{StaticCommandBursts=EveStaticCommandBurstContext.Apply(store,graph,burstSources)};
        if(phenomenaSources.Count>0)result=result with{StaticPhenomena=EveStaticPhenomena.Apply(store,graph,phenomenaSources)};
        var hasSensorContext=context.RemoteSensorSources is {Count:>0}||context.SensorDampeningSources is {Count:>0};
        var hasEwarContext=context.EwarSources is {Count:>0};
        var hasEcmContext=context.EcmSources is {Count:>0};
        var hasRemoteRepairContext=context.RemoteRepairSources is {Count:>0}||context.RemoteRepairDroneSources is {Count:>0};
        if((hasSensorContext||hasEwarContext||hasEcmContext||hasRemoteRepairContext)&&!result.StaticCoverageComplete)
            throw new EngineException("EVE_INCOMING_CONTEXT_INCOMPLETE","Incoming effects require complete static target coverage; unresolved receiver attributes are not assumed.",new(FieldPath:"/context"));
        var hasWeaponContext=context.RemoteTrackingSources is {Count:>0}||context.WeaponDisruptionSources is {Count:>0};
        if(hasWeaponContext&&!result.StaticCoverageComplete)
            throw new EngineException("EVE_WEAPON_CONTEXT_INCOMPLETE","Incoming weapon effects require a complete static target graph; unresolved receiver attributes are not assumed.",new(FieldPath:"/context"));
        var unresolved=result.StaticCoverageComplete?null:OutputContributions.UnresolvedTargets(store,graph,result);
        var occupied=new HashSet<(string,int)>();
        var slotChecks=new List<(string Id,string Slot,int Index,int Capacity)>();
        foreach (var (input,node,effects) in modules.Values)
        {
            var markers=effects.Where(Slots.ContainsKey).ToArray();
            if (markers.Length!=1) {result.Errors.Add(new("SLOT_UNSUPPORTED","Module needs exactly one supported slot marker.",input.Id));continue;}
            var (slot,capacity)=Slots[markers[0]];
            if (!occupied.Add((slot,input.SlotIndex))) result.Errors.Add(new("SLOT_OCCUPIED",slot,input.Id){Details=new("/items/"+request.Items.IndexOf(input)+"/slotIndex",input.TypeId,input.Id,slot)});
            slotChecks.Add((input.Id,slot,input.SlotIndex,capacity));
            if (slot=="rig" && !input.Online) result.Errors.Add(new("RIG_OFFLINE","Rigs cannot be offlined.",input.Id));
            if (node.Online)
            {
                graph.Modifiers.Add(new(node.Id+".cpu-load",node.Id,50,"ship",49,2,false,16));
                graph.Modifiers.Add(new(node.Id+".power-load",node.Id,30,"ship",15,2,false,16));
            }
        }
        if (!result.StaticCoverageComplete&&unresolved is null){
            result=result with{OutputContributions=OutputContributions.Blocked(store,request,result)};
            return result with{MetricReadouts=EveMetricReadouts.Build(result)};
        }
        // missileDamageMultiplier (212) is a character-wide scalar. SDE effect 763
        // already combines online module sources on that non-stackable attribute.
        // Bind the resolved scalar once to each mounted missile's damage components;
        // moving the module bonuses directly onto stackable charge HP would lose penalties.
        // The charge owns the binding even when no damage upgrade is online, so module
        // offlining only removes that module's contribution to 212, not unrelated edges.
        foreach(var (_,node,effects) in modules.Values.Where(m=>m.Input.Online&&m.Node.OtherId is not null&&m.Node.GroupId is not(481 or 589 or 4807)&&m.Effects.Contains(101)))
            foreach(var attribute in new[]{114,116,117,118})
                graph.Modifiers.Add(new($"{node.Id}.pilot-missile-damage.{attribute}",node.OtherId!,212,node.OtherId!,attribute,4,false,763,
                    Formula:new(){Operation="reference",ItemId="pilot",AttributeId=212,RequirePositive=true}));
        if(hasWeaponContext)
            result=result with{WeaponInteraction=EveWeaponInteraction.Apply(store,new EveFitting(store),request,graph,
                new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,RuleVersion),result.FitHash,
                context.RemoteTrackingSources??[],context.WeaponDisruptionSources??[])};
        if(hasSensorContext)
            result=result with{SensorInteraction=EveSensorInteraction.Apply(store,new EveFitting(store),request,graph,
                new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,RuleVersion),result.FitHash,
                context.RemoteSensorSources??[],context.SensorDampeningSources??[])};
        if(hasEwarContext)
            result=result with{EwarInteraction=EveEwarInteraction.Apply(store,new EveFitting(store),request,graph,
                new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,RuleVersion),result.FitHash,context.EwarSources!)};
        if(hasEcmContext)
            result=result with{EcmInteraction=EveStaticEcm.Calculate(store,new EveFitting(store),graph,
                new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,RuleVersion),result.FitHash,context.EcmSources!)};
        var evaluator=new DogmaEvaluator(graph);
        // Re-evaluate retained explanation keys against the final shared graph;
        // intermediate family snapshots must not seed stale cross-family dependencies.
        foreach(var key in (result.WeaponInteraction?.Traces.Keys??[]).Concat(result.SensorInteraction?.Traces.Keys??[]).Concat(result.EwarInteraction?.Traces.Keys??[]).Concat(result.EcmInteraction?.Traces.Keys??[]).Distinct()){
            var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));
        }
        if(result.StaticCoverageComplete&&result.StaticPhenomena is {} phenomenonReception)
            foreach(var key in phenomenonReception.Bindings.SelectMany(b=>b.TargetKeys).Distinct()){
                var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));
            }
        // Expose actual bound values even when no aggregate currently reads that attribute.
        // Partial graphs retain their existing dependency filtering and must not force reads.
        if(result.StaticCoverageComplete&&result.StaticCommandBursts is {} reception)
            foreach(var key in reception.Bindings.SelectMany(b=>b.TargetKeys).Distinct()){
                var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));
            }
        if(request.TacticalModeTypeId is int selectedMode)result=result with{TacticalMode=EveTacticalModes.Project(evaluator,ship.TypeId,selectedMode)};
        foreach(var (_,booster) in boosters)result.Boosters.Add(EveBoosters.Project(evaluator,booster.Node,booster.Input,booster.Slot,booster.Chances));
        foreach(var (input,node,effects) in modules.Values.Where(m=>m.Input.Online)){
            if(node.GroupId==76&&input.ChargeTypeId is not null)result.CapacitorInjectors.Add(input.Id,EveCapacitorInjector.Project(evaluator,node,input));
            if(node.GroupId==862&&input.ChargeTypeId is not null)result.BombLaunchers.Add(input.Id,EveBombInputs.Project(store,evaluator,node,graph.Items.Single(i=>i.Id=="charge."+input.Id),input));
            if(effects.Contains(38)&&result.Coverage.Any(c=>c.SourceId==node.Id&&c.EffectId==38&&c.Status=="outside_static_projection")){
                if(input.ChargeTypeId is not null)throw new EngineException("SMARTBOMB_AMMO","Smartbombs do not load ammunition.");
                result.Smartbombs.Add(input.Id,EveSmartbomb.Project(evaluator,node.Id,input.Id,input.TypeId));
            }
            if(effects.Contains(3380)&&input.ChargeTypeId is null)result.InterdictionEmitters.Add(input.Id,EveInterdictionEmitter.Project(evaluator,node,input));
            if(effects.Contains(8117))result.Nullifiers.Add(input.Id,EveNullifier.Project(evaluator,node,input));
            if(effects.Contains(8121))result.WarpStabilizers.Add(input.Id,EveWarpStabilizer.Project(evaluator,node,input));
            var warpEffects=effects.Where(EveWarpDisruption.Recognized).ToArray();
            if(warpEffects.Length>1)throw new EngineException("EVE_WARP_METADATA","Exactly one default warp disruption effect required.");
            if(warpEffects.Length==1)result.WarpDisruption.Add(input.Id,EveWarpDisruption.Project(evaluator,node,input,warpEffects[0]));
            if(effects.Any(EveEcm.Recognized)&&result.Coverage.Any(c=>c.SourceId==node.Id&&EveEcm.Recognized(c.EffectId)&&c.Status=="outside_static_projection"))result.Ecm.Add(input.Id,EveEcm.Project(evaluator,node,input));
            if(effects.Any(EveSensorBoost.Recognized)&&result.Coverage.Any(c=>c.SourceId==node.Id&&EveSensorBoost.Recognized(c.EffectId)&&c.Status=="outside_static_projection"))
                result.SensorBoosts.Add(input.Id,EveSensorBoost.Project(evaluator,node,input));
            var energyEffects=effects.Where(EveEnergy.Recognized).ToArray();
            if(energyEffects.Length>1)throw new EngineException("EVE_ENERGY_METADATA","Exactly one energy effect required.");
            if(energyEffects.Length==1&&result.Coverage.Any(c=>c.SourceId==node.Id&&c.EffectId==energyEffects[0]&&c.Status=="outside_static_projection"))
                result.Energy.Add(input.Id,EveEnergy.Project(evaluator,node,input,energyEffects[0]));
            var disruptionEffects=effects.Where(EveDisruption.Recognized).ToArray();
            if(disruptionEffects.Length>1)throw new EngineException("EVE_DISRUPTION_METADATA","Exactly one weapon disruption effect required.");
            if(disruptionEffects.Length==1&&result.Coverage.Any(c=>c.SourceId==node.Id&&c.EffectId==disruptionEffects[0]&&c.Status=="outside_static_projection"))
                result.Disruption.Add(input.Id,EveDisruption.Project(evaluator,node,input,disruptionEffects[0]));
            var ewarEffects=effects.Where(EveEwar.Recognized).ToArray();
            if(ewarEffects.Length>1)throw new EngineException("EVE_EWAR_UNSUPPORTED","Exactly one targeted EWAR effect required.");
            if(ewarEffects.Length==1&&result.Coverage.Any(c=>c.SourceId==node.Id&&c.EffectId==ewarEffects[0]&&c.Status=="outside_static_projection"))
                result.Ewar.Add(input.Id,EveEwar.Project(evaluator,node,input,ewarEffects[0]));
            var repairEffects=effects.Where(EveRepairs.Recognized).ToArray();
            if(repairEffects.Length>1)throw new EngineException("EVE_REPAIR_UNSUPPORTED","Exactly one repair effect required.");
            if(repairEffects.Length==1)result.Repairs.Add(input.Id,EveRepairs.Project(evaluator,node,input,repairEffects[0]));
        }
        foreach(var (id,slot,index,capacity) in slotChecks)
        {
            if(index>=evaluator.Evaluate("ship",capacity).Value)result.Errors.Add(new("SLOT_UNAVAILABLE",slot,id){Details=new(InstanceId:id,Dependencies:["ship/"+capacity])});
            if(slot=="rig")
            {
                var size=definitions.Values.Single(a=>a.Name=="rigSize").Id;
                if(evaluator.Evaluate("ship",size).Value!=evaluator.Evaluate(modules[id].Node.Id,size).Value)
                    result.Errors.Add(new("RIG_SIZE","Rig size does not match this hull.",id){Details=new(InstanceId:id,Dependencies:["ship/"+size,modules[id].Node.Id+"/"+size])});
            }
        }
        var hardpointResources=new List<ResourceUsage>();
        foreach (var (marker,attribute,label) in new[]{(40,101,"launcher"),(42,102,"turret")})
        {
            var fitted=modules.Values.Where(m=>m.Effects.Contains(marker)).Select(m=>m.Input.Id).Order(StringComparer.Ordinal).ToArray();
            var limit=evaluator.Evaluate("ship",attribute).Value;
            var row=new ResourceUsage(label+"Hardpoints","count",fitted.Length,limit);
            hardpointResources.Add(row);
            if(!row.WithinCapacity)result.Errors.Add(new("HARDPOINT_LIMIT",$"{label}: {row.Used:R} > {row.Capacity:R}; fitted modules: {string.Join(", ",fitted)}"){
                Details=new("/items",request.ShipTypeId,ResourceId:row.Id,Used:row.Used,Limit:row.Capacity,Dependencies:["ship/"+attribute])});
        }
        foreach (var grouped in modules.Values.GroupBy(m=>m.Node.GroupId))
        {
            var limits=grouped.Select(m=>evaluator.Evaluate(m.Node.Id,1544).Value).Where(v=>v>0).ToArray();
            if (limits.Length>0 && grouped.Count()>limits.Min()) result.Errors.Add(new("QUANTITY_LIMIT",$"group {grouped.Key}"){Details=new(Dependencies:grouped.Select(m=>m.Node.Id+"/1544").ToArray())});
            // SDE maxGroupOnline is independent of fitted and active counts. Evaluate
            // the fitted graph so hull/rig modifiers apply; zero explicitly means no limit.
            var onlineModules=grouped.Where(m=>m.Input.Online).ToArray();
            var onlineLimits=onlineModules.Select(m=>evaluator.Evaluate(m.Node.Id,978).Value).Where(v=>v>0).ToArray();
            if(onlineLimits.Length>0&&onlineModules.Length>onlineLimits.Min())result.Errors.Add(new("ONLINE_GROUP_LIMIT",$"group {grouped.Key}"){Details=new(Dependencies:onlineModules.Select(m=>m.Node.Id+"/978").ToArray())});
            var activeModules=grouped.Where(m=>m.Input.Active).ToArray();
            var activeLimits=activeModules.Select(m=>evaluator.Evaluate(m.Node.Id,763).Value).Where(v=>v>0).ToArray();
            if(activeLimits.Length>0&&activeModules.Length>activeLimits.Min())result.Errors.Add(new("ACTIVE_GROUP_LIMIT",$"group {grouped.Key}"){Details=new(Dependencies:activeModules.Select(m=>m.Node.Id+"/763").ToArray())});
        }
        double Read(string item,int attr,int? expectedUnit)
        {
            var trace=evaluator.Evaluate(item,attr);
            if (trace.UnitId!=expectedUnit) throw new EngineException("EVE_UNIT",trace.Key);
            return trace.Value;
        }
        foreach(var row in new[]{new ResourceUsage("cpu","cpu",Read("ship",49,106),Read("ship",48,106)),
            new ResourceUsage("powergrid","pg",Read("ship",15,107),Read("ship",11,107)),
            // Official upgradeCost has no unitID; upgradeCapacity explicitly uses 120. This binding is intentional.
            new ResourceUsage("calibration","scalar",modules.Values.Where(m=>m.Effects.Contains(2663)).Sum(m=>Read(m.Node.Id,1153,null)),Read("ship",1132,120))})
        {
            if(row.Used<0 || row.Capacity<0 || !double.IsFinite(row.Used) || !double.IsFinite(row.Capacity))
                throw new EngineException("EVE_RESOURCE_VALUE",row.Id);
            result.Resources.Add(row);
            if (!row.WithinCapacity) result.Warnings.Add(new("RESOURCE_EXCEEDED",$"{row.Id}: {row.Used:R} > {row.Capacity:R}"){
                Details=new("/items",request.ShipTypeId,"ship",row.Id,row.Used,row.Capacity,Dependencies:row.Id switch{"cpu"=>["ship/49","ship/48"],"powergrid"=>["ship/15","ship/11"],_=>["ship/1132"]})});
        }
        result.MetricResourceSourceKeys["calibration"]=modules.Values.Where(m=>m.Effects.Contains(2663))
            .Select(m=>m.Node.Id+"/1153").Order(StringComparer.Ordinal).ToArray();
        foreach(var (input,node,_) in modules.Values.Where(m=>m.Input.ChargeTypeId is not null && m.Input.Online&&!EveAncillaryRepairs.Group(m.Node.GroupId)&&m.Node.GroupId is not(512 or 862 or 76 or 481 or 483 or 589 or 899 or 1770 or 1699 or 1700 or 4807)&&!m.Effects.Any(EveDisruption.Recognized)&&!m.Effects.Any(EveSensorBoost.Recognized)&&!m.Effects.Any(EveLocalSensorBoost.Recognized)&&!m.Effects.Any(EveTrackingScripts.Recognized)))
        {
            var baseline=EveWeaponBaseline.Analyze(store,input.TypeId,input.ChargeTypeId!.Value);
            var entropic=baseline.Mechanism=="entropic_turret_cold_baseline";var vorton=node.GroupId==4060;
            var turret=entropic||baseline.Mechanism=="conventional_turret_baseline";
            var components=new Dictionary<string,double>();
            foreach(var (id,name) in new[]{(114,"em"),(116,"explosive"),(117,"kinetic"),(118,"thermal")})
                components[name]=AttributeEvaluator.Finite(Read("charge."+input.Id,id,113)*(turret||vorton?Read(node.Id,64,104):1));
            var cycle=Read(node.Id,51,101)/1000;
            if(cycle<=0 || components.Values.Any(v=>v<0))throw new EngineException("EVE_WEAPON_VALUE",input.Id);
            var volley=AttributeEvaluator.Finite(components.Values.Sum());
            var projection=turret?new TurretProjection(Read(node.Id,54,1),new(Read(node.Id,160,null),Read(node.Id,620,1),Read(node.Id,158,1))):null;
            if(projection is not null)TurretMath.Validate(projection.Settings);
            var missile=turret||vorton?null:new MissileApplicationSettings(Read("charge."+input.Id,654,1),Read("charge."+input.Id,653,10),Read("charge."+input.Id,1353,null));
            if(missile is not null)MissileMath.Validate(missile);
            // SDE maxVelocity (37) uses legacy unit 11, whose display is m/sec although
            // its unit name says Acceleration. Bind this attribute explicitly; do not reinterpret all unit-11 values.
            var flight=turret||vorton?null:new MissileFlightProjection(Read("charge."+input.Id,37,11),Read("charge."+input.Id,281,101)/1000,Read("charge."+input.Id,9,113))
                {SignatureRadiusMeters=Read("charge."+input.Id,552,1),VelocityUnitBinding="sde_attr37_legacy_unit11_display_m_per_s"};
            if(flight is not null&&(flight.SpeedMetersPerSecond<=0||flight.LifetimeSeconds<=0||flight.Hitpoints<=0))throw new EngineException("EVE_MISSILE_FLIGHT","Positive flight speed, lifetime and HP required.");
            var chargeNode=graph.Items.Single(n=>n.Id=="charge."+input.Id);
            var crystal=node.GroupId==53?EveCrystals.Project(evaluator,chargeNode):null;
            var reloadReason=crystal is not null?"INSTALLED_CRYSTAL_NOT_CONSUMABLE_MAGAZINE":turret&&node.GroupId is not (55 or 74 or 1986)?"TURRET_CHARGE_CONSUMPTION_UNVERIFIED"
                :!node.Attributes.ContainsKey(38)||!chargeNode.Attributes.ContainsKey(161)?"EXPLICIT_VOLUME_REQUIRED"
                :Read(node.Id,56,null)!=1?"ONE_CHARGE_PER_ACTIVATION_REQUIRED":null;
            var reload=reloadReason is null?EveReload.Project(Read(node.Id,38,9),Read(chargeNode.Id,161,9),Read(node.Id,1795,101)/1000,volley,cycle,
                [node.Id+"/38",chargeNode.Id+"/161",node.Id+"/1795",node.Id+"/56",node.Id+"/51"]):null;
            result.Weapons[input.Id]=new(input.Id,input.TypeId,input.ChargeTypeId.Value,baseline.Mechanism,cycle,volley,AttributeEvaluator.Finite(volley/cycle),components)
                {Vorton=vorton?EveVorton.Project(evaluator,node.Id,chargeNode.Id):null,Entropic=entropic?EveEntropic.Project(evaluator,node.Id,volley,cycle):null,Turret=projection,MissileApplication=missile,MissileFlight=flight,Reload=reload,Crystal=crystal,ReloadUnsupportedReason=reloadReason};
        }
        foreach(var (input,node) in drones.Values){
            utilityDrones.TryGetValue(input.Id,out var utility);
            result.DroneEntities[input.Id]=EveUtilityDrones.Entity(evaluator,node,input,utility);
            if(utility is not null){result.UtilityDrones[input.Id]=EveUtilityDrones.Project(store,evaluator,node,input,utility);continue;}
            var components=new Dictionary<string,double>();
            foreach(var (id,name) in new[]{(114,"em"),(116,"explosive"),(117,"kinetic"),(118,"thermal")})
                components[name]=AttributeEvaluator.Finite(Read(node.Id,id,113)*Read(node.Id,64,104));
            var cycle=Read(node.Id,51,101)/1000;var volley=AttributeEvaluator.Finite(components.Values.Sum());
            var volume=Read(node.Id,161,9);var bandwidth=Read(node.Id,1272,128);var droneSignature=Read(node.Id,552,1);
            if(cycle<=0||volume<=0||bandwidth<=0||droneSignature<=0||components.Values.Any(v=>v<0))throw new EngineException("EVE_DRONE_VALUE",input.Id);
            var turret=new TurretProjection(Read(node.Id,54,1),new(Read(node.Id,160,null),Read(node.Id,620,1),Read(node.Id,158,1)));TurretMath.Validate(turret.Settings);
            var droneDefense=ShipMetrics.Analyze(evaluator,context,[],node.Id).Defense;
            var maximumSpeed=Read(node.Id,37,11);var cruiseSpeed=Read(node.Id,508,10);
            if(maximumSpeed<0||cruiseSpeed<0)throw new EngineException("EVE_DRONE_VALUE","Drone velocities must be nonnegative.");
            result.Drones[input.Id]=new(input.Id,input.TypeId,input.Deployed,volume,bandwidth,cycle,volley,AttributeEvaluator.Finite(volley/cycle),components,turret,droneDefense,
                droneSignature,maximumSpeed,cruiseSpeed);
        }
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
        if(fighters.Count>0||ship.Attributes.ContainsKey(2055)){
            result.FighterBay=EveFighters.Bay(evaluator);
            foreach(var (input,node) in fighters.Values){
                var entity=EveFighterEntities.Project(store,evaluator,node,input);result.FighterEntities.Add(input.Id,entity);
                if(entity.PrimaryRole=="attack_m")result.Fighters.Add(input.Id,EveFighters.Project(store,evaluator,node,input));
                else if(entity.PrimaryRole=="missile"){
                    try{result.FighterMissilePrimaries.Add(input.Id,EveFighterEntities.Missile(store,evaluator,node,input,entity));}
                    catch(EngineException e){result.FighterReadoutIssues.Add(input.Id,new(e.Code,e.Message,input.Id));}
                }
            }
            foreach(var (id,bomb) in fighterBombs)result.FighterBombs.Add(id,EveFighterBombs.Project(store,evaluator,fighters[id].Node,bomb.Node,id,bomb.Source));
            EveFighters.AddResources(result);
        }
        var consumers=new List<CapacitorConsumer>();
        foreach(var (input,node,_) in modules.Values.Where(m=>m.Input.Active&&m.Input.Online))
        {
            if(node.GroupId==512&&input.ChargeTypeId is not null){
                result.CapacitorContributions.Add(new(input.Id,101,"unavailable","DEFENDER_INTERCEPTION_PAYMENT_UNVERIFIED",null,[node.Id+"/6",node.Id+"/51"]));continue;
            }
            if(node.GroupId==899&&input.ChargeTypeId is not null){
                result.CapacitorContributions.Add(new(input.Id,3380,"unavailable","HIC_SCRIPT_PAYMENT_UNVERIFIED",null,[node.Id+"/6","charge."+input.Id+"/1319"]));continue;
            }
            var defaults=Effects(node).Where(e=>e.GetProperty("isDefault").GetBoolean()).ToArray();
            if(EveStaticJumpPortal.ReviewedEffect(store,node.TypeId,node.GroupId) is int portal){
                result.CapacitorContributions.Add(new(input.Id,portal,"unavailable","JUMP_PORTAL_CONTINUOUS_PAYMENT_POLICY_UNVERIFIED",null,[node.Id+"/6",node.Id+"/1002"]));continue;
            }
            if(defaults.Length!=1){result.CapacitorContributions.Add(new(input.Id,null,"unavailable","EVE_CAPACITOR_DEFAULT_EFFECT",null,[]));continue;}
            var eid=SdeCompiler.Integer(defaults[0],"effectID");
            if(eid==6753){result.CapacitorContributions.Add(new(input.Id,eid,"unavailable","PHENOMENA_ACTIVATION_PAYMENT_POLICY_UNVERIFIED",null,[node.Id+"/6",node.Id+"/73",node.Id+"/2535"]));continue;}
            if(eid==48){if(input.ChargeTypeId is null)result.Warnings.Add(new("ACTIVATION_NO_CHARGE","Unloaded capacitor injector cannot deliver energy.",input.Id));continue;}
            if(eid is 10 or 34 or 101 or 6995 or 8037 && input.ChargeTypeId is null)
            {result.Warnings.Add(new("ACTIVATION_NO_CHARGE","An unloaded weapon cannot consume activation capacitor.",input.Id));continue;}
            var effect=store.Read("dogmaEffects",eid);
            var keys=new List<string>();
            try{
                if(EveStaticCommandBurst.Recognized(eid)){
                    EveStaticCommandBurst.Validate(graph,node,effect,true);
                    if(input.ChargeTypeId is null){result.Warnings.Add(new("ACTIVATION_NO_CHARGE","An unloaded command burst has no activation demand; no recipients are projected.",input.Id));continue;}
                }
                if(!effect.TryGetProperty("durationAttributeID",out var duration)||!effect.TryGetProperty("dischargeAttributeID",out var cost))
                    throw new EngineException("EVE_CAPACITOR_EFFECT","Activation timing or discharge metadata is not verified; missing is not zero.");
                keys.Add(node.Id+"/"+duration.GetInt32());keys.Add(node.Id+"/"+cost.GetInt32());
                if(eid==EveEmergencyHullEnergizer.EffectId){
                    EveEmergencyHullEnergizer.Validate(graph,node,effect,true);
                    _=Read(node.Id,6,114);_=Read(node.Id,73,101);
                    throw new EngineException(EveEmergencyHullEnergizer.NonperiodicReason,"This module burns out after one use. Source cost and active duration are known, but a repeating-load steady state does not apply.");
                }
                if(eid==6063)throw new EngineException("CAPACITOR_TIMING_POLICY_REQUIRED","Entosis warmup and fuel policy requires separate validation.");
                var seconds=Read(node.Id,duration.GetInt32(),101)/1000;var discharge=Read(node.Id,cost.GetInt32(),114);
                if(seconds<=0||discharge<0)throw new EngineException("EVE_CAPACITOR_EFFECT","Invalid cycle or discharge.");
                var consumer=eid==8117?result.Nullifiers[input.Id].Consumer:eid==8121?result.WarpStabilizers[input.Id].Consumer:new(input.Id,eid,discharge,seconds,AttributeEvaluator.Finite(discharge/seconds));
                if(EveStaticMicroJump.Recognized(eid)){
                    keys.Add(node.Id+"/669");consumer=EveStaticMicroJump.Consumer(input.Id,eid,discharge,seconds,Read(node.Id,669,101)/1000);
                }
                if(eid is 8117 or 8121)keys.Add(node.Id+"/669");
                if(EveStaticCommandBurst.Recognized(eid))consumer=EveStaticCommandBurst.Consumer(input.Id,eid,discharge,seconds);
                if(EveBurstProjector.Recognized(eid))consumer=EveBurstProjector.Consumer(input.Id,eid,discharge,seconds);
                consumers.Add(consumer);result.CapacitorContributions.Add(new(input.Id,eid,"available",null,consumer,keys));
            }catch(EngineException e){
                result.CapacitorContributions.Add(new(input.Id,eid,"unavailable",e.Code,null,keys));
                result.Warnings.Add(new(e.Code,e.Message,input.Id){Details=new("/items/"+request.Items.IndexOf(input)+"/active",input.TypeId,input.Id,Dependencies:keys)});
            }
        }
        var metrics=ShipMetrics.Analyze(evaluator,context,consumers);
        if(result.CapacitorInjectors.Values.Any(i=>i.Active))metrics.Capacitor=metrics.Capacitor with{Scope="constant_average_load_only_injection_requires_explicit_ammunition_and_timing"};
        if(result.Repairs.Values.Any(r=>r.Active&&r.Ancillary is not null))metrics.Capacitor=metrics.Capacitor with{Scope="constant_selected_charge_reference_ancillary_depletion_reload_and_injection_not_simulated"};
        if(consumers.Any(c=>EveBurstProjector.Recognized(c.EffectId)))metrics.Capacitor=metrics.Capacitor with{Scope=metrics.Capacitor.Scope+";burst_projector_manual_reactivation_fuel_warning_and_recipient_lifecycle_not_simulated"};
        var blocked=Read("ship",854,137);
        if(blocked is not (0 or 1))throw new EngineException("EVE_ASSISTANCE_VALUE","Official disallowAssistance must be zero or one.");
        var assistance=new RemoteAssistanceSettings(blocked==0,Read("ship",2116,108));RemoteRepairMath.ValidateReceiver(assistance);
        var energyWarfare=Read("ship",2045,108);EnergyWarfare.Validate(energyWarfare);
        VortonReceiver.Evaluate(evaluator,"ship");FighterMissileReceiver.Evaluate(evaluator,"ship");
        foreach(var drone in graph.Items.Where(i=>i.CategoryId==18)){VortonReceiver.Evaluate(evaluator,drone.Id);FighterMissileReceiver.Evaluate(evaluator,drone.Id);}
        evaluator.EvaluateAll(includeUnusedSkills:!compactAnalysis);
        if(result.StaticCoverageComplete&&modules.Values.Any(m=>m.Effects.Contains(EveBreachControl.EffectId)))_=Read("ship",6255,108);
        var signature=Read("ship",552,1);
        if(signature<=0)throw new EngineException("EVE_SIGNATURE","Positive signature radius required.");
        var motionReason=new[]{4,70,37}.All(ship.Attributes.ContainsKey)?null:"EXPLICIT_MASS_INERTIA_SPEED_REQUIRED";
        var motion=motionReason is null?EveMotion.Project(Read("ship",4,2),Read("ship",70,104),Read("ship",37,11)):null;
        var ewarReceiver=EveEwar.Receiver(evaluator);
        var weaponDisruption=EveDisruption.Receiver(evaluator);
        var sensorDampening=EveDisruption.Receiver(evaluator,2112);
        var sensorBoost=EveDisruption.Receiver(evaluator,2135);
        var ecm=EveDisruption.Receiver(evaluator,2253);
        var targetCounts=EveTargetCounts.Project(evaluator);
        var nanite=EveNaniteRepair.Project(evaluator);
        _=Read("ship",564,102);
        var sensors=SensorStrength.Read(id=>{var t=evaluator.Evaluate("ship",id);if(t.UnitId!=120)throw new EngineException("EVE_SENSOR_STRENGTH_UNIT",t.Key);return t.Value;});SensorStrength.Validate(sensors);
        capture?.Invoke(graph);
        var capComplete=result.CapacitorContributions.All(c=>c.State=="available");
        result=result with{CapacitorRecharge=metrics.Capacitor.Recharge,CapacitorUnavailableReason=capComplete?null:result.CapacitorContributions.All(c=>c.State=="available"||c.Reason==EveEmergencyHullEnergizer.NonperiodicReason)?EveEmergencyHullEnergizer.NonperiodicReason:"CAPACITOR_CONTRIBUTIONS_INCOMPLETE",NaniteRepair=nanite,TargetCountLimits=targetCounts,EcmStrengthMultiplier=ecm,SensorStrengths=sensors,SensorBoostStrengthMultiplier=sensorBoost,EnergyWarfareMultiplier=energyWarfare,Attributes=evaluator.Traces(),Defense=result.Coverage.Any(c=>c.EffectId==EveReactiveArmor.EffectId&&c.Status=="applied_static")?metrics.Defense with{Scope=EveReactiveArmor.Scope}:metrics.Defense,ShieldRecharge=metrics.Shield,Capacitor=capComplete?metrics.Capacitor:null,SignatureRadiusMeters=signature,Motion=motion,MotionUnsupportedReason=motionReason,RemoteAssistance=assistance,EwarReceiver=ewarReceiver,WeaponDisruptionStrengthMultiplier=weaponDisruption,SensorDampeningStrengthMultiplier=sensorDampening};
        if(request.Inventory is not null){
            var inventory=EveStaticInventory.Project(store,request,evaluator,result.Errors);
            result=result with{Inventory=inventory,Attributes=evaluator.Traces()};
            result.Resources.Add(new("cargo","m3",(double)inventory.UsedCubicMeters,inventory.Capacity.Value));
        }
        result.Resources.AddRange(hardpointResources);
        var output=OutputContributions.Build(store,request,result,graph,evaluator);
        if(unresolved is not null)return OutputContributions.Isolate(result,output,evaluator.Traces(),unresolved);
        result=result with{OutputContributions=output,Attributes=evaluator.Traces()};
        if(hasRemoteRepairContext){
            var interaction=EveStaticRemoteRepair.Calculate(store,new EveFitting(store),graph,result,context.RemoteRepairSources??[]);
            foreach(var key in interaction.Traces.Keys){
                var slash=key.LastIndexOf('/');evaluator.Evaluate(key[..slash],int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));
            }
            result=result with{RemoteRepairInteraction=interaction,Attributes=evaluator.Traces()};
        }
        return result with{MetricReadouts=EveMetricReadouts.Build(result)};

        IEnumerable<JsonElement> Effects(DogmaItem node)=>store.Contains("typeDogma",node.TypeId)?SdeCompiler.Array(store.Read("typeDogma",node.TypeId),"dogmaEffects"):[];
        DogmaItem Add(string id,int type,string? location,bool online,bool activated,bool overheated)
        {
            var node=EveSourceTemplates.For(store).Item(type,()=>{
            var raw=store.Read("types",type); var group=SdeCompiler.Integer(raw,"groupID"); var category=SdeCompiler.Integer(store.Read("groups",group),"categoryID");
            var values=store.ExplicitAttributes(type); var required=EveRequiredSkills.Read(values,type);
            var template=new DogmaItem{Id=id,TypeId=type,GroupId=group,CategoryId=category,OwnerId="pilot",ShipId="ship",LocationId=location,
                Online=online,Overheated=overheated,RequiredSkills=required,
                Attributes=values.ToDictionary(a=>a.Key,a=>new DogmaValue(a.Value,$"typeDogma:{type}:{a.Key}"))};
            foreach(var (field,attribute) in new[]{("capacity",38),("volume",161),("mass",4)})
                if(raw.TryGetProperty(field,out var value)){
                    var number=value.GetDouble();
                    if(!double.IsFinite(number)||number<0)throw new EngineException("EVE_TYPE_PROPERTY",$"{type}:{field}");
                    if(template.Attributes.TryGetValue(attribute,out var explicitValue)&&explicitValue.Value!=number)
                        throw new EngineException("EVE_TYPE_PROPERTY_CONFLICT",$"{type}:{field}");
                    if(!template.Attributes.ContainsKey(attribute))template.Attributes[attribute]=new(number,$"types:{type}:{field}");
                }
            return template;
            }) with{Id=id,LocationId=location,Online=online,Overheated=overheated};
            active[id]=activated; graph.Items.Add(node); return node;
        }
    }
}
