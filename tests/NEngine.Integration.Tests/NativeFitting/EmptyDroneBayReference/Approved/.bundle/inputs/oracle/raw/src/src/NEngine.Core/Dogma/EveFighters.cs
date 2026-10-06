using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveFitFighter(string Id,int TypeId,List<string> MemberIds,bool Deployed)
{
    public string? Location { get; init; }
    public int? TubeIndex { get; init; }
}
public sealed record EveFighterBayProjection(double CapacityCubicMeters,int MaximumSquadrons,FighterClassLimits ClassLimits);
public sealed record EveFighterProjection(string InstanceId,int TypeId,List<string> MemberIds,bool Deployed,string SquadronClass,
    int MaximumMembers,double VolumePerMemberCubicMeters,double PerMemberVolleyDamage,double CycleSeconds,
    double PrimaryNominalDps,Dictionary<string,double> PerMemberDamageComponents,double OptimalMeters,FighterAttackSettings PrimaryApplication,
    double MaximumSpeedMetersPerSecond,double SignatureRadiusMeters,EveFighterAbilityCatalog AbilityMetadata)
{
    public string? Location { get; init; }
    public int? TubeIndex { get; init; }
    public string Scope=>"fitted_primary_weapon_before_target_application_other_abilities_not_in_dps";
    public bool FullCombatSupported=>false;
}

