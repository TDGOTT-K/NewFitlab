namespace NEngine.Core.Dogma;

public sealed record EveFighterBodyProjection(string SquadronClass,int MaximumMembers,double VolumePerMemberCubicMeters,
    double MaximumSpeedMetersPerSecond,double SignatureRadiusMeters,IReadOnlyDictionary<int,DogmaTrace> Attributes);

/// <summary>Fitted roster/motion parameters, independent of damage or support ability families.</summary>
public static class EveFighterBody
{
    public static EveFighterBodyProjection Project(DogmaEvaluator evaluator,DogmaItem node){
        if(node.CategoryId!=87||node.GroupId is not(1537 or 1652 or 1653))throw new EngineException("EVE_FIGHTER_CATEGORY","Ship-launched fighter body required.");
        var traces=new Dictionary<int,DogmaTrace>();
        double Read(int id,int? unit){var t=evaluator.Evaluate(node.Id,id);
            if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("EVE_FIGHTER_VALUE",t.Key);
            traces.Add(id,t);return t.Value;
        }
        var flags=new[]{Read(2212,null),Read(2213,null),Read(2214,null)};
        if(flags.Any(f=>f is not(0 or 1))||flags.Sum()!=1)throw new EngineException("EVE_FIGHTER_CLASS","Exactly one official fighter class required.");
        var maximum=Read(2215,null);if(maximum is <1 or >12||maximum!=Math.Truncate(maximum))throw new EngineException("EVE_FIGHTER_MEMBERS","Invalid fitted squadron size.");
        var volume=Read(161,9);var speed=Read(37,11);var signature=Read(552,1);
        if(volume<=0||signature<=0)throw new EngineException("EVE_FIGHTER_VALUE","Positive volume and signature required.");
        return new(new[]{"light","support","heavy"}[Array.IndexOf(flags,1d)],(int)maximum,volume,speed,signature,traces);
    }
}
