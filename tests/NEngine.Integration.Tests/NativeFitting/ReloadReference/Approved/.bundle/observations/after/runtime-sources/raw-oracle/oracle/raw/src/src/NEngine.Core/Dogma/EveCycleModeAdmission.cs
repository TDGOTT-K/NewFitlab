using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

// Explicit development registration. Absent experimental cost means use known source cost,
// never substitute zero for unknown metadata.
public sealed record EveCycleModeExperiment(string Policy,double? UnknownCapacitorCostGJ=null);
public sealed record EveCycleModeAdmissionResult(Dictionary<string,EveBastionInput> Bastions,Dictionary<string,EveCycleModeInput> CycleModes);
public static class EveCycleModeAdmission
{
    public const string FuelPolicy="source-bound-cycle-mode-fuel-experiment-v1";
    public const string IndustrialPolicy="source-bound-industrial-core-fuel-experiment-v1";
    public const string SensorArrayPolicy="source-bound-integrated-sensor-array-experiment-v1";
    public const string Policy="source-bound-cycle-mode-development-v1";
    public static EveCycleModeAdmissionResult Compile(SdeStore store,EveFitRequest fit,
        IReadOnlyDictionary<string,EveCycleModeExperiment> registrations,string? droneDefenseCapacityPolicy=null,IReadOnlyDictionary<string,NativeFighterExperiment>? fighterPolicies=null){
        if(registrations is null||registrations.Count>1||registrations.Any(p=>p.Value is null||p.Value.Policy is not(Policy or FuelPolicy or IndustrialPolicy or SensorArrayPolicy)))
            throw new EngineException("CYCLE_MODE_ADMISSION_POLICY","At most one explicitly registered source-bound cycle mode per ship is admitted in this development version.");
        var result=new Dictionary<string,EveBastionInput>(StringComparer.Ordinal);
        var fuelModes=new Dictionary<string,EveCycleModeInput>(StringComparer.Ordinal);
        foreach(var (id,experiment) in registrations){
            var source=EveCycleModeInputs.Compile(store,fit,id);
            if(source.CapacitorCostGJ.State==ScriptValueState.known&&experiment.UnknownCapacitorCostGJ is not null)
                throw new EngineException("CYCLE_MODE_COST_OVERRIDE","Known sourced capacitor cost cannot be overridden.");
            if(source.CapacitorCostGJ.State==ScriptValueState.unknown&&experiment.UnknownCapacitorCostGJ is null)
                throw new EngineException("CYCLE_MODE_CAPACITOR_COST_UNKNOWN","Unknown source cost requires an explicit experimental value; zero is allowed but not inferred.");
            if(experiment.UnknownCapacitorCostGJ is double cost&&(!double.IsFinite(cost)||cost is <0 or >1e9))
                throw new EngineException("CYCLE_MODE_COST_INPUT","Experimental capacitor cost must be finite and bounded in GJ.");
            if(source.EffectId==12597&&experiment.Policy==SensorArrayPolicy){
                if(!source.DisallowEarlyDeactivation||source.CapacitorCostGJ.State!=ScriptValueState.known||source.FuelTypeId is not null||source.FuelQuantity!=0)
                    throw new EngineException("CYCLE_MODE_SENSOR_ARRAY_POLICY","Sourced capacitor-only boundary-stop mode required.");
                // Reject unsupported roster-specific transitions before world creation/payment.
                var cold=new DogmaEvaluator(source.Inactive.Graph);var hot=new DogmaEvaluator(source.Active.Graph);
                foreach(var key in source.Inactive.EvaluationKeys.Union(source.Active.EvaluationKeys).Where(k=>k.StartsWith("fighter.",StringComparison.Ordinal))){
                    var slash=key.LastIndexOf('/');var attribute=int.Parse(key[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture);
                    var roster=key["fighter.".Length..slash];
                    if(SensorStrength.Bindings.Any(b=>b.Attribute==attribute)&&!NativeFighterSensors.Allows(fighterPolicies?.GetValueOrDefault(roster),attribute)
                        &&cold.Evaluate(key[..slash],attribute).Value!=hot.Evaluate(key[..slash],attribute).Value)
                        throw new EngineException("CYCLE_MODE_FIGHTER_TRANSITION_UNSUPPORTED","Live fighter sensor-strength transition requires a separate state policy.");
                }
                NativeDroneRuntime.ValidateModeTransition(source,droneDefenseCapacityPolicy);
                fuelModes.Add(id,source);continue;
            }
            if(source.EffectId is 6581 or 6582&&experiment.Policy==FuelPolicy||source.EffectId is 4575 or 8119&&experiment.Policy==IndustrialPolicy){
                if(!source.DisallowEarlyDeactivation||source.FuelTypeId is null||source.FuelQuantity<=0||source.FuelQuantity!=Math.Truncate(source.FuelQuantity))
                    throw new EngineException("CYCLE_MODE_FUEL_POLICY","Sourced positive integer fuel quantity and boundary-stop mode required.");
                NativeDroneRuntime.ValidateModeTransition(source,droneDefenseCapacityPolicy);
                fuelModes.Add(id,source);continue;
            }
            if(source.EffectId!=EveBastionInputs.EffectId||experiment.Policy!=Policy)
                throw new EngineException("CYCLE_MODE_RUNTIME_UNSUPPORTED","Source family is compiled, but fuel, restrictions and output runtime admission are not yet implemented.",new(TypeId:source.TypeId,InstanceId:id));
            if(source.FuelTypeId is not null||source.FuelQuantity!=0||!source.DisallowEarlyDeactivation)
                throw new EngineException("CYCLE_MODE_RUNTIME_UNSUPPORTED","Current runtime adapter requires sourced no-fuel and paid boundary-stop semantics.");
            // Retain the existing runtime adapter's exact source validation and wire contract.
            var bastion=EveBastionInputs.Compile(store,fit,id);
            if(Wire.Hash(source.Inactive)!=Wire.Hash(bastion.Inactive)||Wire.Hash(source.Active)!=Wire.Hash(bastion.Active)||source.DurationUs!=bastion.DurationUs)
                throw new EngineException("CYCLE_MODE_ADAPTER_BINDING","Generic source and current runtime adapter differ.");
            result.Add(id,bastion);
        }
        return new(result,fuelModes);
    }
}