public static class EveFighters
{
    public const string RuleVersion="fitted-fighter-primary-v1";
    public static void ValidateInput(EveFitFighter input)
    {
        FittingCompiler.CheckId(input.Id);
        if(input.Location is not (null or "reserve" or "tube")
            ||input.Location=="reserve"&&(input.Deployed||input.TubeIndex is not null)
            ||input.Location=="tube"&&(input.TubeIndex is null or <0 or >11)
            ||input.Location is null&&input.TubeIndex is not null)
            throw new EngineException("EVE_FIGHTER_LOCATION","Explicit reserve has no tube and cannot be deployed; explicit tube requires a stable index 0..11; legacy unspecified location has no index.");
        if(input.MemberIds is null||input.MemberIds.Count is <1 or >12||input.MemberIds.Distinct(StringComparer.Ordinal).Count()!=input.MemberIds.Count)
            throw new EngineException("EVE_FIGHTER_MEMBERS","One to twelve distinct, stable member identities required.");
        foreach(var id in input.MemberIds)FittingCompiler.CheckId(id);
    }
    public static void ValidateType(SdeStore store,DogmaItem node)
    {
        if(node.CategoryId!=87)throw new EngineException("EVE_FIGHTER_CATEGORY","Dedicated fighter category required.");
        _=EveFighterPrimary.Analyze(store,node.TypeId);
        _=FighterAbilityMetadata.Analyze(store,node.TypeId);
    }
    public static EveFighterProjection Project(SdeStore store,DogmaEvaluator evaluator,DogmaItem node,EveFitFighter input)
        =>Project(evaluator,node,input,FighterAbilityMetadata.Analyze(store,input.TypeId));
    public static EveFighterProjection Project(DogmaEvaluator evaluator,DogmaItem node,EveFitFighter input,EveFighterAbilityCatalog metadata)
    {
        double Read(int id,int? unit){var trace=evaluator.Evaluate(node.Id,id);
            if(trace.UnitId!=unit||!double.IsFinite(trace.Value)||trace.Value<0)throw new EngineException("EVE_FIGHTER_VALUE",trace.Key);
            return trace.Value;}
        var body=EveFighterBody.Project(evaluator,node);
        var multiplier=Read(2226,104);var components=new Dictionary<string,double>();
        foreach(var (id,name) in new[]{(2227,"em"),(2230,"explosive"),(2229,"kinetic"),(2228,"thermal")})
            components[name]=AttributeEvaluator.Finite(Read(id,113)*multiplier);
        var volley=AttributeEvaluator.Finite(components.Values.Sum());var cycle=Read(2233,101)/1000;
        if(cycle<=0)throw new EngineException("EVE_FIGHTER_VALUE","Positive cycle, volume and signature required.");
        var application=new FighterAttackSettings(new(Read(2234,1),Read(2235,10),FighterAttackMath.Exponent(Read(2231,null),Read(2232,null))),Read(2237,1));
        FighterAttackMath.Validate(application);
        return new(input.Id,input.TypeId,[..input.MemberIds],input.Deployed,body.SquadronClass,body.MaximumMembers,body.VolumePerMemberCubicMeters,volley,cycle,
            AttributeEvaluator.Finite(volley*input.MemberIds.Count/cycle),components,Read(2236,1),application,body.MaximumSpeedMetersPerSecond,body.SignatureRadiusMeters,
            metadata){Location=input.Location,TubeIndex=input.TubeIndex};
    }
    public static EveFighterBayProjection Bay(DogmaEvaluator evaluator)
    {
        double Read(int id,int? unit){var t=evaluator.Evaluate("ship",id);
            if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("EVE_FIGHTER_BAY",t.Key);return t.Value;}
        int Count(int id){var value=Read(id,null);if(value>12||value!=Math.Truncate(value))throw new EngineException("EVE_FIGHTER_BAY","Bounded integral tube/class count required.");return (int)value;}
        return new(Read(2055,9),Count(2216),new(Count(2217),Count(2218),Count(2219)));
    }
    public static void AddResources(EveFitAnalysis result)
    {
        var bay=result.FighterBay!;var all=result.FighterEntities.Values.ToArray();var deployed=all.Where(f=>f.Deployed).ToArray();
        var resources=new List<ResourceUsage>{new("fighterBay","m3",all.Sum(f=>f.MemberIds.Count*f.VolumePerMemberCubicMeters),bay.CapacityCubicMeters),
            new("fighterTubes","count",deployed.Length,bay.MaximumSquadrons)};
        foreach(var kind in new[]{"light","support","heavy"})resources.Add(new("fighterClass."+kind,"count",deployed.Count(f=>f.SquadronClass==kind),bay.ClassLimits.For(kind)));
        foreach(var resource in resources){result.Resources.Add(resource);if(!resource.WithinCapacity)result.Errors.Add(new("FIGHTER_LIMIT_EXCEEDED",resource.Id){Details=new("/fighters",ResourceId:resource.Id,Used:resource.Used,Limit:resource.Capacity)});}
        var occupancy=EveFighterOccupancies.Build(result);
        foreach(var pair in occupancy.LoadedClasses.Select(p=>(Id:"fighterLoadedClass."+p.Key,Reading:p.Value))
            .Prepend((Id:"fighterLoadedTubes",Reading:occupancy.LoadedTubes))){
            if(pair.Reading.State=="exceeded")result.Errors.Add(new("FIGHTER_LOADED_LIMIT_EXCEEDED",pair.Id){
                Details=new("/fighters",ResourceId:pair.Id,Used:pair.Reading.KnownCount,Limit:pair.Reading.Limit,Dependencies:pair.Reading.AttributeKeys)});
        }
        if(occupancy.LoadedTubes.TotalCount is null)result.Warnings.Add(new("FIGHTER_LOADING_LOCATION_INCOMPLETE","Legacy stowed squadron location is unknown; loaded quotas are incomplete."));
        // Explicit tube identities are checked separately from legacy deployment quotas.
        // Do not silently invent a tube for old saves with an unspecified location.
        foreach(var occupied in all.Where(f=>f.Location=="tube").GroupBy(f=>f.TubeIndex)){
            if(occupied.Key>=bay.MaximumSquadrons)foreach(var fighter in occupied)
                result.Errors.Add(new("FIGHTER_TUBE_UNAVAILABLE","Explicit tube exceeds fitted ship tube count.",fighter.InstanceId){Details=new("/fighters",fighter.TypeId,fighter.InstanceId,"fighterTubes",occupied.Key,bay.MaximumSquadrons)});
            if(occupied.Count()>1)foreach(var fighter in occupied)
                result.Errors.Add(new("FIGHTER_TUBE_OCCUPIED","Multiple squadrons declare the same tube.",fighter.InstanceId));
        }
        foreach(var fighter in all)if(fighter.MemberIds.Count>fighter.MaximumMembers)result.Errors.Add(new("FIGHTER_MEMBERS_EXCEEDED","Roster exceeds fitted squadron size.",fighter.InstanceId){
            Details=new("/fighters",fighter.TypeId,fighter.InstanceId,"members",fighter.MemberIds.Count,fighter.MaximumMembers,Dependencies:["fighter."+fighter.InstanceId+"/2215"])});
    }
}
