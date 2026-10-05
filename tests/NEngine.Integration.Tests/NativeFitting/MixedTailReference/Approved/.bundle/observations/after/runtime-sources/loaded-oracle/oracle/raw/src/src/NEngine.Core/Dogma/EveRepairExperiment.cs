using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveRepairInput(EveDataBinding Source,string FitHash,EveRepairProjection Repair,LayeredDefense Defense,
    RechargeMetrics Capacitor,RechargeMetrics ShieldRecharge,IReadOnlyDictionary<string,DogmaTrace> Inputs);
public sealed record EveRepairExperiment(EveRepairInput Input,Scenario Scenario,int HorizonSeconds,string? ConsumptionHash=null,double? ConsumptionElapsedSeconds=null)
{
    public string Verification=>"official_inputs_in_isolated_synthetic_repair_cycles";
    public bool FullCombatSupported=>false;
    public string Assumptions=>"One stationary ship; selected local repair only; selected layer initially half full; one-cycle capacitor budget; no passive recharge; cold modules; fixed attributes within enforced horizon.";
}

public static class EveRepairAdapter
{
    public static EveRepairExperiment Create(SdeStore store,EveFitRequest input,string moduleId,int horizonSeconds)
    {
        if(input.Boosters.Count!=0)throw new EngineException("REPAIR_BOOSTER_LIFETIME","Use a verified consumption receipt to bound timed booster inputs.");
        return Build(store,input,moduleId,horizonSeconds);
    }
    public static EveRepairExperiment FromConsumption(SdeStore store,EveBoosterConsumption input,string moduleId,double elapsedSeconds,int horizonSeconds)
    {
        var receipt=Wire.Clone(input);var observation=new EveBoosterConsumptionLab(store).Observe(receipt,elapsedSeconds);
        if(observation.Lifetimes.Any(d=>d.Status=="active"&&elapsedSeconds+horizonSeconds>=d.ExpiresAtSeconds))
            throw new EngineException("REPAIR_BOOSTER_LIFETIME","The entire experiment must finish strictly before the next booster expires; dynamic expiry is not flattened.");
        return Build(store,observation.Fit,moduleId,horizonSeconds) with{ConsumptionHash=Wire.Hash(receipt),ConsumptionElapsedSeconds=elapsedSeconds};
    }
    private static EveRepairExperiment Build(SdeStore store,EveFitRequest input,string moduleId,int horizonSeconds)
    {
        if(horizonSeconds is <1 or >3600)throw new EngineException("REPAIR_HORIZON","Choose 1..3600 whole seconds.");
        var fit=Wire.Clone(input);var module=fit.Items.SingleOrDefault(i=>i.Id==moduleId);
        if(module is null||!module.Online||fit.Items.Any(i=>i.Overheated||i.Id!=moduleId&&i.Active))
            throw new EngineException("REPAIR_SELECTION","Choose an online local repair; other modules must be inactive and all modules cold in this isolated experiment.");
        var index=fit.Items.IndexOf(module);fit.Items[index]=module with{Active=true};
        var analysis=new EveFitting(store).Analyze(fit);
        if(!analysis.StaticCoverageComplete||analysis.Errors.Count!=0||analysis.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED")
            ||analysis.Defense is null||analysis.Capacitor is null||analysis.ShieldRecharge is null)
            throw new EngineException("REPAIR_FIT_NOT_READY","Complete valid static fitting, defense and capacitor required.");
        if(!analysis.Repairs.TryGetValue(moduleId,out var repair)||repair.Payload.Targeting!="self")throw new EngineException("REPAIR_SELECTION","Selected module has no verified local repair binding.");
        EveRepairs.RequireRuntime(repair);
        if(repair.CapacitorPerCycle<=0)throw new EngineException("REPAIR_EXPERIMENT_COST","A positive activation cost is required by the one-cycle capacitor-budget experiment.");
        if(repair.CapacitorPerCycle>analysis.Capacitor.Recharge.Capacity)
            throw new EngineException("REPAIR_EXPERIMENT_COST","The one-cycle budget cannot exceed the fitted ship's capacitor capacity.");
        fit.Items[index]=module with{Active=false};var baseline=new EveFitting(store).Analyze(fit);
        // Active-group admission can read an otherwise unused declared default (e.g. 763).
        // Such a read changes trace coverage, not the attribute graph; actual modifier differences still reject.
        bool SameTrace(string key){
            var a=baseline.Attributes.GetValueOrDefault(key);var b=analysis.Attributes.GetValueOrDefault(key);
            if(a is not null&&b is not null)return Wire.Hash(a)==Wire.Hash(b);
            var only=a??b!;return only.Origin=="declared_dogma_default"&&only.Value==only.BaseValue&&only.Steps.Count==0&&only.Dependencies.Count==0;
        }
        if(!baseline.StaticCoverageComplete||!baseline.Attributes.Keys.Union(analysis.Attributes.Keys).All(SameTrace))
            throw new EngineException("REPAIR_DYNAMIC_UNSUPPORTED","Additional active attribute changes cannot be flattened into one repair payload.");
        var source=new EveDataBinding(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion);
        var defense=LayeredDamage.FromFit(analysis,LayeredDamage.RuleVersion);
        var binding=new EveRepairInput(source,analysis.FitHash,repair,defense,analysis.Capacitor.Recharge,analysis.ShieldRecharge,analysis.Attributes);
        var obj=new AttributeObject{Id="repair",Kind="module"};
        void Attribute(string id,double value,string unit)=>obj.Attributes.Add(id,new(unit,new(){Value=value,Unit=unit}));
        Attribute("amount",repair.Payload.Amount,"hp");Attribute("cycle",repair.CycleSeconds,"s");Attribute("cost",repair.CapacitorPerCycle,"gj");
        Attribute("speed",0,"m/s");Attribute("range",0,"m");
        var scenario=new Scenario{Id="isolated-real-repair",TimeLimitUs=horizonSeconds*1_000_000L,Attributes=new(){Id="real-repair-inputs",Objects=[obj]},
            Ships=[new(){Id="patient",Team="pilot",CapacitorRef="repair/cost",MaxSpeedRef="repair/speed",
                Defense=defense with{Layers=defense.Layers.Select(l=>l.Name==repair.Payload.Layer?l with{Hitpoints=l.Capacity*.5}:l).ToList()},
                Abilities=[new(){Id="repair",Mechanism="repair",Ammo=0,AmmoPerActivation=0,
                    Stats=new(){["cycle"]="repair/cycle",["capacitorCost"]="repair/cost",["range"]="repair/range"},
                    Repair=new(repair.Payload.Layer,"self",repair.Payload.Timing,"repair/amount") }]
            }]};
        _=WorldFactory.Create(scenario);
        return new(binding,scenario,horizonSeconds);
    }
}
