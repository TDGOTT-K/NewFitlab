# T172 冻结来源最短原文窗口

Packaged excerpts only; not a capture, approved bundle, or source-policy exception.

两份完整原文件SHA及以下五段编号窗口已与封存原文逐UTF8字节核对；原源码只读。
完整预检与原来源索引见ordinary-empty-drone-resource-preflight/material.md。
这些窗口不是新捕获、批准bundle或源码门控例外。

## oracle/raw/src/src/NEngine.Core/Dogma/EveFitting.cs

Full-file SHA256: e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16

Window 847-866

~~~csharp
        double Read(string item,int attr,int? expectedUnit)
        {
            var trace=evaluator.Evaluate(item,attr);
            if (trace.UnitId!=expectedUnit) throw new EngineException("EVE_UNIT",trace.Key);
            return trace.Value;
        }
        foreach(var row in new[]{new ResourceUsage("cpu","cpu",Read("ship",49,106),Read("ship",48,106)),
            new ResourceUsage("powergrid","pg",Read("ship",15,107),Read("ship",11,107)),
            // Official upgradeCost has no unitID; upgradeCapacity explicitly uses 120. This binding is intentional.
            new ResourceUsage("calibration","scalar",modules.Values.Where(m=>m.Effects.Contains(2663)).Sum(m=>Read(m.Node.Id,1153,null)),Read("ship",1132,120))})
        {
            if(row.Used<0 || row.Capacity<0 || !double.IsFinite(row.Used) || !double.IsFinite(row.Capacity))
                throw new EngineException("EVE_RESOURCE_VALUE",row.Id);
            result.Resources.Add(row);
            if (!row.WithinCapacity) result.Warnings.Add(new("RESOURCE_EXCEEDED",$"{row.Id}: {row.Used:R} > {row.Capacity:R}"){
                Details=new("/items",request.ShipTypeId,"ship",row.Id,row.Used,row.Capacity,Dependencies:row.Id switch{"cpu"=>["ship/49","ship/48"],"powergrid"=>["ship/15","ship/11"],_=>["ship/1132"]})});
        }
        result.MetricResourceSourceKeys["calibration"]=modules.Values.Where(m=>m.Effects.Contains(2663))
            .Select(m=>m.Node.Id+"/1153").Order(StringComparer.Ordinal).ToArray();
        foreach(var (input,node,_) in modules.Values.Where(m=>m.Input.ChargeTypeId is not null && m.Input.Online&&!EveAncillaryRepairs.Group(m.Node.GroupId)&&m.Node.GroupId is not(512 or 862 or 76 or 481 or 483 or 589 or 899 or 1770 or 1699 or 1700 or 4807)&&!m.Effects.Any(EveDisruption.Recognized)&&!m.Effects.Any(EveSensorBoost.Recognized)&&!m.Effects.Any(EveLocalSensorBoost.Recognized)&&!m.Effects.Any(EveTrackingScripts.Recognized)))
~~~

Window 867-889

