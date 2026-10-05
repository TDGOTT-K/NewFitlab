namespace NEngine.Core;

public sealed record GroupMicroJumpSettings(double RadiusMeters,int AdditionalShipLimit)
{
    public string Policy { get; init; }=GroupMicroJump.Policy;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int AdditionalCapitalShipLimit { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public long PostJumpScrambleUs { get; init; }
}
public sealed record GroupMicroJumpReceiver(string EntityId,Vec3 Before,Vec3 Velocity,int? HullGroup,string? ExclusionReason)
{
    public string EntityKind { get; init; }="ship";
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? Capital { get; init; }
    public bool Moved { get; init; }
    public Vec3? After { get; init; }
}
public sealed record GroupMicroJumpResult(IReadOnlyList<GroupMicroJumpReceiver> Receivers)
{
    public string Scope { get; init; }="complete_world_sample";
}
/// <summary>Completion snapshot and bounded, explicit experimental passenger selection.</summary>
public static class GroupMicroJump
{
    public const string Policy="native-mjfg-space-entities-completion-distance-id-serial-nullsec-experiment-v2";
    public const string ProbePolicy="native-mjfg-probe-entities-completion-distance-id-serial-nullsec-experiment-v3";
    public const string WarpProbePolicy="native-mjfg-warp-probe-entities-completion-distance-id-serial-nullsec-experiment-v4";
    public const string StasisProbePolicy="native-mjfg-stasis-probe-entities-completion-distance-id-serial-nullsec-experiment-v5";
    public static bool CarriesStasisProbes(string? policy)=>policy is StasisProbePolicy or CapitalMicroJump.FieldPolicy;
    public static bool CarriesScannerProbes(string? policy)=>policy is ProbePolicy or WarpProbePolicy or StasisProbePolicy or CapitalMicroJump.FieldPolicy;
    public static bool CarriesWarpProbes(string? policy)=>policy is WarpProbePolicy or StasisProbePolicy or CapitalMicroJump.FieldPolicy;
    public static bool KnownPolicy(string policy)=>policy is Policy or ProbePolicy or WarpProbePolicy or StasisProbePolicy or CapitalMicroJump.FieldPolicy;
    public static ShipMicroJumpSettings WithPolicy(ShipMicroJumpSettings native,string? policy){
        if(native.Group is null)return native;
        if(native.Group.Policy==CapitalMicroJump.FieldPolicy){
            if(policy!=CapitalMicroJump.FieldPolicy)throw new EngineException("MJFG_SETTINGS","Capital receiver policy cannot be replaced with an ordinary generator policy.");
            return native;
        }
        if(native.Group.Policy!=Policy)throw new EngineException("MJFG_SOURCE_POLICY","Native source registry must retain its canonical compiler policy.");
        if(policy is null||!KnownPolicy(policy)||policy==CapitalMicroJump.FieldPolicy)throw new EngineException("MJFG_SETTINGS","Explicit registered ordinary group receiver policy required.");
        return native with{Group=native.Group with{Policy=policy}};
    }
    // Explicit first receiver scope; unrecognized classes are diagnosed, never inferred from mass.
    private static readonly IReadOnlySet<int> OrdinaryGroups=new HashSet<int>{25,26,27,28,29,31,237,324,358,380,419,420,540,541,830,831,832,833,834,894,898,900,906,963,1201,1305,1527,1534};
    public static void ValidateSettings(GroupMicroJumpSettings? g){
        if(g is not null&&(!KnownPolicy(g.Policy)||!double.IsFinite(g.RadiusMeters)||g.RadiusMeters is <=0 or >1e9||g.AdditionalShipLimit is <1 or >1000
            ||(g.Policy==CapitalMicroJump.FieldPolicy?g.AdditionalCapitalShipLimit is <1 or >1000||g.PostJumpScrambleUs is <=0 or >3600_000_000L:g.AdditionalCapitalShipLimit!=0||g.PostJumpScrambleUs!=0)))
            throw new EngineException("MJFG_SETTINGS","Explicit bounded radius, passenger limit and selection/concurrency experiment required.");
    }
    public static GroupMicroJumpResult Select(ShipMicroJumpPlan completed,IEnumerable<GroupMicroJumpReceiver> candidates){
        var g=completed.Settings.Group??throw new EngineException("MJFG_SETTINGS","Group settings required.");ValidateSettings(g);
        if(completed.Status!="completed"||completed.Before is null||completed.After is null)throw new EngineException("MJFG_COMPLETION","Completed source jump required before selecting a simultaneous passenger snapshot.");
        var rows=candidates.OrderBy(r=>(r.Before-completed.Before).Length()).ThenBy(r=>r.EntityId,StringComparer.Ordinal).ThenBy(r=>r.EntityKind,StringComparer.Ordinal).ToArray();
        if(rows.Any(r=>r.EntityKind=="ship"&&r.EntityId==completed.SourceId||string.IsNullOrWhiteSpace(r.EntityId)||r.Moved||r.After is not null
            ||r.Capital is not null&&(g.Policy!=CapitalMicroJump.FieldPolicy||r.EntityKind!="ship"))||rows.Select(r=>(r.EntityKind,r.EntityId)).Distinct().Count()!=rows.Length)
            throw new EngineException("MJFG_SAMPLE","Unique unmodified passenger candidates required.");
        var moved=0;var capitals=0;var capitalField=g.Policy==CapitalMicroJump.FieldPolicy;var offset=completed.After-completed.Before;
        return new(rows.Select(r=>{
            WorldFactory.CheckVector(r.Before);WorldFactory.CheckVector(r.Velocity);
            var reason=(r.Before-completed.Before).Length()>g.RadiusMeters?"OUT_OF_RANGE":r.ExclusionReason;
            if(reason is null&&(r.EntityKind=="ship"?capitalField?r.Capital is null:!OrdinaryGroups.Contains(r.HullGroup??-1):r.EntityKind is not ("drone" or "fighter" or "bomb")&&!(r.EntityKind=="probe"&&CarriesScannerProbes(g.Policy))&&!(r.EntityKind=="warpProbe"&&CarriesWarpProbes(g.Policy))&&!(r.EntityKind=="stasisProbe"&&CarriesStasisProbes(g.Policy))))reason="MJFG_RECEIVER_UNSUPPORTED";
            if(reason is null&&r.EntityKind=="ship"&&(r.Capital==true?capitals>=g.AdditionalCapitalShipLimit:moved>=g.AdditionalShipLimit))reason="PASSENGER_LIMIT";
            var after=r.Before+offset;
            if(reason is null&&(Math.Abs(after.X)>1e9||Math.Abs(after.Y)>1e9||Math.Abs(after.Z)>1e9))reason="DESTINATION_OUT_OF_BOUNDS";
            if(reason is null&&r.EntityKind=="ship"){if(r.Capital==true)capitals++;else moved++;}
            return r with{Moved=reason is null,After=reason is null?after:null,ExclusionReason=reason};
        }).ToArray());
    }
    public static GroupMicroJumpResult Capture(WorldState w,ShipMicroJumpPlan completed){
        var samples=new List<GroupMicroJumpReceiver>();
        foreach(var s in w.Ships.Where(s=>s.Id!=completed.SourceId&&DroneSystem.InSpace(s))){
            var binding=w.FittingGraphs.GetValueOrDefault(s.Id);var group=binding?.Snapshot.Graph.Items.Single(i=>i.Id=="ship").GroupId;
            var capital=CapitalMicroJump.Field(completed.Settings)&&Kind(s)=="ship"?CapitalMicroJump.ReceiverCapital(w,s,w.FittingGraphs[completed.SourceId].Snapshot):null;
            var overrideMovement=capital==true;
            var reason=Kind(s)=="ship"&&binding is null?"MJFG_RECEIVER_UNSUPPORTED":
                NativeCloaking.Hidden(s)?"MJFG_CLOAKED_RECEIVER_UNVERIFIED":
                !overrideMovement&&ShipMicroJumpRuntime.Blocker(w,s.Id) is not null?"MICROJUMP_INHIBITED":
                !overrideMovement&&CycleModeActions.MicroJumpBlocker(w,s.Id) is not null?"MODE_MICROJUMP_INHIBITED":
                !overrideMovement&&w.Effects.Any(e=>e.TargetId==s.Id&&e.Status=="active"&&e.FocusedInterdiction is {EffectId:6849})?"HIC_DISRUPT_IMPLICIT_MJD_RULE_UNVERIFIED":null;
            samples.Add(new(s.Id,s.Position,s.Velocity,group,reason){EntityKind=Kind(s),Capital=capital});
        }
        // Bombs retain their launch origin and fuse; completed jump records anchor the new trajectory.
        foreach(var b in w.Bombs.Where(b=>b.Status=="inFlight"))samples.Add(new(b.Id,b.Position,b.Direction*b.Speed,null,null){EntityKind="bomb"});
        if(CarriesScannerProbes(completed.Settings.Group?.Policy))
            foreach(var p in w.ProbeEntities.Where(p=>p.Life.ReturnedAtUs is null))samples.Add(new(p.Life.Id,p.Position,Vec3.Zero,null,p.UnresolvedReason){EntityKind="probe"});
        if(CarriesWarpProbes(completed.Settings.Group?.Policy))
            foreach(var p in w.WarpProbes.Where(p=>WarpProbes.AliveAt(p,w.TimeUs,w.EventSequence+1)))samples.Add(new(p.Id,p.Position,Vec3.Zero,null,null){EntityKind="warpProbe"});
        if(CarriesStasisProbes(completed.Settings.Group?.Policy))
            foreach(var p in w.StasisProbes.Where(p=>StasisProbes.AliveAt(p,w.TimeUs,w.EventSequence+1)))samples.Add(new(p.Id,p.Position,Vec3.Zero,null,w.StasisProbeLaunchers[p.OwnerId].Policy==StasisProbes.PhysicalPolicy?null:"STASIS_PROBE_MOVEMENT_UNSUPPORTED"){EntityKind="stasisProbe"});
        return Select(completed,samples);
    }
    public static string Kind(ShipState ship)=>ship.Drone is not null?"drone":ship.Fighter is not null?"fighter":"ship";
    public static void ValidateRecipients(WorldState w,WorldState initial,ShipMicroJumpPlan j){
        ValidateHistory(j);if(j.GroupResult is null)return;
        var cursor=j.EndSequence!.Value;
        var journal=w.ModeEventJournal?.Events??throw new EngineException("CHECKPOINT_MJFG","Complete lifecycle journal required for group recipients.");
        var history=journal.Where(e=>e.Sequence<cursor).ToArray();
        bool Available(ShipState s){
            if(w.ShipDestructions.Any(d=>d.ShipId==s.Id&&d.Sequence<cursor)||w.SpatialTrips.Any(t=>t.Plan.ShipId==s.Id&&t.DepartureSequence<cursor&&(t.ResolutionSequence is null||t.ResolutionSequence>=cursor)))return false;
            if(s.Observatory is {} observatory&&(observatory.DeploymentSequence is null||observatory.DeploymentSequence>=cursor
                ||observatory.EndSequence<cursor))return false;
            var start=initial.Ships.Single(x=>x.Id==s.Id);
            var status=s.Drone is not null?history.LastOrDefault(e=>e.Drone?.DroneId==s.Id)?.Drone?.Current??start.Drone!.Status:
                s.Fighter is not null?history.LastOrDefault(e=>e.Fighter?.SquadronId==s.Id)?.Fighter?.Current??start.Fighter!.Status:null;
            return status is null or "deployed" or "returning" or "abandoned";
        }
        var expected=w.Ships.Where(s=>s.Id!=j.SourceId&&Available(s)).Select(s=>(Kind(s),s.Id))
            .Concat(w.Bombs.Where(b=>history.Any(e=>e.Kind=="BombLaunched"&&e.EntityId==b.Id)&&!history.Any(e=>e.EntityId==b.Id&&e.Kind is "BombDestroyed" or "BombDetonated")).Select(b=>("bomb",b.Id)))
            .Concat(CarriesScannerProbes(j.Settings.Group!.Policy)?w.ProbeEntities.Where(p=>p.Life.LaunchSequence<cursor&&(p.Life.ReturnSequence is null||p.Life.ReturnSequence>=cursor)).Select(p=>("probe",p.Life.Id)):[])
            .Concat(CarriesWarpProbes(j.Settings.Group.Policy)?w.WarpProbes.Where(p=>WarpProbes.AliveAt(p,j.EndedAtUs!.Value,cursor)).Select(p=>("warpProbe",p.Id)):[])
            .Concat(CarriesStasisProbes(j.Settings.Group.Policy)?w.StasisProbes.Where(p=>StasisProbes.AliveAt(p,j.EndedAtUs!.Value,cursor)).Select(p=>("stasisProbe",p.Id)):[])
            .OrderBy(x=>x.Item1,StringComparer.Ordinal).ThenBy(x=>x.Item2,StringComparer.Ordinal);
        var retained=j.GroupResult.Receivers.Select(r=>(r.EntityKind,r.EntityId)).OrderBy(x=>x.Item1,StringComparer.Ordinal).ThenBy(x=>x.Item2,StringComparer.Ordinal);
        if(!expected.SequenceEqual(retained))throw new EngineException("CHECKPOINT_MJFG","Passenger sample differs from the complete historical space roster.");
        foreach(var row in j.GroupResult.Receivers){
            if(row.EntityKind=="stasisProbe"){
                var probe=w.StasisProbes.Single(p=>p.Id==row.EntityId);
                var birth=history.SingleOrDefault(e=>e.Kind=="StasisProbeLaunched"&&e.Sequence==probe.LaunchSequence)?.StasisProbe
                    ??throw new EngineException("CHECKPOINT_MJFG","Stasis probe birth evidence missing.");
                var before=StasisProbes.PositionAt(w,birth,j.EndedAtUs!.Value,cursor);
                var probeReason=w.StasisProbeLaunchers[probe.OwnerId].Policy==StasisProbes.PhysicalPolicy?null:"STASIS_PROBE_MOVEMENT_UNSUPPORTED";
                var checkedRow=Select(j,[row with{Moved=false,After=null,ExclusionReason=probeReason}]).Receivers.Single();
                if(birth.Id!=probe.Id||birth.Position!=birth.LaunchPosition||probe.LaunchPosition!=birth.LaunchPosition||row.HullGroup is not null||row.Before!=before||row.Velocity!=Vec3.Zero||row!=checkedRow)
                    throw new EngineException("CHECKPOINT_MJFG","Stasis probe passenger differs from birth and displacement history.");continue;
            }
            if(row.EntityKind=="warpProbe"){
                var probe=w.WarpProbes.Single(p=>p.Id==row.EntityId);
                var birth=history.SingleOrDefault(e=>e.Kind=="InterdictionProbeLaunched"&&e.Sequence==probe.LaunchSequence)?.WarpProbe
                    ??throw new EngineException("CHECKPOINT_MJFG","Warp probe birth evidence missing.");
                var before=WarpProbes.PositionAt(w,birth,j.EndedAtUs!.Value,cursor);
                var checkedRow=Select(j,[row with{Moved=false,After=null,ExclusionReason=null}]).Receivers.Single();
                if(birth.Id!=probe.Id||birth.Position!=birth.LaunchPosition||probe.LaunchPosition!=birth.LaunchPosition||row.HullGroup is not null||row.Before!=before||row.Velocity!=Vec3.Zero||row!=checkedRow)
                    throw new EngineException("CHECKPOINT_MJFG","Warp probe passenger differs from birth and displacement history.");continue;
            }
            if(row.EntityKind=="probe"){
                var probe=w.ProbeEntities.Single(p=>p.Life.Id==row.EntityId);
                var birth=history.Where(e=>e.Kind=="ProbeLaunched"&&e.Sequence==probe.Life.LaunchSequence).SelectMany(e=>e.ProbeChanges??[]).SingleOrDefault(p=>p.Life.Id==row.EntityId)
                    ??throw new EngineException("CHECKPOINT_MJFG","Probe birth evidence missing.");
                var before=DiscreteDisplacements.BallisticPosition(birth.Position,Vec3.Zero,0,birth.Life.LaunchedAtUs,j.EndedAtUs!.Value,
                    DiscreteDisplacements.History(w.ShipJumps.Where(x=>x.EndSequence<cursor)),"probe",row.EntityId);
                var unresolved=history.Where(e=>e.Kind=="ProbeUnresolved").SelectMany(e=>e.ProbeChanges??[]).LastOrDefault(p=>p.Life.Id==row.EntityId)?.UnresolvedReason;
                var checkedRow=Select(j,[row with{Moved=false,After=null,ExclusionReason=unresolved}]).Receivers.Single();
                if(row.HullGroup is not null||row.Before!=before||row.Velocity!=Vec3.Zero||row!=checkedRow)throw new EngineException("CHECKPOINT_MJFG","Probe passenger position or eligibility differs from launch and displacement history.");continue;
            }
            if(row.EntityKind=="bomb"){
                var bomb=w.Bombs.Single(b=>b.Id==row.EntityId);
                var before=BombSystem.PositionAt(bomb,j.EndedAtUs!.Value,w.ShipJumps.Where(x=>x.EndSequence<cursor));
                var checkedRow=Select(j,[row with{Moved=false,After=null,ExclusionReason=null}]).Receivers.Single();
                if(row.HullGroup is not null||row.Before!=before||row.Velocity!=bomb.Direction*bomb.Speed||row!=checkedRow)throw new EngineException("CHECKPOINT_MJFG","Bomb passenger trajectory or eligibility differs.");continue;
            }
            var ship=w.Ships.SingleOrDefault(s=>s.Id==row.EntityId)??throw new EngineException("CHECKPOINT_MJFG","Unknown passenger identity.");
            var native=w.FittingGraphs.GetValueOrDefault(ship.Id);var group=native?.Snapshot.Graph.Items.Single(i=>i.Id=="ship").GroupId;
            var capital=CapitalMicroJump.Field(j.Settings)&&Kind(ship)=="ship"?CapitalMicroJump.ReceiverCapital(w,ship,w.FittingGraphs[j.SourceId].Snapshot):null;
            var overrideMovement=capital==true;
            if(row.EntityKind!=Kind(ship)||row.HullGroup!=group||row.Capital!=capital)throw new EngineException("CHECKPOINT_MJFG","Passenger class differs from its native hull.");
            bool Active(EffectState e)=>e.TargetId==ship.Id&&e.StartEventSequence<cursor&&(e.EndEventSequence is null||e.EndEventSequence>=cursor);
            var reason=Kind(ship)=="ship"&&native is null?"MJFG_RECEIVER_UNSUPPORTED":
                NativeCloaking.Hidden(NativeCloaking.Historical(w,ship,cursor))?"MJFG_CLOAKED_RECEIVER_UNVERIFIED":
                !overrideMovement&&w.Effects.Any(e=>Active(e)&&e.Scrambler is not null)?"MICROJUMP_INHIBITED":
                !overrideMovement&&CycleModeRuntime.All(w).Any(c=>c.SourceId==ship.Id&&c.ActivationSequence<cursor&&(c.EndSequence is null||c.EndSequence>=cursor)&&CycleModeActions.BlocksMicroJump(w,c))?"MODE_MICROJUMP_INHIBITED":
                !overrideMovement&&w.Effects.Any(e=>Active(e)&&e.FocusedInterdiction is {EffectId:6849})?"HIC_DISRUPT_IMPLICIT_MJD_RULE_UNVERIFIED":
                Kind(ship)=="ship"&&(CapitalMicroJump.Field(j.Settings)?capital is null:!OrdinaryGroups.Contains(group??-1))?"MJFG_RECEIVER_UNSUPPORTED":null;
            var selected=Select(j,[row with{Moved=false,After=null,ExclusionReason=reason}]).Receivers.Single();
            if(row.ExclusionReason=="PASSENGER_LIMIT"?selected.ExclusionReason is not null:row.ExclusionReason!=selected.ExclusionReason)
                throw new EngineException("CHECKPOINT_MJFG","Passenger exclusion differs from actual effect/mode history.");
        }
    }
    public static GroupMicroJumpResult? Observe(GroupMicroJumpResult? result,IReadOnlySet<string> known,IReadOnlySet<string>? bombs=null,IReadOnlySet<string>? probes=null,IReadOnlySet<string>? warpProbes=null,IReadOnlySet<string>? stasisProbes=null)=>result is null?null:
        new(result.Receivers.Where(r=>r.EntityKind switch{"bomb"=>bombs?.Contains(r.EntityId)==true,"probe"=>probes?.Contains(r.EntityId)==true,"warpProbe"=>warpProbes?.Contains(r.EntityId)==true,"stasisProbe"=>stasisProbes?.Contains(r.EntityId)==true,_=>known.Contains(r.EntityId)}).Select(Wire.Clone).ToArray()){Scope="currently_visible_receivers_only"};
    public static void ValidateHistory(ShipMicroJumpPlan j){
        if(j.Settings.Group is null||j.Status!="completed"){
            if(j.GroupResult is not null)throw new EngineException("CHECKPOINT_MJFG","Only successful group completion may retain recipients.");return;
        }
        var result=j.GroupResult;
        if(result is null||result.Scope!="complete_world_sample")throw new EngineException("CHECKPOINT_MJFG","Complete retained passenger sample required.");
        var baseRows=result.Receivers.Select(r=>r with{Moved=false,After=null,ExclusionReason=r.ExclusionReason is "PASSENGER_LIMIT" or "DESTINATION_OUT_OF_BOUNDS"?null:r.ExclusionReason}).ToArray();
        if(Wire.Hash(Select(j,baseRows))!=Wire.Hash(result))throw new EngineException("CHECKPOINT_MJFG","Passenger count, ordering, displacement or sampled eligibility differs.");
    }
}
