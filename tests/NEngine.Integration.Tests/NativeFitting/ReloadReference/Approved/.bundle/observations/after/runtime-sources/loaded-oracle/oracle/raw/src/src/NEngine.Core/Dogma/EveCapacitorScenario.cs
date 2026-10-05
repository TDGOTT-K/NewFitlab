using NEngine.Core.Data;
using NEngine.Core.Fitting;
using System.Text.Json.Serialization;

namespace NEngine.Core.Dogma;

public sealed record CapacitorActorTiming([property:JsonRequired] string Id,[property:JsonRequired] double FirstAtSeconds,[property:JsonRequired] int Order);
public sealed record CapacitorCounterpart([property:JsonRequired] double CapacityGj,[property:JsonRequired] double AmountGj,
    [property:JsonRequired] double WarfareMultiplier,[property:JsonRequired] double DistanceMeters);
public sealed record CapacitorExternalOperation
{
    public required string Id { get; init; }
    public EveFitRequest? SourceFit { get; init; }
    public string? ModuleId { get; init; }
    public EnergyPayload? Payload { get; init; }
    public double? CycleSeconds { get; init; }
    public double? DistanceMeters { get; init; }
    public double? OptimalMeters { get; init; }
    public double? SourceCapacityGj { get; init; }
    public double? SourceAmountGj { get; init; }
}
public sealed record EveCapacitorScenarioQuery
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public EveMetricContext? Context { get; init; }
    public double HorizonSeconds { get; init; } = 300;
    public double InitialFraction { get; init; } = 1;
    public string FailurePolicy { get; init; } = "stop_failed_consumer";
    public string SupplyPolicy { get; init; } = "fit_inventory";
    public Dictionary<string,EveWeaponSupply> InjectionSupplies { get; init; } = [];
    public Dictionary<string,CapacitorCounterpart> NosTargets { get; init; } = [];
    public List<CapacitorExternalOperation> External { get; init; } = [];
    public List<CapacitorActorTiming> Timings { get; init; } = [];
    public List<double> SampleTimesSeconds { get; init; } = [];
}
public sealed record CapacitorScenarioSource(string Id,string Origin,string? FitHash,EnergyPayload? Payload,double CycleSeconds,
    IReadOnlyDictionary<string,DogmaTrace> Attributes);
public sealed record CapacitorEnergyEvidence(long TimeUs,double? SourceCapacityGj,double? SourceAmountGj,double? SourceFraction,
    double TargetCapacityGj,double TargetAmountGj,double? TargetFraction,EnergyRangeInputs? Range,string SourceState)
{
    public string RuleVersion=>EnergySystem.RuleVersion;
    internal static CapacitorEnergyEvidence Capture(EnergyInputs p,bool capacityKnown=true,bool amountKnown=true)=>new(p.TimeUs,
        capacityKnown?p.SourceCapacity:null,amountKnown?p.SourceAmount:null,capacityKnown&&amountKnown?p.SourceFraction:null,
        p.TargetCapacity,p.TargetAmount,p.TargetFraction,p.Range,capacityKnown&&amountKnown?"captured_at_operation":"unneeded_counterpart_values_not_evaluated");
}
public sealed record CapacitorScenarioExclusion(string Id,string Reason);
public sealed record CapacitorAverageAssessment(bool Complete,double KnownNetDrainGjPerSecond,double PeakRechargeGjPerSecond,
    bool? StableFromFullInAverageModel,double? StableFraction,double? UnstableFraction,List<CapacitorScenarioExclusion> Exclusions,string Balance)
{
    public string Scope=>"constant_average_components_no_discrete_payment_guarantee_no_finite_supply_rate";
}
public sealed record CapacitorScenarioEvent(long TimeUs,int Order,string Id,string Kind,double Before,double After,string Reason,
    CapacitorAttemptResult? Payment=null,EnergyLimits? Energy=null,int? Loaded=null,int? Reserve=null,int? Reserved=null)
{
    public CapacitorEnergyEvidence? Inputs { get; init; }
    public string? CargoKey { get; init; }
    public int? CargoBefore { get; init; }
    public int? CargoAfter { get; init; }
}
public sealed record CapacitorScenarioSample(double TimeSeconds,double AmountGj);
public sealed record CapacitorScenarioSupply(string Id,int Loaded,int Reserve,int Reserved,long? ReloadDueAtUs,string? CargoKey)
{
    public string ReserveScope=>CargoKey is null?"private_reserve":"reserve_field_is_private_zero_use_sharedCargo_by_cargoKey";
}
public sealed record EveCapacitorScenarioResult(EveDataBinding Source,string FitHash,string QueryHash,EveCapacitorScenarioQuery Query,
    RechargeDefinition Recharge,List<CapacitorScenarioSource> Sources,CapacitorAverageAssessment Average,double FinalAmountGj,
    double MinimumAmountGj,double? FirstFailedPaymentSeconds,double? FirstZeroSeconds,List<CapacitorScenarioEvent> Events,
    List<CapacitorScenarioSample> Samples,List<CapacitorScenarioSupply> Supplies,Dictionary<string,int> SharedCargo)
{
    public string RuleVersion=>EveCapacitorScenario.RuleVersion;
    public bool AllLocalPaymentsFundedWithinHorizon=>FirstFailedPaymentSeconds is null;
    public double? FirstSupplyStoppedSeconds { get; init; }
    public string ObservationOutcome=>FirstFailedPaymentSeconds is not null?"local_payment_failed":FirstSupplyStoppedSeconds is not null?"supply_stopped":"horizon_reached";
    public string Scope=>"fixed_fitted_resources_experimental_periodic_energy_only_not_battle_or_infinite_stability_proof";
    public string Ordering=>"explicit_unique_actor_order_or_ordinal_actor_id_default_at_equal_time";
    public string CounterpartPolicy=>"external_source_payments_and_counterpart_resource_evolution_not_simulated";
    public string LocalActivationPolicy=>"capacitor_reservations_only_non_injector_ammunition_heat_and_other_module_effects_not_simulated";
}

