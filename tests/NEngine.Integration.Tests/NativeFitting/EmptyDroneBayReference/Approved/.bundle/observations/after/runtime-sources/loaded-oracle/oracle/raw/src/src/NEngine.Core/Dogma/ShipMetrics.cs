namespace NEngine.Core.Dogma;

public sealed record DamageProfile(double Em, double Explosive, double Kinetic, double Thermal)
{
    public static DamageProfile Omni => new(.25,.25,.25,.25);
    public DamageProfile Normalize()
    {
        var values=new[]{Em,Explosive,Kinetic,Thermal};
        if(values.Any(v=>!double.IsFinite(v)||v<0))throw new EngineException("DAMAGE_PROFILE","Weights must be finite and nonnegative.");
        var sum=values.Sum();
        // Relative weights may each be finite while their sum overflows. Scaling
        // only this boundary preserves existing finite-sum rounding and hashes.
        if(double.IsPositiveInfinity(sum)){
            var maximum=values.Max();var scaled=values.Select(v=>v/maximum).ToArray();var scaledSum=scaled.Sum();
            return new(scaled[0]/scaledSum,scaled[1]/scaledSum,scaled[2]/scaledSum,scaled[3]/scaledSum);
        }
        if(sum<=0)throw new EngineException("DAMAGE_PROFILE","At least one damage component is required.");
        return new(Em/sum,Explosive/sum,Kinetic/sum,Thermal/sum);
    }
    public Dictionary<string,double> Components()=>new(){["em"]=Em,["explosive"]=Explosive,["kinetic"]=Kinetic,["thermal"]=Thermal};
}
public sealed record EveMetricContext
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? AreaEffectMode { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ReactiveArmorMode { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveStaticCommandBurstSource>? CommandBurstSources { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveStaticCommandBurstSource>? PhenomenaSources { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveEwarEmitter>? RemoteTrackingSources { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveEwarEmitter>? WeaponDisruptionSources { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveEwarEmitter>? RemoteSensorSources { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveEwarEmitter>? SensorDampeningSources { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveEwarEmitter>? EwarSources { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveEwarEmitter>? EcmSources { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveStaticRepairEmitter>? RemoteRepairSources { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<EveStaticRepairDroneEmitter>? RemoteRepairDroneSources { get; init; }
    public OutputQuery? Output { get; init; }
    public DamageProfile IncomingDamage { get; init; } = DamageProfile.Omni;
    public double CapacitorFraction { get; init; } = 1;
    public double ShieldFraction { get; init; } = 1;
    public EveMetricContext Normalize()
    {
        if(AreaEffectMode is not(null or "assume_self_reception"))throw new EngineException("STATIC_AREA_RECEPTION_POLICY","Only explicit assume_self_reception is supported.",new(FieldPath:"/context/areaEffectMode"));
        if(ReactiveArmorMode is not (null or "initial"))throw new EngineException("REACTIVE_ARMOR_POLICY","Only explicit initial reactive armor is supported; adaptive state is not inferred from incoming damage.",new(FieldPath:"/context/reactiveArmorMode"));
        if(IncomingDamage is null)throw new EngineException("DAMAGE_PROFILE","Incoming damage weights must not be null.",new(FieldPath:"/context/incomingDamage"));
        RechargeMath.CheckFraction(CapacitorFraction);RechargeMath.CheckFraction(ShieldFraction);
        Output?.Validate();
        EveStaticCommandBurstContext.Validate(CommandBurstSources);
        EveStaticCommandBurstContext.Validate(PhenomenaSources);
        ValidateInteractionSources(RemoteTrackingSources,"/context/remoteTrackingSources");
        ValidateInteractionSources(WeaponDisruptionSources,"/context/weaponDisruptionSources");
        var interactionSources=(RemoteTrackingSources??[]).Concat(WeaponDisruptionSources??[]).ToArray();
        if(interactionSources.Length>64||interactionSources.Select(s=>s.Id).Distinct(StringComparer.Ordinal).Count()!=interactionSources.Length)
            throw new EngineException("EVE_WEAPON_CONTEXT_INPUT","At most 64 unique source IDs required across both weapon effect families.",new(FieldPath:"/context"));
        ValidateInteractionSources(RemoteSensorSources,"/context/remoteSensorSources","EVE_INCOMING_CONTEXT_INPUT");
        ValidateInteractionSources(SensorDampeningSources,"/context/sensorDampeningSources","EVE_INCOMING_CONTEXT_INPUT");
        ValidateInteractionSources(EwarSources,"/context/ewarSources","EVE_INCOMING_CONTEXT_INPUT");
        ValidateInteractionSources(EcmSources,"/context/ecmSources","EVE_INCOMING_CONTEXT_INPUT");
        if(RemoteRepairSources is {} repairs&&(repairs.Count>64||repairs.Any(s=>s is null||s.Fit is null
            ||string.IsNullOrWhiteSpace(s.Id)||string.IsNullOrWhiteSpace(s.ModuleId)||!double.IsFinite(s.DistanceMeters)
            ||s.DistanceMeters is <0 or >1e9||s.CompletedCycles is <0 or >1000)))
            throw new EngineException("EVE_INCOMING_CONTEXT_INPUT","Use bounded repair sources and 0..1000 explicit completed cycles.",new(FieldPath:"/context/remoteRepairSources"));
        if(RemoteRepairDroneSources is {} drones&&(drones.Count>64||drones.Any(s=>s is null||s.Fit is null||string.IsNullOrWhiteSpace(s.Id)||string.IsNullOrWhiteSpace(s.DroneId)||!double.IsFinite(s.DistanceMeters)||s.DistanceMeters is <0 or >1e9)))
            throw new EngineException("EVE_INCOMING_CONTEXT_INPUT","Use bounded repair-drone sources.",new(FieldPath:"/context/remoteRepairDroneSources"));
        if(RemoteRepairDroneSources?.Any(s=>s.TargetRelation!="external_ship")==true)
            throw new EngineException("EVE_REMOTE_REPAIR_DRONE_RELATION","Explicit external_ship relation is required; owner repair is forbidden by the retained native policy.",new(FieldPath:"/context/remoteRepairDroneSources"));
        var allIncoming=interactionSources.Concat(RemoteSensorSources??[]).Concat(SensorDampeningSources??[]).Concat(EwarSources??[]).Concat(EcmSources??[])
            .Select(s=>s.Id).Concat(RemoteRepairSources?.Select(s=>s.Id)??[]).Concat(RemoteRepairDroneSources?.Select(s=>s.Id)??[]).ToArray();
        if(allIncoming.Length>64||allIncoming.Distinct(StringComparer.Ordinal).Count()!=allIncoming.Length)
            throw new EngineException("EVE_INCOMING_CONTEXT_INPUT","At most 64 unique source IDs required across all incoming effect families.",new(FieldPath:"/context"));
        return this with{IncomingDamage=IncomingDamage.Normalize()};
    }
    static void ValidateInteractionSources(List<EveEwarEmitter>? sources,string path,string code="EVE_WEAPON_CONTEXT_INPUT")
    { if(sources is null)return; if(sources.Count>64||sources.Any(s=>s is null||s.Fit is null||string.IsNullOrWhiteSpace(s.Id)||string.IsNullOrWhiteSpace(s.ModuleId)||!double.IsFinite(s.DistanceMeters)||s.DistanceMeters<0||s.DistanceMeters>1e9)||sources.Select(s=>s.Id).Distinct(StringComparer.Ordinal).Count()!=sources.Count) throw new EngineException(code,"Use up to64 unique complete bounded interaction sources.",new(FieldPath:path)); }
}
public sealed record LayerDefense(string Layer,double Hitpoints,Dictionary<string,double> Resonances,
    Dictionary<string,double> ResistancesPercent,double WeightedResonance,double? EffectiveHitpoints,bool ImmuneToProfile);
public sealed record DefenseMetrics(DamageProfile IncomingDamage,IReadOnlyList<LayerDefense> Layers,
    double RawHitpoints,double? EffectiveHitpoints,bool ImmuneToProfile,string Scope="paper_ehp_without_repairs_regeneration_or_bleedthrough");
public sealed record RechargeMetrics(double Capacity,double NominalRechargeSeconds,double QueryFraction,
    double InstantaneousRecharge,double PeakRecharge,double PeakFraction=.25,string CapacityUnit="scalar")
{ public string RateUnit=>CapacityUnit+"/s"; }
public sealed record CapacitorConsumer(string InstanceId,int EffectId,double CapacitorPerCycle,double CycleSeconds,double AverageDrain)
{
    public double? EffectDurationSeconds { get; init; }
    public double? ReactivationDelaySeconds { get; init; }
    public string? TimingPolicy { get; init; }
}
public sealed record CapacitorMetrics(RechargeMetrics Recharge,double AverageActiveDrain,double PeakSurplus,
    bool StableFromFullInAverageModel,double? StableFraction,double? UnstableFraction,
    IReadOnlyList<CapacitorConsumer> Consumers,
    string Scope="constant_average_load_model_not_discrete_activation_guarantee")
{ public double NetRechargeAtQueryFraction=>Recharge.InstantaneousRecharge-AverageActiveDrain; }

public static class RechargeMath
{
    public static void CheckFraction(double value)
    {if(!double.IsFinite(value)||value<0||value>1)throw new EngineException("RECHARGE_FRACTION","Fraction must be in [0,1].");}
    private static void Check(double capacity,double seconds)
    {
        if(!double.IsFinite(capacity)||capacity<0||!double.IsFinite(seconds)||seconds<0||capacity>0&&seconds<=0)
            throw new EngineException("RECHARGE_PARAMETERS","Positive capacity requires a finite positive recharge parameter.");
    }
    public static double Rate(double capacity,double seconds,double fraction)
    {
        Check(capacity,seconds);CheckFraction(fraction);
        return capacity==0?0:AttributeEvaluator.Finite(10*capacity/seconds*(Math.Sqrt(fraction)-fraction));
    }
    public static double AmountAfterNoLoad(double capacity,double seconds,double fraction,double elapsedSeconds)
    {
        Check(capacity,seconds);CheckFraction(fraction);
        if(!double.IsFinite(elapsedSeconds)||elapsedSeconds<0)throw new EngineException("RECHARGE_TIME","Elapsed time must be finite and nonnegative.");
        if(capacity==0)return 0;
        var root=1-(1-Math.Sqrt(fraction))*Math.Exp(-5*elapsedSeconds/seconds);
        return AttributeEvaluator.Finite(capacity*root*root);
    }
    public static RechargeMetrics Describe(double capacity,double seconds,double fraction,string unit="scalar")
        =>new(capacity,seconds,fraction,Rate(capacity,seconds,fraction),Rate(capacity,seconds,.25),CapacityUnit:unit);
    public static CapacitorMetrics Capacitor(double capacity,double seconds,double fraction,double drain,IReadOnlyList<CapacitorConsumer>? consumers=null)
    {
        if(!double.IsFinite(drain)||drain<0)throw new EngineException("CAPACITOR_DRAIN","Drain must be finite and nonnegative.");
        var recharge=Describe(capacity,seconds,fraction,"gj");var stable=drain<=recharge.PeakRecharge;
        double? high=null,low=null;
        if(stable&&capacity>0)
        {
            var discriminant=drain==0?1:Math.Max(0,1-drain/recharge.PeakRecharge);
            var root=Math.Sqrt(discriminant);high=Math.Pow((1+root)/2,2);low=Math.Pow((1-root)/2,2);
        }
        return new(recharge,drain,recharge.PeakRecharge-drain,stable,high,low,consumers??[]);
    }
}

public static class ShipMetrics
{
    public static IEnumerable<(string Name,int Hp,int Em,int Explosive,int Kinetic,int Thermal)> DefenseAttributes =>
        [("shield",263,271,272,273,274),("armor",265,267,268,269,270),("hull",9,113,111,109,110)];
    public static LayerDefense Layer(string name,double hp,IReadOnlyDictionary<string,double> resonances,DamageProfile profile)
    {
        if(!double.IsFinite(hp)||hp<0)throw new EngineException("DEFENSE_HP","Hitpoints must be finite and nonnegative.");
        var weights=profile.Normalize().Components();
        if(resonances.Count!=4||weights.Keys.Any(k=>!resonances.TryGetValue(k,out var v)||!double.IsFinite(v)||v<0))
            throw new EngineException("DEFENSE_RESONANCE","Four finite nonnegative resonances are required.");
        var weighted=AttributeEvaluator.Finite(weights.Sum(w=>w.Value*resonances[w.Key]));
        var immune=hp>0&&weighted==0;
        return new(name,hp,resonances.ToDictionary(p=>p.Key,p=>p.Value),resonances.ToDictionary(p=>p.Key,p=>AttributeEvaluator.Finite(100*(1-p.Value))),weighted,
            immune?null:hp==0?0:AttributeEvaluator.Finite(hp/weighted),immune);
    }
    public static (DefenseMetrics Defense,RechargeMetrics Shield,CapacitorMetrics Capacitor) Analyze(DogmaEvaluator evaluator,
        EveMetricContext context,IReadOnlyList<CapacitorConsumer> consumers,string entityId="ship")
    {
        double Read(int attr,int unit)
        {
            var trace=evaluator.Evaluate(entityId,attr);
            if(trace.UnitId!=unit)throw new EngineException("EVE_UNIT",trace.Key);
            return trace.Value;
        }
        var layers=new List<LayerDefense>();
        foreach(var (name,hp,em,explosive,kinetic,thermal) in DefenseAttributes)
            layers.Add(Layer(name,Read(hp,113),new Dictionary<string,double>{["em"]=Read(em,108),["explosive"]=Read(explosive,108),
                ["kinetic"]=Read(kinetic,108),["thermal"]=Read(thermal,108)},context.IncomingDamage));
        var immune=layers.Any(l=>l.ImmuneToProfile);
        var defense=new DefenseMetrics(context.IncomingDamage,layers,layers.Sum(l=>l.Hitpoints),
            immune?null:AttributeEvaluator.Finite(layers.Sum(l=>l.EffectiveHitpoints!.Value)),immune);
        return(defense,RechargeMath.Describe(layers[0].Hitpoints,Read(479,101)/1000,context.ShieldFraction,"hp"),
            RechargeMath.Capacitor(Read(482,114),Read(55,101)/1000,context.CapacitorFraction,consumers.Sum(c=>c.AverageDrain),consumers));
    }
}
