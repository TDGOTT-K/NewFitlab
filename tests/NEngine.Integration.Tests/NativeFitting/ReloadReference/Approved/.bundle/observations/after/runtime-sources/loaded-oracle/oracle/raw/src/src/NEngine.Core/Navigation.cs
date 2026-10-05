namespace NEngine.Core;

public sealed record NavigationRequest(string Mode,string TargetId,double DistanceMeters,double SpeedFraction,Vec3? OrbitAxis=null);
public sealed record NavigationSample(long TimeUs,Vec3 SourcePosition,Vec3 TargetPosition,Vec3 TargetVelocity,
    double MaximumSpeed,double ResponseSeconds,Vec3 CommandedVelocity,double DistanceMeters)
{
    public long EffectSequence { get; init; }
}
public sealed record NavigationState(NavigationRequest Request,long IssuedAtUs,NavigationSample? Sample=null,
    string Status="active",string? EndReason=null,string RuleVersion=NavigationSystem.RuleVersion)
{
    public string? EndTripId { get; init; }
}

public static class NavigationSystem
{
    public const string RuleVersion="sampled-relative-guidance-v4";
    public const long SampleIntervalUs=100_000;
    public static void ValidateRequest(NavigationRequest r)
    {
        if(r.Mode is not ("approach" or "keep_range" or "orbit")||string.IsNullOrWhiteSpace(r.TargetId)
            ||!double.IsFinite(r.DistanceMeters)||r.DistanceMeters<0||r.DistanceMeters>1e9
            ||!double.IsFinite(r.SpeedFraction)||r.SpeedFraction<=0||r.SpeedFraction>1)
            throw new EngineException("NAVIGATION_REQUEST","Explicit mode, target, bounded distance and speed fraction required.");
        if(r.Mode=="orbit"){
            if(r.DistanceMeters<=0||r.OrbitAxis is null)throw new EngineException("NAVIGATION_ORBIT","Positive radius and explicit orbit axis required.");
            WorldFactory.CheckVector(r.OrbitAxis);
            if(r.OrbitAxis.Length()<1e-9)throw new EngineException("NAVIGATION_ORBIT","Orbit axis cannot be zero.");
        }else if(r.OrbitAxis is not null)throw new EngineException("NAVIGATION_ORBIT","Orbit axis belongs only to orbit guidance.");
    }
    private static double Dot(Vec3 a,Vec3 b)=>a.X*b.X+a.Y*b.Y+a.Z*b.Z;
    private static Vec3 Cross(Vec3 a,Vec3 b)=>new(a.Y*b.Z-a.Z*b.Y,a.Z*b.X-a.X*b.Z,a.X*b.Y-a.Y*b.X);
    private static Vec3 Unit(Vec3 a,Vec3 fallback)=>a.Length()<1e-9?fallback:a*(1/a.Length());
    public static NavigationSample Compute(NavigationRequest r,long now,Vec3 position,Vec3 targetPosition,Vec3 targetVelocity,double maximumSpeed,double responseSeconds)
    {
        ValidateRequest(r);WorldFactory.CheckVector(position);WorldFactory.CheckVector(targetPosition);WorldFactory.CheckVector(targetVelocity);
        if(now<0||!double.IsFinite(maximumSpeed)||maximumSpeed<0||maximumSpeed>1e9||!double.IsFinite(responseSeconds)||responseSeconds<0||responseSeconds>3600)
            throw new EngineException("NAVIGATION_SAMPLE","Invalid sampled guidance parameters.");
        var offset=position-targetPosition;var distance=offset.Length();var horizon=Math.Max(1,2*responseSeconds);var limit=maximumSpeed*r.SpeedFraction;
        Vec3 command;
        if(r.Mode=="orbit"){
            var axis=Unit(r.OrbitAxis!,new(0,0,1));var height=Dot(offset,axis);var planar=offset-axis*height;
            var fallback=Unit(Cross(axis,Math.Abs(axis.X)<.9?new(1,0,0):new(0,1,0)),new(0,1,0));
            var radial=Unit(planar,fallback);var tangent=Cross(axis,radial);
            command=targetVelocity+tangent*limit-radial*((planar.Length()-r.DistanceMeters)/horizon)-axis*(height/horizon);
        }else{
            var error=distance-r.DistanceMeters;if(r.Mode=="approach")error=Math.Max(0,error);
            command=targetVelocity-Unit(offset,new(1,0,0))*(error/horizon);
        }
        if(command.Length()>limit&&command.Length()>0)command*=limit/command.Length();
        WorldFactory.CheckVector(command);
        return new(now,position,targetPosition,targetVelocity,maximumSpeed,responseSeconds,command,distance);
    }
    public static void Validate(ShipState ship,WorldState world)
    {
        if(ship.Navigation is not {} state)return;ValidateRequest(state.Request);
        var target=world.Ships.FirstOrDefault(s=>s.Id==state.Request.TargetId);
        var trip=state.EndTripId is null?null:world.SpatialTrips.SingleOrDefault(t=>t.Plan.Id==state.EndTripId);
        if(state.EndTripId is not null&&(state.Status!="ended"||state.EndReason!="TARGET_NOT_IN_SPACE"||trip?.Plan.ShipId!=target?.Id
            ||trip?.DepartureSequence is null||trip.Plan.DepartAtUs<state.IssuedAtUs||trip.Plan.DepartAtUs>world.TimeUs||trip.DepartureSequence<=state.Sample?.EffectSequence))
            throw new EngineException("CHECKPOINT_NAVIGATION","Missing historical departure cause.");
        if(state.RuleVersion!=RuleVersion||state.IssuedAtUs<0||state.IssuedAtUs>world.TimeUs||target is null||target.Id==ship.Id
            ||state.Status is not ("active" or "ended"))throw new EngineException("CHECKPOINT_NAVIGATION","Invalid navigation state or identity.");
        if(state.Status=="active"&&(!DroneSystem.InSpace(ship)||!DroneSystem.InSpace(target)||state.EndReason is not null||state.Sample is null)
            ||state.Status=="ended"&&(state.EndReason is not ("SOURCE_DESTROYED" or "TARGET_DESTROYED" or "TARGET_NOT_IN_SPACE")
                ||state.EndReason=="SOURCE_DESTROYED"&&!ship.Destroyed||state.EndReason=="TARGET_DESTROYED"&&!target.Destroyed
                ||state.EndReason=="TARGET_NOT_IN_SPACE"&&DroneSystem.InSpace(target)&&trip is null))
            throw new EngineException("CHECKPOINT_NAVIGATION","Invalid navigation lifecycle.");
        if(state.Sample is {} sample){
            var expected=Compute(state.Request,sample.TimeUs,sample.SourcePosition,sample.TargetPosition,sample.TargetVelocity,sample.MaximumSpeed,sample.ResponseSeconds) with{EffectSequence=sample.EffectSequence};
            var historical=NativeDroneRuntime.Historical(world,sample.EffectSequence+1) with{TimeUs=sample.TimeUs,Effects=world.Effects.Where(e=>e.TargetId==ship.Id&&e.Channel is EffectChannel.Mass or EffectChannel.InertiaModifier or EffectChannel.Propulsion
                &&e.StartEventSequence<=sample.EffectSequence&&(e.EndEventSequence is null||e.EndEventSequence>sample.EffectSequence)).Select(e=>e with{Status="active"}).ToList()};
            var response=EffectSystem.Query(historical,ship.Id).InertiaSeconds??0;
            if(expected!=sample||sample.TimeUs<state.IssuedAtUs||sample.TimeUs>world.TimeUs||sample.TimeUs%SampleIntervalUs!=0
                ||sample.EffectSequence<0||sample.EffectSequence>world.EventSequence||sample.ResponseSeconds!=response||state.Status=="active"&&ship.CommandedVelocity!=sample.CommandedVelocity)
                throw new EngineException("CHECKPOINT_NAVIGATION","Guidance sample or latched command differs.");
            if(state.Status=="active"&&(sample.TimeUs!=world.TimeUs/ SampleIntervalUs*SampleIntervalUs
                ||sample.TimeUs==world.TimeUs&&(sample.SourcePosition!=ship.Position||sample.TargetPosition!=target.Position)))
                throw new EngineException("CHECKPOINT_NAVIGATION","Guidance sample does not describe the last navigation clock boundary.");
        }
    }
}