public sealed class EveCapacitorScenario(SdeStore store)
{
    public const string RuleVersion="static-capacitor-scenario-v1";
    sealed class Actor(string id,long cycle){
        public string Id=id;public long Cycle=cycle;public int Order;public long First;public long Ready;
        public CapacitorConsumer? Consumer;public EveEnergyProjection? Nos;public CapacitorCounterpart? Counterpart;
        public EnergyPayload? Payload;public EnergyRangeInputs? Range;public double ExternalCapacity;public double ExternalAmount;
        public bool ExternalCapacityKnown;public bool ExternalAmountKnown;
        public AbilityState? Injector;public EveCapacitorInjectorProjection? Injection;
    }
    static long Time(double seconds){
        if(!double.IsFinite(seconds)||seconds is <0 or >3600)throw new EngineException("CAP_SCENARIO_TIME","Finite time within one hour required.");
        return checked((long)Math.Ceiling(seconds*1_000_000));
    }
    static long Cycle(double seconds){var t=Time(seconds);if(t<1)throw new EngineException("CAP_SCENARIO_CYCLE","Positive bounded cycle required.");return t;}
    public EveCapacitorScenarioResult Analyze(EveFitRequest input,EveCapacitorScenarioQuery query){
        if(input is null||query is null)throw new EngineException("CAP_SCENARIO_INPUT","Explicit fitting and scenario query required.");
        var normalizedContext=query.Context?.Normalize();
        if(normalizedContext?.Output is not null)throw new EngineException("CAP_SCENARIO_CONTEXT","Capacitor context cannot declare Output.");
        var fit=Wire.Clone(input);var q=Wire.Clone(query);var until=Time(q.HorizonSeconds);RechargeMath.CheckFraction(q.InitialFraction);
        if(q.FailurePolicy is not("stop_failed_consumer" or "retry_each_declared_cycle")||q.SupplyPolicy is not("fit_inventory" or "explicit_supply_experiment")
            ||q.External is null||q.External.Count>32||q.External.Any(x=>x is null)||q.Timings is null||q.Timings.Count>256||q.Timings.Any(x=>x is null)
            ||q.InjectionSupplies is null||q.InjectionSupplies.Count>128||q.NosTargets is null||q.NosTargets.Count>128||q.SampleTimesSeconds is null||q.SampleTimesSeconds.Count>1024
            ||q.SampleTimesSeconds.Any(s=>!double.IsFinite(s)||s<0||s>q.HorizonSeconds))throw new EngineException("CAP_SCENARIO_INPUT","Bounded explicit schedules and supported timing/supply policies required.");
        var a=new EveFitting(store,compactAnalysis:true).Analyze(fit,normalizedContext??new());
        RequireFit(a);var capacitor=a.Capacitor!;var definition=ResourceSystem.FromFit(a).CapacitorRecharge;
        var resource=ResourceSystem.Create(definition,definition.Capacity*q.InitialFraction);var anchors=new List<RechargeState>{resource};
        var actors=new List<Actor>();var sources=new List<CapacitorScenarioSource>();var exclusions=new List<CapacitorScenarioExclusion>();var shared=new Dictionary<string,int>();
        var continuousDrain=capacitor.AverageActiveDrain;
        foreach(var consumer in capacitor.Consumers){
            var actor=new Actor("local."+consumer.InstanceId,Cycle(consumer.CycleSeconds)){Consumer=consumer};
            if(a.Energy.TryGetValue(consumer.InstanceId,out var energy)&&energy.Operation=="nosferatu"){
                if(!q.NosTargets.TryGetValue(consumer.InstanceId,out var target)||target is null)throw new EngineException("CAP_SCENARIO_NOS_TARGET","Local NOS requires fixed counterpart amount, capacity, resistance and distance.");
                CheckCounterpart(target);actor.Nos=energy;actor.Counterpart=target;exclusions.Add(new(actor.Id,"RESOURCE_AND_CONDITION_DEPENDENT_NOS"));
            }
            actors.Add(actor);sources.Add(new(actor.Id,"fitted_activation_cost",a.FitHash,null,consumer.CycleSeconds,a.Attributes.Where(t=>t.Key.StartsWith("module."+consumer.InstanceId+"/",StringComparison.Ordinal)).ToDictionary()));
        }
        if(q.NosTargets.Keys.Any(id=>!actors.Any(x=>x.Nos?.InstanceId==id)))throw new EngineException("CAP_SCENARIO_NOS_TARGET","NOS target supplied for an inactive or absent local NOS.");
        foreach(var external in q.External){
            FittingCompiler.CheckId(external.Id);EnergyPayload payload;double seconds;double? optimal=external.OptimalMeters,fittedCapacity=null;string? hash=null;var traces=new Dictionary<string,DogmaTrace>();
            if(external.SourceFit is {} sourceFit){
                if(external.Payload is not null||external.CycleSeconds is not null||external.OptimalMeters is not null||external.ModuleId is null)
                    throw new EngineException("CAP_SCENARIO_EXTERNAL_SOURCE","Fitted external sources cannot override their payload, range or cycle.");
                var source=new EveFitting(store,compactAnalysis:true).Analyze(sourceFit);RequireExternalSource(source);
                if(!source.Energy.TryGetValue(external.ModuleId,out var e))throw new EngineException("CAP_SCENARIO_EXTERNAL_SOURCE","Known fitted remote energy module required.");
                payload=new(e.Operation,e.Condition,e.AmountGj,e.FalloffMeters);seconds=e.CycleSeconds;optimal=e.OptimalMeters;hash=source.FitHash;fittedCapacity=source.CapacitorRecharge!.Capacity;
                if(external.SourceCapacityGj is double declaredCapacity&&declaredCapacity!=fittedCapacity)throw new EngineException("CAP_SCENARIO_EXTERNAL_SOURCE","Counterpart capacity cannot override the bound source fit.");
                traces=e.AttributeKeys.ToDictionary(k=>k,k=>source.Attributes[k]);
            }else{
                if(external.ModuleId is not null||external.Payload is null||external.CycleSeconds is null)throw new EngineException("CAP_SCENARIO_EXTERNAL_SOURCE","Explicit payload and cycle required without a source fit.");
                payload=external.Payload;seconds=external.CycleSeconds.Value;
            }
            EnergySystem.ValidatePayload(payload);if(payload.Operation=="inject")throw new EngineException("CAP_SCENARIO_EXTERNAL_SOURCE","Self injection must use a fitted injector with finite stock.");
            var actor=new Actor("external."+external.Id,Cycle(seconds)){Payload=payload};
            if(payload.FalloffMeters is double falloff){
                if(external.DistanceMeters is not double distance||optimal is not double range)throw new EngineException("CAP_SCENARIO_EXTERNAL_RANGE","Explicit distance and sourced or declared optimal range required.");
                if(!double.IsFinite(distance)||distance<0||distance>1e9)throw new EngineException("CAP_SCENARIO_EXTERNAL_RANGE","Nonnegative bounded scalar distance required.");
                actor.Range=new(Vec3.Zero,new(distance,0,0),range,falloff);actor.Range.Validate();
            }else if(external.DistanceMeters is not null||optimal is not null)throw new EngineException("CAP_SCENARIO_EXTERNAL_RANGE","Range fields require the explicit ranged-energy model.");
            if(payload.Operation=="nosferatu"&&(fittedCapacity is null&&external.SourceCapacityGj is null||external.SourceAmountGj is null))throw new EngineException("CAP_SCENARIO_NOS_SOURCE","Incoming NOS requires fixed source capacity and amount.");
            actor.ExternalCapacity=fittedCapacity??external.SourceCapacityGj??0;actor.ExternalAmount=external.SourceAmountGj??0;
            actor.ExternalCapacityKnown=fittedCapacity is not null||external.SourceCapacityGj is not null;actor.ExternalAmountKnown=external.SourceAmountGj is not null;
            var limits=External(actor,a,resource.AnchorAmount,0).Limits;actors.Add(actor);
            if(payload.Operation=="nosferatu")exclusions.Add(new(actor.Id,"RESOURCE_AND_CONDITION_DEPENDENT_NOS"));
            else continuousDrain+=limits.EffectiveRequest/seconds*(payload.Operation=="transmit"?-1:1);
            sources.Add(new(actor.Id,hash is null?"explicit_scenario_parameters":"fitted_external_source_assuming_its_payments",hash,payload,seconds,traces));
        }
        var activeInjectors=a.CapacitorInjectors.Values.Where(i=>i.Active).ToArray();
        if(q.InjectionSupplies.Keys.Any(id=>!activeInjectors.Any(i=>i.InstanceId==id)))throw new EngineException("CAP_SCENARIO_SUPPLY","Supply for inactive or absent injector.");
        if(q.SupplyPolicy=="fit_inventory"&&q.InjectionSupplies.Count!=0)throw new EngineException("CAP_SCENARIO_SUPPLY","Do not combine fitted inventory and private experimental supply.");
        if(q.SupplyPolicy=="explicit_supply_experiment"&&fit.Inventory is not null&&activeInjectors.Length>0)throw new EngineException("CAP_SCENARIO_SUPPLY","Declared fit inventory cannot be silently overridden by experimental stock.");
        foreach(var i in activeInjectors){
            EveWeaponSupply supply;string? pool=null;
            if(q.SupplyPolicy=="fit_inventory"){
                var inventory=a.Inventory??throw new EngineException("CAP_SCENARIO_SUPPLY","Active injectors need declared finite inventory or explicit experimental supply.");
                var magazine=inventory.Magazines.SingleOrDefault(m=>m.ModuleId==i.InstanceId)??throw new EngineException("CAP_SCENARIO_SUPPLY","Explicit loaded count required for each injector.");
                pool=EveAmmoCargo.PoolKey(i.ChargeTypeId);
                shared.TryAdd(pool,checked(inventory.Cargo.Where(c=>c.TypeId==i.ChargeTypeId).Sum(c=>c.Quantity)));
                supply=new(magazine.Loaded,0,true);
            }else supply=q.InjectionSupplies.GetValueOrDefault(i.InstanceId)??throw new EngineException("CAP_SCENARIO_SUPPLY","Every active injector requires finite loaded and reserve quantities.");
            var settings=new ReloadSettings(i.MagazineCharges,Cycle(i.ReloadSeconds),supply.AutomaticReload,pool);ReloadSystem.ValidateDefinition(settings,supply.Loaded,supply.Reserve);
            var actor=new Actor("injector."+i.InstanceId,Cycle(i.CycleSeconds)){Injection=i,Injector=new(){Id=i.InstanceId,Mechanism="energy",Ammo=supply.Loaded,ReloadSettings=settings,Reload=new(){Reserve=supply.Reserve}}};
            actors.Add(actor);exclusions.Add(new(actor.Id,"FINITE_SUPPLY_HAS_NO_UNQUALIFIED_CONSTANT_RATE"));sources.Add(new(actor.Id,"fitted_injector_finite_supply",a.FitHash,new("inject","always",i.AmountGj),i.CycleSeconds,i.Inputs));
        }
        if(fit.Items.Any(i=>i.Active&&i.Online&&store.Read("types",i.TypeId).GetProperty("groupID").GetInt32()==76&&i.ChargeTypeId is null))throw new EngineException("CAP_SCENARIO_SUPPLY","Active unloaded injector cannot be treated as a supplied source.");
        if(actors.Count>256||actors.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()!=actors.Count)throw new EngineException("CAP_SCENARIO_ACTORS","At most 256 unique actor identities required.");
        actors=actors.OrderBy(x=>x.Id,StringComparer.Ordinal).ToList();for(var i=0;i<actors.Count;i++)actors[i].Order=i;
        if(q.Timings.Count>0){
            if(q.Timings.Count!=actors.Count||q.Timings.Select(t=>t.Id).Distinct().Count()!=actors.Count||q.Timings.Select(t=>t.Order).Distinct().Count()!=actors.Count||q.Timings.Any(t=>t.Order<0||!actors.Any(x=>x.Id==t.Id)))throw new EngineException("CAP_SCENARIO_TIMING","Override timings for every actor with unique identities and nonnegative orders.");
            foreach(var t in q.Timings){var actor=actors.Single(x=>x.Id==t.Id);actor.Order=t.Order;actor.First=Time(t.FirstAtSeconds);}
        }
        var queue=new PriorityQueue<Actor,(long Time,int Order)>();foreach(var actor in actors)if(actor.First<=until)queue.Enqueue(actor,(actor.First,actor.Order));
        var events=new List<CapacitorScenarioEvent>();double? failed=null,supplyStopped=null,zero=resource.AnchorAmount==0?0:null;var minimum=resource.AnchorAmount;
        void Set(double amount,long time,bool force){minimum=Math.Min(minimum,amount);if(amount==0)zero??=time/1e6;
            if(!force&&amount==resource.At(time))return;resource=resource with{AnchorAmount=amount,AnchorUs=time};
            if(anchors[^1].AnchorUs==time)anchors[^1]=resource;else anchors.Add(resource);
        }
        while(queue.TryDequeue(out var actor,out var at)){
            if(events.Count>=100000)throw new EngineException("CAP_SCENARIO_EVENT_BUDGET","At most 100000 periodic/reload events per query.");
            var before=resource.At(at.Time);var after=before;var next=checked(at.Time+actor.Cycle);var changed=false;
            if(actor.Consumer is {} consumer){
                var paid=CapacitorExperiment.Reserve(consumer,new(at.Time,actor.Order,consumer.InstanceId),before,actor.Ready);actor.Ready=paid.ReadyAtUs;after=paid.After;EnergyLimits? gain=null;EnergyInputs? captured=null;
                changed=paid.Spent>0;minimum=Math.Min(minimum,paid.After);if(paid.After==0)zero??=at.Time/1e6;
                if(!paid.EnergyReserved){failed??=at.Time/1e6;if(q.FailurePolicy=="stop_failed_consumer")next=long.MaxValue;}
                else if(actor.Nos is {} nos){
                    var target=actor.Counterpart!;var range=new EnergyRangeInputs(Vec3.Zero,new(target.DistanceMeters,0,0),nos.OptimalMeters,nos.FalloffMeters);
                    captured=new(at.Time,definition.Capacity,target.CapacityGj,after,target.AmountGj){Range=range};
                    gain=EnergySystem.EvaluateLimits(new("nosferatu",nos.Condition,nos.AmountGj,nos.FalloffMeters),captured,target.WarfareMultiplier);
                    after+=gain.Applied;changed|=gain.Applied>0;
                }
                events.Add(new(at.Time,actor.Order,actor.Id,"local_payment",before,after,paid.Reason,paid,gain){Inputs=captured is null?null:CapacitorEnergyEvidence.Capture(captured)});
            }else if(actor.Injector is {} injector){
                var i=actor.Injection!;
                if(injector.Reload.DueAtUs is not null){ReloadSystem.Finish(injector,false,shared);events.Add(new(at.Time,actor.Order,actor.Id,"reload_complete",before,before,"RELOAD_COMPLETE",Loaded:injector.Ammo,Reserve:injector.Reload.Reserve));next=at.Time;}
                else if(injector.Ammo==0){
                    var reason=injector.ReloadSettings!.Automatic?ReloadSystem.Start(injector,at.Time,shared):"AUTOMATIC_RELOAD_DISABLED";
                    next=reason is null?injector.Reload.DueAtUs!.Value:long.MaxValue;
                    if(reason is not null)supplyStopped??=at.Time/1e6;
                    events.Add(new(at.Time,actor.Order,actor.Id,"reload_start",before,before,reason??"RELOAD_STARTED",Loaded:injector.Ammo,Reserve:injector.Reload.Reserve,Reserved:injector.Reload.Reserved){
                        CargoKey=injector.ReloadSettings.CargoKey,CargoBefore=injector.Reload.CargoBefore,CargoAfter=injector.ReloadSettings.CargoKey is {} key?shared[key]:null});
                }else{
                    var captured=new EnergyInputs(at.Time,definition.Capacity,definition.Capacity,before,before);
                    var limits=EnergySystem.EvaluateLimits(new("inject","always",i.AmountGj),captured,1);
                    injector.Ammo--;injector.ReadyAtUs=next;after+=limits.Applied;changed=limits.Applied>0;
                    events.Add(new(at.Time,actor.Order,actor.Id,"injection",before,after,limits.Reason??"ENERGY_APPLIED",Energy:limits,Loaded:injector.Ammo,Reserve:injector.Reload.Reserve){Inputs=CapacitorEnergyEvidence.Capture(captured)});
                }
            }else{
                var evaluated=External(actor,a,before,at.Time);var limits=evaluated.Limits;after+=limits.Applied*(actor.Payload!.Operation=="transmit"?1:-1);changed=limits.Applied>0;
                events.Add(new(at.Time,actor.Order,actor.Id,"external_energy",before,after,limits.Reason??"ENERGY_APPLIED",Energy:limits){Inputs=CapacitorEnergyEvidence.Capture(evaluated.Inputs,actor.ExternalCapacityKnown,actor.ExternalAmountKnown)});
            }
            Set(after,at.Time,changed);if(next<=until)queue.Enqueue(actor,(next,actor.Order));
        }
        var model=RechargeMath.Capacitor(definition.Capacity,definition.RechargeSeconds,q.InitialFraction,Math.Max(0,continuousDrain));var complete=exclusions.Count==0;
        var average=new CapacitorAverageAssessment(complete,continuousDrain,model.Recharge.PeakRecharge,complete?model.StableFromFullInAverageModel:null,
            complete?model.StableFraction:null,complete&&continuousDrain>=0?model.UnstableFraction:null,exclusions,(complete?"":"known_components_")+(continuousDrain<0?"net_inflow_clamped_at_capacity":"nonnegative_continuous_net_load"));
        var samples=q.SampleTimesSeconds.Concat([0,q.HorizonSeconds]).Distinct().Order().Select(t=>new CapacitorScenarioSample(t,anchors.Last(x=>x.AnchorUs<=Time(t)).At(Time(t)))).ToList();
        var manifest=store.Manifest;
        return new(new(a.BuildNumber,a.SourceSha256,manifest.IndexSha256,EveFitting.RuleVersion),a.FitHash,Wire.Hash(q),q,definition,sources,average,resource.At(until),minimum,failed,zero,events,samples,
            actors.Where(x=>x.Injector is not null).Select(x=>new CapacitorScenarioSupply(x.Id,x.Injector!.Ammo,x.Injector.Reload.Reserve,x.Injector.Reload.Reserved,x.Injector.Reload.DueAtUs,x.Injector.ReloadSettings!.CargoKey)).ToList(),shared){FirstSupplyStoppedSeconds=supplyStopped};
    }
    static void RequireFit(EveFitAnalysis a){if(!a.StaticCoverageComplete||a.Errors.Count!=0||a.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")||a.Capacitor is null)throw new EngineException("CAP_SCENARIO_FIT","Completely covered valid source fitting required."){Issues=[..a.Errors,..a.Warnings]};}
    // Counterpart payments are not scheduled; independent capacity is sufficient even when its average load is unavailable.
    static void RequireExternalSource(EveFitAnalysis a){
        if(!a.StaticCoverageComplete||a.Errors.Count!=0||a.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")||a.CapacitorRecharge is null)
            throw new EngineException("CAP_SCENARIO_FIT","Completely covered valid external source fitting required."){Issues=[..a.Errors,..a.Warnings]};
    }
    static void CheckCounterpart(CapacitorCounterpart p){new EnergyInputs(0,p.CapacityGj,p.CapacityGj,p.AmountGj,p.AmountGj).Validate();EnergyWarfare.Validate(p.WarfareMultiplier);if(!double.IsFinite(p.DistanceMeters)||p.DistanceMeters<0||p.DistanceMeters>1e9)throw new EngineException("CAP_SCENARIO_NOS_TARGET","Finite nonnegative distance required.");}
    static (EnergyInputs Inputs,EnergyLimits Limits) External(Actor actor,EveFitAnalysis a,double amount,long time){
        var p=actor.Payload!;var inputs=new EnergyInputs(time,actor.ExternalCapacity,a.Capacitor!.Recharge.Capacity,actor.ExternalAmount,amount){Range=actor.Range};
        return (inputs,EnergySystem.EvaluateLimits(p,inputs,p.Operation is "neutralize" or "nosferatu"?a.EnergyWarfareMultiplier!.Value:1,p.Operation=="transmit"?a.RemoteAssistance:null));
    }
}
