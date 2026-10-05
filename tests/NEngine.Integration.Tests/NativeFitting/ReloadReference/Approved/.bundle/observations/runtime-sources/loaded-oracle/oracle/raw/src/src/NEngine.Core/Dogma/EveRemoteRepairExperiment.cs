using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveRemoteRepairExperiment(EveDataBinding Source,string SourceFitHash,string TargetFitHash,EveRepairProjection Repair,
    RemoteAssistanceSettings Receiver,double DistanceMeters,RemoteRepairApplication? StationaryApplication,string? AdmissionReason,
    IReadOnlyDictionary<string,DogmaTrace> SourceInputs,IReadOnlyDictionary<string,DogmaTrace> TargetInputs,Scenario Scenario,int HorizonSeconds)
{
    public string Verification=>"official_inputs_in_isolated_synthetic_remote_repairs";
    public bool FullCombatSupported=>false;
    public string Assumptions=>"Two stationary ships; selected remote repair only; target layer initially half full; one-cycle source capacitor budget; no passive recharge; fixed one-second synthetic lock time; cold untimed fits.";
}

public static class EveRemoteRepairAdapter
{
    public static EveRemoteRepairExperiment Create(SdeStore store,EveFitRequest sourceInput,EveFitRequest targetInput,string moduleId,double distance,int horizonSeconds)
    {
        if(!double.IsFinite(distance)||distance is <0 or >1e9||horizonSeconds is <1 or >3600)
            throw new EngineException("REMOTE_REPAIR_EXPERIMENT","Choose a bounded nonnegative distance and 1..3600 whole seconds.");
        var source=Wire.Clone(sourceInput);var target=Wire.Clone(targetInput);var module=source.Items.SingleOrDefault(i=>i.Id==moduleId);
        if(source.Boosters.Count!=0||target.Boosters.Count!=0)throw new EngineException("REPAIR_BOOSTER_LIFETIME","This remote experiment requires untimed fittings; no implicit booster lifetime.");
        if(module is null||!module.Online||source.Items.Any(i=>i.Overheated||i.Id!=moduleId&&i.Active)||target.Items.Any(i=>i.Active||i.Overheated))
            throw new EngineException("REPAIR_SELECTION","Choose one online remote repair; other modules and the target fitting must be inactive and cold.");
        source.Items[source.Items.IndexOf(module)]=module with{Active=true};
        var calculator=new EveFitting(store);var a=calculator.Analyze(source);var b=calculator.Analyze(target);
        foreach(var fit in new[]{a,b})if(!fit.StaticCoverageComplete||fit.Errors.Count!=0||fit.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")
            ||fit.Defense is null||fit.Capacitor is null||fit.RemoteAssistance is null)
                throw new EngineException("REPAIR_FIT_NOT_READY","Both complete, valid fittings and recipient assistance attributes are required.");
        if(!a.Repairs.TryGetValue(moduleId,out var repair)||repair.Payload.Targeting!="remote"||repair.RemoteRange is null)
            throw new EngineException("REPAIR_SELECTION","A verified conventional remote repair is required.");
        EveRepairs.RequireRuntime(repair);
        if(repair.CapacitorPerCycle<=0||repair.CapacitorPerCycle>a.Capacitor!.Recharge.Capacity)
            throw new EngineException("REPAIR_EXPERIMENT_COST","The positive one-cycle budget must fit within source capacitor capacity.");
        if(!a.Attributes.TryGetValue("ship/76",out var lockRange)||lockRange.UnitId!=1||lockRange.Value<=0||lockRange.Value>1e9)
            throw new EngineException("REMOTE_REPAIR_LOCK_RANGE","Verified positive source targeting range required.");
        var reason=!b.RemoteAssistance!.Allowed?"ASSISTANCE_BLOCKED":distance>lockRange.Value?"OUT_OF_LOCK_RANGE":distance>repair.RemoteRange.MaximumMeters?"OUT_OF_RANGE":null;
        var application=reason is null?RemoteRepairMath.Apply(repair.Payload.Amount,distance,repair.RemoteRange.OptimalMeters,repair.RemoteRange.FalloffMeters,b.RemoteAssistance.Multiplier):null;
        var obj=new AttributeObject{Id="repair",Kind="module"};
        void Attribute(string id,double value,string unit)=>obj.Attributes.Add(id,new(unit,new(){Value=value,Unit=unit}));
        Attribute("amount",repair.Payload.Amount,"hp");Attribute("cycle",repair.CycleSeconds,"s");Attribute("cost",repair.CapacitorPerCycle,"gj");
        Attribute("optimal",repair.RemoteRange.OptimalMeters,"m");Attribute("falloff",repair.RemoteRange.FalloffMeters,"m");Attribute("speed",0,"m/s");
        Attribute("lockRange",lockRange.Value,"m");Attribute("lockTime",1,"s");Attribute("targetCapacitor",b.Capacitor!.Recharge.Capacity,"gj");
        var targetDefense=LayeredDamage.FromFit(b,LayeredDamage.RuleVersion);
        var scenario=new Scenario{Id="isolated-remote-repair",TimeLimitUs=horizonSeconds*1_000_000L,Attributes=new(){Id="remote-repair-inputs",Objects=[obj]},Ships=[
            new(){Id="healer",Team="pilot",Defense=LayeredDamage.FromFit(a,LayeredDamage.RuleVersion),RemoteAssistance=a.RemoteAssistance!,
                CapacitorRef="repair/cost",MaxSpeedRef="repair/speed",LockRangeRef="repair/lockRange",LockDurationRef="repair/lockTime",
                Abilities=[new(){Id="repair",Mechanism="repair",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]="repair/cycle",["range"]="repair/optimal",["capacitorCost"]="repair/cost"},
                    Repair=new(repair.Payload.Layer,"remote",repair.Payload.Timing,"repair/amount",repair.Payload.AmountSampling,"repair/falloff")}]},
            new(){Id="patient",Team="patient",Position=new(distance,0,0),RemoteAssistance=b.RemoteAssistance,
                Defense=targetDefense with{Layers=targetDefense.Layers.Select(l=>l.Name==repair.Payload.Layer?l with{Hitpoints=l.Capacity*.5}:l).ToList()},
                CapacitorRef="repair/targetCapacitor",MaxSpeedRef="repair/speed",Abilities=[]}
        ]};
        _=WorldFactory.Create(scenario);
        return new(new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion),
            a.FitHash,b.FitHash,repair,b.RemoteAssistance,distance,application,reason,a.Attributes,b.Attributes,scenario,horizonSeconds);
    }
}