~~~csharp
        {
            var baseline=EveWeaponBaseline.Analyze(store,input.TypeId,input.ChargeTypeId!.Value);
            var entropic=baseline.Mechanism=="entropic_turret_cold_baseline";var vorton=node.GroupId==4060;
            var turret=entropic||baseline.Mechanism=="conventional_turret_baseline";
            var components=new Dictionary<string,double>();
            foreach(var (id,name) in new[]{(114,"em"),(116,"explosive"),(117,"kinetic"),(118,"thermal")})
                components[name]=AttributeEvaluator.Finite(Read("charge."+input.Id,id,113)*(turret||vorton?Read(node.Id,64,104):1));
            var cycle=Read(node.Id,51,101)/1000;
            if(cycle<=0 || components.Values.Any(v=>v<0))throw new EngineException("EVE_WEAPON_VALUE",input.Id);
            var volley=AttributeEvaluator.Finite(components.Values.Sum());
            var projection=turret?new TurretProjection(Read(node.Id,54,1),new(Read(node.Id,160,null),Read(node.Id,620,1),Read(node.Id,158,1))):null;
            if(projection is not null)TurretMath.Validate(projection.Settings);
            var missile=turret||vorton?null:new MissileApplicationSettings(Read("charge."+input.Id,654,1),Read("charge."+input.Id,653,10),Read("charge."+input.Id,1353,null));
            if(missile is not null)MissileMath.Validate(missile);
            // SDE maxVelocity (37) uses legacy unit 11, whose display is m/sec although
            // its unit name says Acceleration. Bind this attribute explicitly; do not reinterpret all unit-11 values.
            var flight=turret||vorton?null:new MissileFlightProjection(Read("charge."+input.Id,37,11),Read("charge."+input.Id,281,101)/1000,Read("charge."+input.Id,9,113))
                {SignatureRadiusMeters=Read("charge."+input.Id,552,1),VelocityUnitBinding="sde_attr37_legacy_unit11_display_m_per_s"};
            if(flight is not null&&(flight.SpeedMetersPerSecond<=0||flight.LifetimeSeconds<=0||flight.Hitpoints<=0))throw new EngineException("EVE_MISSILE_FLIGHT","Positive flight speed, lifetime and HP required.");
            var chargeNode=graph.Items.Single(n=>n.Id=="charge."+input.Id);
            var crystal=node.GroupId==53?EveCrystals.Project(evaluator,chargeNode):null;
            var reloadReason=crystal is not null?"INSTALLED_CRYSTAL_NOT_CONSUMABLE_MAGAZINE":turret&&node.GroupId is not (55 or 74 or 1986)?"TURRET_CHARGE_CONSUMPTION_UNVERIFIED"
                :!node.Attributes.ContainsKey(38)||!chargeNode.Attributes.ContainsKey(161)?"EXPLICIT_VOLUME_REQUIRED"
~~~

Window 913-924

~~~csharp
        var maximumDrones=Read("pilot",352,null);
        if(maximumDrones<0||maximumDrones!=Math.Truncate(maximumDrones))throw new EngineException("EVE_DRONE_COUNT","Integral nonnegative drone control limit required.");
        foreach(var row in new[]{new ResourceUsage("droneBay","m3",result.DroneEntities.Values.Sum(d=>d.VolumeCubicMeters),Read("ship",283,9)),
            new ResourceUsage("droneBandwidth","Mbit/s",result.DroneEntities.Values.Where(d=>d.Deployed).Sum(d=>d.BandwidthMegabitsPerSecond),Read("ship",1271,128)),
            new ResourceUsage("activeDrones","count",result.DroneEntities.Values.Count(d=>d.Deployed),maximumDrones)}){
            if(!double.IsFinite(row.Used)||!double.IsFinite(row.Capacity)||row.Used<0||row.Capacity<0)throw new EngineException("EVE_DRONE_VALUE",row.Id);
            result.Resources.Add(row);if(!row.WithinCapacity)result.Errors.Add(new("DRONE_LIMIT_EXCEEDED",row.Id){Details=new("/drones",request.ShipTypeId,ResourceId:row.Id,Used:row.Used,Limit:row.Capacity)});
        }
        var controlDistance=Read("pilot",458,1);
        if(!double.IsFinite(controlDistance)||controlDistance<0||controlDistance>1e9)throw new EngineException("EVE_DRONE_CONTROL_RANGE","Finite bounded native drone control distance required.");
        result.DroneBay=new(Read("ship",283,9),Read("ship",1271,128),checked((int)maximumDrones),controlDistance);
        if(fighters.Count>0||ship.Attributes.ContainsKey(2055)){
~~~

Window 1019-1025

~~~csharp
        }
        result.Resources.AddRange(hardpointResources);
        var output=OutputContributions.Build(store,request,result,graph,evaluator);
        if(unresolved is not null)return OutputContributions.Isolate(result,output,evaluator.Traces(),unresolved);
        result=result with{OutputContributions=output,Attributes=evaluator.Traces()};
        if(hasRemoteRepairContext){
            var interaction=EveStaticRemoteRepair.Calculate(store,new EveFitting(store),graph,result,context.RemoteRepairSources??[]);
~~~

## oracle/raw/src/src/NEngine.Core/Fitting/Contracts.cs

Full-file SHA256: 5e05863acdbef0ffbe30c4eadc479be5967e54ff820b864a6bbb768218ce50eb

Window 63-71

~~~csharp
public sealed record FitIssue(string Code, string Message, string? InstanceId = null)
{
    public DiagnosticContext? Details { get; init; }
}
public sealed record ResourceUsage(string Id, string Unit, double Used, double Capacity)
{
    public double Remaining => Capacity - Used;
    public bool WithinCapacity => Used <= Capacity;
}
~~~
