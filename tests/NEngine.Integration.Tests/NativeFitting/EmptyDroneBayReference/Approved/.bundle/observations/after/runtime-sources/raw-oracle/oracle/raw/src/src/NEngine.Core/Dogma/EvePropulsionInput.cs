using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EvePropulsionInput(EveDataBinding Source,string ModuleId,string InactiveFitHash,string ActiveFitHash,
    EveMotionProjection BaselineMotion,EveMotionProjection ActiveMotion,double BaselineSignatureRadius,double ActiveSignatureRadius,
    RechargeMetrics Capacitor,CapacitorConsumer Activation,PropulsionSettings Settings,
    IReadOnlyDictionary<string,DogmaTrace> InactiveInputs,IReadOnlyDictionary<string,DogmaTrace> ActiveInputs,
    string Scope="single_propulsion_motion_inputs_not_complete_dynamic_fitting",bool FullCombatSupported=false);

public static class EvePropulsionAdapter
{
    public static EvePropulsionInput Project(SdeStore store,EveFitRequest input,string moduleId)
    {
        var fit=Wire.Clone(input);var module=fit.Items.SingleOrDefault(i=>i.Id==moduleId);
        if(module is null||!module.Online||fit.Items.Any(i=>i.Id!=moduleId&&i.Active))
            throw new EngineException("PROPULSION_SELECTION","Choose one online module; other modules must be inactive for this isolated projection.");
        var index=fit.Items.IndexOf(module);fit.Items[index]=module with{Active=true};
        var calculator=new EveFitting(store);var active=calculator.Analyze(fit);
        fit.Items[index]=module with{Active=false};var baseline=calculator.Analyze(fit);
        return Compile(store,moduleId,baseline,active);
    }
    internal static EvePropulsionInput Compile(SdeStore store,string moduleId,EveFitAnalysis baseline,EveFitAnalysis active)
    {
        foreach(var result in new[]{baseline,active})
            if(!result.StaticCoverageComplete||result.Motion is null||result.Capacitor is null||result.SignatureRadiusMeters is null
                ||result.Errors.Count!=0||result.Warnings.Any(w=>w.Code=="RESOURCE_EXCEEDED"))
                throw new EngineException("PROPULSION_FIT_NOT_READY","Complete admitted static motion, capacitor and signature inputs are required.");
        var node="module."+moduleId;
        var effect=active.Coverage.SingleOrDefault(e=>e.SourceId==node&&e.Status=="applied_static"&&e.EffectId is 6730 or 6731);
        if(effect is null)throw new EngineException("PROPULSION_SELECTION","Selected module is not a supported propulsion module.");
        double Read(int attr,int unit){
            if(!active.Attributes.TryGetValue(node+"/"+attr,out var trace)||trace.UnitId!=unit)
                throw new EngineException("PROPULSION_INPUT","Missing explicit projection input: "+attr);
            return trace.Value;
        }
        var settings=new PropulsionSettings(effect.EffectId==6730?"microwarpdrive":"afterburner",Read(796,2),Read(567,125),Read(20,124),effect.EffectId==6730?Read(554,124):0);
        PropulsionSystem.Validate(settings);
        bool Same(double a,double b)=>Math.Abs(a-b)<=1e-10*Math.Max(1,Math.Abs(b));
        double BeforeBounds(EveFitAnalysis fit){
            var trace=fit.Attributes["ship/37"];
            return trace.Steps.FirstOrDefault(s=>s.ModifierId.StartsWith("attribute-bound:ship/37:",StringComparison.Ordinal))?.Before??trace.Value;
        }
        var predictedMass=baseline.Motion!.MassKilograms+settings.MassAdditionKilograms;
        if(!Same(predictedMass,active.Motion!.MassKilograms)
            ||!Same(baseline.Motion.InertiaModifier,active.Motion.InertiaModifier)
            // Compare the propulsion stage before the declared final bounds. The native
            // retained graph applies those bounds to the actual live motion consumer.
            ||!Same(BeforeBounds(baseline)*EvePropulsion.SpeedMultiplier(predictedMass,settings.Thrust,settings.SpeedBonusPercent),BeforeBounds(active))
            ||!Same(baseline.SignatureRadiusMeters!.Value*(1+settings.SignatureBonusPercent/100),active.SignatureRadiusMeters!.Value)
            ||!Same(baseline.Capacitor!.Recharge.Capacity,active.Capacitor!.Recharge.Capacity))
            throw new EngineException("PROPULSION_DYNAMIC_UNSUPPORTED","This fitting needs additional dynamic modifier stages; its static results cannot be flattened into a single propulsion payload.");
        var activation=active.Capacitor!.Consumers.Single(c=>c.InstanceId==moduleId);
        EveWeaponBatteryAdapter.RequireFixedAttributes(baseline,active,"PROPULSION_DYNAMIC_UNSUPPORTED",new HashSet<string>{"ship/4","ship/37","ship/552"});
        return new(new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion),
            moduleId,baseline.FitHash,active.FitHash,baseline.Motion!,active.Motion!,baseline.SignatureRadiusMeters!.Value,active.SignatureRadiusMeters!.Value,
            baseline.Capacitor!.Recharge,activation,settings,baseline.Attributes,active.Attributes);
    }
}
