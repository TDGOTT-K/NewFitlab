namespace NEngine.Core;

public sealed record WarpTravelInput(double DistanceMeters,double MaximumWarpAuPerSecond,double MaximumSubwarpMetersPerSecond)
{
    public string RuleVersion { get; init; }=WarpTravel.RuleVersion;
}
public sealed record WarpTravelTiming(double DistanceAu,double AccelerationRate,double DecelerationRate,double DropoutMetersPerSecond,
    double PeakMetersPerSecond,double AccelerationDistanceMeters,double CruiseDistanceMeters,double DecelerationDistanceMeters,
    double AccelerationSeconds,double CruiseSeconds,double DecelerationSeconds,double TotalSeconds,long DurationUs,
    double OmittedEntryDistanceMeters,double OmittedExitDistanceMeters)
{
    public string RuleVersion=>WarpTravel.RuleVersion;
    public string Verification=>"community_formula_with_historical_ccp_phase_rates_not_current_server_certification";
    public string Scope=>"in_warp_time_only_no_alignment_capacitor_disruption_bubbles_or_exact_position";
    public string Rounding=>"ceiling_to_microsecond_for_experiment_scheduler_not_server_tick";
    public string DistancePolicy=>"nominal_phase_distances_omit_entry_one_meter_and_exit_dropout_over_deceleration_rate_no_exact_trajectory";
    public double OmittedDistanceFraction=>(OmittedEntryDistanceMeters+OmittedExitDistanceMeters)/(DistanceAu*WarpTravel.AstronomicalUnitMeters);
    public string SourceCaveat=>"published_1.36_AU_per_s_50_AU_table_cell_is_100s_but_formula_ceiling_is_101s_no_special_correction";
}
public sealed record WarpTravelSample(double ElapsedSeconds,string Phase,double PhaseElapsedSeconds,double PhaseRemainingSeconds,double RemainingSeconds);
public sealed record WarpTravelQuery(WarpTravelInput Input,List<double> SampleTimesSeconds);
public sealed record WarpTravelReport(WarpTravelInput Input,WarpTravelTiming Timing,IReadOnlyList<WarpTravelSample> Samples);
public sealed record WarpTransitView(string TripId,string ShipId,long DepartedAtUs,long ArriveAtUs,WarpTravelTiming Timing,WarpTravelSample Sample)
{
    public PartialWarpEndpoint? Endpoint { get; init; }
}

