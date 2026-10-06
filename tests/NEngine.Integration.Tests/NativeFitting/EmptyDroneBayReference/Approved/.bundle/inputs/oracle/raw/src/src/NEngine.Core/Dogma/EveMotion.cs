namespace NEngine.Core.Dogma;

public sealed record EveMotionProjection(double MassKilograms,double InertiaModifier,double MaximumSpeedMetersPerSecond,
    double ResponseSeconds,double? FromRestTo75PercentSeconds,double InitialAccelerationMetersPerSecondSquared,
    IReadOnlyList<string> AttributeKeys,string RuleVersion=EveMotion.RuleVersion,
    string Scope="constant_mass_inertia_speed_from_rest_not_warp_entry_guarantee",
    string VelocityUnitBinding="sde_attr37_legacy_unit11_display_m_per_s")
{
    public string FromRestTo75PercentState=>MaximumSpeedMetersPerSecond==0?"not_applicable":"available";
    public string? FromRestTo75PercentUnavailableReason=>MaximumSpeedMetersPerSecond==0?"ZERO_MAXIMUM_SPEED_NO_FROM_REST_THRESHOLD":null;
}
public sealed record EveMotionReport(int BuildNumber,string SourceSha256,string FitHash,string StaticRuleVersion,
    EveMotionProjection Motion,IReadOnlyDictionary<string,DogmaTrace> Inputs,IReadOnlyList<NEngine.Core.Fitting.FitIssue> FitErrors,bool FullCombatSupported=false);

public static class EveMotion
{
    public const string RuleVersion="eve-static-inertial-response-v2";
    public static double ResponseTime(double mass,double inertia)
    {
        if(!double.IsFinite(mass)||mass<=0||!double.IsFinite(inertia)||inertia<=0)
            throw new EngineException("EVE_MOTION_PARAMETERS","Finite positive mass and inertia required.");
        var response=AttributeEvaluator.Finite(mass*inertia/1e6);
        if(response<=0)throw new EngineException("EVE_MOTION_PARAMETERS","Response time underflow.");
        return response;
    }
    public static EveMotionProjection Project(double mass,double inertia,double maximumSpeed)
    {
        if(!double.IsFinite(mass)||mass<=0||!double.IsFinite(inertia)||inertia<=0||!double.IsFinite(maximumSpeed)||maximumSpeed<0)
            throw new EngineException("EVE_MOTION_PARAMETERS","Explicit finite positive mass and inertia, and nonnegative maximum speed required.");
        var response=ResponseTime(mass,inertia);
        return new(mass,inertia,maximumSpeed,response,maximumSpeed==0?null:AttributeEvaluator.Finite(-Math.Log(.25)*response),
            AttributeEvaluator.Finite(maximumSpeed/response),["ship/4","ship/70","ship/37"]);
    }
    public static EveMotionReport Describe(EveFitAnalysis fit)
    {
        if(!fit.StaticCoverageComplete||fit.Motion is null)throw new EngineException("EVE_MOTION_UNSUPPORTED",fit.MotionUnsupportedReason??"Static effect coverage is incomplete.");
        var inputs = new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);
        var pending = new Queue<string>(fit.Motion.AttributeKeys);
        while(pending.TryDequeue(out var key))
        {
            if(inputs.ContainsKey(key))continue;
            if(!fit.Attributes.TryGetValue(key,out var trace))throw new EngineException("EVE_MOTION_TRACE","Missing dependency: "+key);
            inputs.Add(key,trace);
            foreach(var dependency in trace.Dependencies)pending.Enqueue(dependency);
        }
        return new(fit.BuildNumber,fit.SourceSha256,fit.FitHash,fit.RuleVersion,fit.Motion,
            inputs,fit.Errors.ToArray());
    }
}