public static class WarpTravel
{
    public const string RuleVersion="community-warp-time-v1";
    public const double AstronomicalUnitMeters=149597870700d;
    public static void ValidateInput(WarpTravelInput input,bool allowStationary=false){
        if(input is null||input.RuleVersion!=RuleVersion||!double.IsFinite(input.DistanceMeters)||input.DistanceMeters<150000||input.DistanceMeters>1000*AstronomicalUnitMeters
            ||!double.IsFinite(input.MaximumWarpAuPerSecond)||input.MaximumWarpAuPerSecond is <.01 or >100
            ||!double.IsFinite(input.MaximumSubwarpMetersPerSecond)||(input.MaximumSubwarpMetersPerSecond is <.001 or >1e9)&&!(allowStationary&&input.MaximumSubwarpMetersPerSecond==0))
            throw new EngineException("WARP_TIME_INPUT","Admitted community model requires 150km..1000AU, 0.01..100AU/s and 0.001..1e9m/s; no missing values are inferred.");
    }
    public static WarpTravelTiming Calculate(WarpTravelInput input){
        ValidateInput(input);
        var k=input.MaximumWarpAuPerSecond;var j=Math.Min(k/3,2);var dropout=Math.Min(input.MaximumSubwarpMetersPerSecond/2,100);
        var maximum=k*AstronomicalUnitMeters;var threshold=maximum/k+maximum/j;
        var shortWarp=input.DistanceMeters<threshold;var peak=shortWarp?input.DistanceMeters/(1/k+1/j):maximum;
        var accelerationDistance=peak/k;var decelerationDistance=peak/j;var cruiseDistance=shortWarp?0:input.DistanceMeters-threshold;
        var acceleration=Math.Log(peak/k)/k;var cruise=cruiseDistance/peak;var deceleration=Math.Log(peak/dropout)/j;var total=acceleration+cruise+deceleration;
        if(!double.IsFinite(total)||acceleration<=0||deceleration<=0||total>1e9)
            throw new EngineException("WARP_TIME_DOMAIN","Positive finite phase times within calculation budget required.");
        return new(input.DistanceMeters/AstronomicalUnitMeters,k,j,dropout,peak,accelerationDistance,cruiseDistance,decelerationDistance,
            acceleration,cruise,deceleration,total,checked((long)Math.Ceiling(total*1e6)),1,dropout/j);
    }
    public static WarpTravelSample Sample(WarpTravelInput input,double elapsedSeconds)=>SampleTiming(Calculate(input),elapsedSeconds);
    private static WarpTravelSample SampleTiming(WarpTravelTiming timing,double elapsedSeconds){
        if(!double.IsFinite(elapsedSeconds)||elapsedSeconds<0)throw new EngineException("WARP_TIME_SAMPLE","Finite nonnegative elapsed time required.");
        if(elapsedSeconds>=timing.TotalSeconds)return new(elapsedSeconds,"complete",elapsedSeconds-timing.TotalSeconds,0,0);
        var accelerationEnd=timing.AccelerationSeconds;var cruiseEnd=accelerationEnd+timing.CruiseSeconds;
        var phase=elapsedSeconds<accelerationEnd?"accelerating":elapsedSeconds<cruiseEnd?"cruising":"decelerating";
        var start=phase=="accelerating"?0:phase=="cruising"?accelerationEnd:cruiseEnd;
        var end=phase=="accelerating"?accelerationEnd:phase=="cruising"?cruiseEnd:timing.TotalSeconds;
        return new(elapsedSeconds,phase,elapsedSeconds-start,end-elapsedSeconds,timing.TotalSeconds-elapsedSeconds);
    }
    public static WarpTravelReport Describe(WarpTravelQuery query){
        if(query is null||query.SampleTimesSeconds is null||query.SampleTimesSeconds.Count>10000)throw new EngineException("WARP_TIME_QUERY","At most 10000 explicit sample times required.");
        var timing=Calculate(query.Input);return new(query.Input with{},timing,query.SampleTimesSeconds.Select(t=>SampleTiming(timing,t)).ToArray());
    }
    public static SpatialTrip PlanTrip(string id,string shipId,long departureUs,Vec3 arrivalPosition,WarpTravelInput input){
        var timing=Calculate(input);
        if(departureUs<0||departureUs>3600_000_000L||timing.DurationUs>3600_000_000L-departureUs)
            throw new EngineException("WARP_TRANSIT_HORIZON","Declared transit must fit within the engine's one-hour horizon.");
        WorldFactory.CheckVector(arrivalPosition);
        return new(id,shipId,departureUs,departureUs+timing.DurationUs,arrivalPosition){WarpTravel=input with{}};
    }
    public static IReadOnlyList<WarpTransitView> Observe(WorldState world,string team)=>world.SpatialTrips.Where(t=>t.Status=="inTransit"&&t.TravelInput is not null&&world.Ships.Single(s=>s.Id==t.Plan.ShipId).Team==team)
        .OrderBy(t=>t.Plan.Id,StringComparer.Ordinal).Select(t=>{
            var timing=Calculate(t.TravelInput!);return new WarpTransitView(t.Plan.Id,t.Plan.ShipId,t.Plan.DepartAtUs,t.ArrivalUs!.Value,timing,SampleTiming(timing,(world.TimeUs-t.Plan.DepartAtUs)/1e6)){Endpoint=t.Endpoint};
        }).ToArray();
}
