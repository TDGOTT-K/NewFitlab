using System.Globalization;
using System.Text.Json.Serialization;
using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeDefenderExperiment(
    [property: JsonRequired] string Policy,
    [property: JsonRequired] string SecurityClass,
    [property: JsonRequired] bool InsideForcefield);
public sealed record DefenderBombCandidate(string Id,Vec3 Position,long LaunchedAtUs);
public sealed record NativeDefenderActivation(string ShipId,string AbilityId,long ActivationSequence,long Ordinal,
    long TimeUs,long CycleEndUs,long ReactivationReadyAtUs,double CapacitorCostGJ,Vec3 LaunchPosition,
    string? BombId,Vec3? BombPosition,string? ProjectileId,AmmunitionSpend Ammunition,DefenderParameters Parameters);
public sealed record DefenderImpactResult(string ProjectileId,string BombId,double RequestedBeforeLayers,
    double AttributedAppliedHitpoints,double BombHitpointsBefore,double BombHitpointsAfter,string AttributionPolicy);

/// <summary>Fixed native inputs with an explicit visible-bomb scan and impact-before-fuse experiment.</summary>
public static class NativeDefender
{
    public const string Policy="experimental-defender-visible-native-bombs-nearest-impact-before-fuse-v1";
    public const double ScanRangeMeters=30000;
    public static bool Is(AbilityState a)=>a.Mechanism=="defender"&&a.Defender is not null;
    public static bool Required(WorldState world)=>world.FittingGraphs.Values.Any(b=>b.Defenders.Count!=0);
    public static void ValidateExperiment(NativeDefenderExperiment? experiment)
    {
        if(experiment is null||experiment.Policy!=Policy||experiment.SecurityClass!="nullsec"||experiment.InsideForcefield)
            throw new EngineException("DEFENDER_RUNTIME_POLICY","Explicit nullsec, outside-forcefield native-bomb interception experiment required.");
    }
    public static void ValidateParameters(DefenderParameters p)
    {
        if(p is null||p.Damage is null||p.DefenderTypeId!=32782||p.CycleUs is <1000 or >3_600_000_000
            ||p.ReactivationDelayUs is <0 or >3_600_000_000||p.ReloadUs is <1000 or >3_600_000_000
            ||p.FlightLifetimeUs is <1000 or >3_600_000_000||p.MagazineCapacity is <=0 or >100000
            ||new[]{p.CapacitorCostGJ,p.ProjectileHitpoints,p.SpeedMetersPerSecond,p.SignatureRadiusMeters,p.DetonationRangeMeters,
                p.Damage.Em,p.Damage.Explosive,p.Damage.Kinetic,p.Damage.Thermal}.Any(v=>!double.IsFinite(v)||v<0||v>1e9)
            ||p.ProjectileHitpoints==0||p.SpeedMetersPerSecond==0||p.SignatureRadiusMeters==0||p.VolleyDamageHP is <=0 or >1e9
            ||p.DetonationRangeMeters!=0)
            throw new EngineException("DEFENDER_PARAMETERS","Bounded source-qualified Defender payload, clocks and zero contact detonation range required.");
    }
    public static void Validate(NativeMotionBinding binding,ShipState ship)
    {
        var modules=binding.Snapshot.Graph.Items.Where(i=>i.Online&&i.TypeId==44102).ToArray();
        var abilities=ship.Abilities.Where(a=>a.Mechanism=="defender"||a.Defender is not null).ToArray();
        if(binding.Defenders is null||binding.Defenders.Values.Any(v=>v is null)
            ||!modules.Select(i=>i.Id[7..]).Order(StringComparer.Ordinal).SequenceEqual(binding.Defenders.Keys.Order(StringComparer.Ordinal))
            ||!binding.Defenders.Keys.Order(StringComparer.Ordinal).SequenceEqual(abilities.Select(a=>a.Id).Order(StringComparer.Ordinal))
            ||abilities.Length==0&&binding.DefenderExperiment is not null)
            throw new EngineException("DEFENDER_NATIVE_BINDING","Exact native launcher, receipt and ability enrollment required.");
        if(abilities.Length!=0)ValidateExperiment(binding.DefenderExperiment);
        foreach(var a in abilities){
            var input=binding.Defenders[a.Id];var p=EveDefenderInputs.Read(binding.Snapshot.Graph,a.Id);
            ValidateParameters(p);
            var traces=EveDefenderInputs.Evaluate(a.Id,new DogmaEvaluator(binding.Snapshot.Graph));
            if(input.RuleVersion!=EveDefenderInputs.RuleVersion||input.Source!=binding.Snapshot.Source||input.FitHash!=binding.Snapshot.FitHash
                ||input.Request is null||Wire.Hash(input.Request)!=input.FitHash||input.ModuleId!=a.Id||input.ModuleTypeId!=44102||input.ChargeTypeId!=32782
                ||Wire.Hash(input.Inputs)!=Wire.Hash(traces)||input.Parameters!=p||a.Defender!=p||a.Mechanism!="defender"
                ||a.Damage!=p.VolleyDamageHP||a.DamageProfile!=p.Damage.Normalize()||a.MissileApplication is not null
                ||a.CycleUs!=p.CycleUs||a.CapacitorCost!=p.CapacitorCostGJ||a.Range!=ScanRangeMeters
                ||a.MissileHp!=p.ProjectileHitpoints||a.MissileSpeed!=p.SpeedMetersPerSecond||a.MissileSignatureRadiusMeters!=p.SignatureRadiusMeters
                ||a.FlightLifetimeUs!=p.FlightLifetimeUs||a.AmmoPerActivation!=1||a.Effects.Count!=0||a.Bomb is not null
                ||a.ReloadSettings is not {} reload||reload.Capacity!=p.MagazineCapacity||reload.DurationUs!=p.ReloadUs||reload.CargoKey!=EveAmmoCargo.PoolKey(32782)
                ||binding.ActivationCosts.GetValueOrDefault(a.Id)!=new NativeActivationCost(101,6)
                ||binding.ChargeVariants.ContainsKey(a.Id)||binding.ScriptVariants.ContainsKey(a.Id)||binding.WeaponHeat?.Variants.ContainsKey(a.Id)==true)
                throw new EngineException("DEFENDER_NATIVE_BINDING","Defender ability differs from the retained native input and shared magazine source.");
        }
    }
    public static void Evaluate(NativeMotionBinding binding,DogmaEvaluator evaluator)
    {
        foreach(var id in binding.Defenders.Keys)EveDefenderInputs.Evaluate(id,evaluator);
    }
    public static DefenderParameters Read(string id,IReadOnlyDictionary<string,DogmaTrace> traces,DefenderParameters baseline)
    {
        double M(int n)=>traces["module."+id+"/"+n].Value;
        double C(int n)=>traces["charge."+id+"/"+n].Value;
        long Us(double ms)=>checked((long)Math.Round(ms*1000));
        var p=baseline with{CycleUs=Us(M(51)),ReactivationDelayUs=Us(M(669)),CapacitorCostGJ=M(6),
            Damage=new(C(114),C(116),C(117),C(118)),SpeedMetersPerSecond=C(37),FlightLifetimeUs=Us(C(281))};
        ValidateParameters(p);return p;
    }
    public static string? ActivationFailure(WorldState world,ShipState ship,AbilityState a)
    {
        if(!Is(a))return null;
        if(world.TimeUs<a.ReactivationReadyAtUs)return "DEFENDER_REACTIVATING";
        return world.DefenderActivations.Count>=50000?"DEFENDER_HISTORY_BUDGET":null;
    }
    static bool Eligible(WorldState world,BombState bomb)
    {
        var source=world.Ships.SingleOrDefault(s=>s.Id==bomb.SourceId);
        return bomb.Status=="inFlight"&&bomb.Body is not null&&source is {Drone:null,Fighter:null,Observatory:null}
            &&world.FittingGraphs.TryGetValue(bomb.SourceId,out var binding)&&NativeBomb.Manages(binding,bomb.AbilityId);
    }
    public static IReadOnlyList<DefenderBombCandidate> Candidates(WorldState world)=>world.Bombs
        .Where(b=>Eligible(world,b)&&b.LaunchedAtUs<world.TimeUs).Select(b=>new DefenderBombCandidate(b.Id,b.Position,b.LaunchedAtUs)).ToArray();
    public static DefenderBombCandidate? Select(WorldState world,ShipState ship,IReadOnlyList<DefenderBombCandidate> candidates)=>candidates
        .Where(b=>(b.Position-ship.Position).Length()<=ScanRangeMeters&&SensorSystem.Detects(world,ship.Team,b.Position))
        .OrderBy(b=>(b.Position-ship.Position).Length()).ThenBy(b=>b.Id,StringComparer.Ordinal).FirstOrDefault();
    public static (NativeDefenderActivation Scan,MissileState? Projectile) Capture(WorldState world,ShipState ship,AbilityState a,
        AbilityCapabilities stats,long sequence,DefenderBombCandidate? target,AmmunitionSpend ammunition)
    {
        var p=stats.Defender!;ValidateParameters(p);
        var reactivation=checked(a.ReadyAtUs+p.ReactivationDelayUs);
        var projectile=target is null?null:new MissileState{Id="defender-"+sequence,SourceId=ship.Id,AbilityId=a.Id,TargetId=target.Id,
            TargetKind="bomb",Defender=p,ActivationId=sequence.ToString(CultureInfo.InvariantCulture),Position=ship.Position,
            LaunchedAtUs=world.TimeUs,LaunchCycleUs=stats.CycleUs,LaunchChargeKey=a.ReloadSettings!.CargoKey,LaunchPosition=ship.Position,
            Speed=p.SpeedMetersPerSecond,Damage=p.VolleyDamageHP,DamageProfile=p.Damage.Normalize(),Hitpoints=p.ProjectileHitpoints,
            SignatureRadiusMeters=p.SignatureRadiusMeters,ExpiresAtUs=checked(world.TimeUs+p.FlightLifetimeUs)};
        var scan=new NativeDefenderActivation(ship.Id,a.Id,sequence,a.Activations,world.TimeUs,a.ReadyAtUs,reactivation,
            stats.CapacitorCost,ship.Position,target?.Id,target?.Position,projectile?.Id,ammunition,p);
        a.ReactivationReadyAtUs=reactivation;a.Active=false;a.TargetId=null;
        if(projectile is not null)a.DefenderLaunches++;
        world.DefenderActivations.Add(scan);return(scan,projectile);
    }
    static void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok)
    {
        if(!ok)throw new EngineException("CHECKPOINT_DEFENDER","Invalid typed Defender scan, launch, payment or cooldown history.");
    }
    public static void ValidateShape(WorldState world)
    {
        Need(world.DefenderActivations is not null&&world.DefenderActivations.Count<=50000
            &&world.DefenderActivations.All(c=>c is not null&&c.Parameters is not null&&c.Parameters.Damage is not null&&c.Ammunition is not null&&c.LaunchPosition is not null));
        foreach(var c in world.DefenderActivations)ValidateParameters(c.Parameters);
        Need(world.Missiles is not null&&world.Missiles.All(m=>m is not null));
        foreach(var m in world.Missiles.Where(m=>m.Defender is not null||m.TargetKind=="bomb")){
            Need(m.Defender is not null&&m.Defender.Damage is not null&&m.LaunchEffectIds is not null
                &&m.LaunchRangeSamples is not null&&m.Position is not null&&m.LaunchPosition is not null);
            ValidateParameters(m.Defender);
        }
    }
    public static void ValidateHistory(WorldState world)
    {
        ValidateShape(world);Need(world.DefenderActivations.Select(c=>c.ActivationSequence).Distinct().Count()==world.DefenderActivations.Count);
        var remaining=world.DefenderActivations.ToList();
        foreach(var ship in world.Ships)foreach(var a in ship.Abilities){
            if(!Is(a)){Need(a.DefenderLaunches==0);continue;}
            var initial=world.FittingGraphs[ship.Id].Defenders[a.Id].Parameters;
            long ordinal=0,cycleEnd=0,reactivation=0,previous=0,launches=0;
            foreach(var c in world.DefenderActivations.Where(c=>c.ShipId==ship.Id&&c.AbilityId==a.Id)){
                remaining.Remove(c);ValidateParameters(c.Parameters);WorldFactory.CheckVector(c.LaunchPosition);
                Need(c.Ordinal==++ordinal&&c.ActivationSequence>previous&&c.ActivationSequence<=world.EventSequence
                    &&c.TimeUs>=reactivation&&c.TimeUs<=world.TimeUs&&c.CycleEndUs==c.TimeUs+c.Parameters.CycleUs
                    &&c.ReactivationReadyAtUs==c.CycleEndUs+c.Parameters.ReactivationDelayUs&&c.Parameters.DefenderTypeId==initial.DefenderTypeId
                    &&c.CapacitorCostGJ==c.Parameters.CapacitorCostGJ&&c.Ammunition.RuleVersion==AmmunitionSystem.RuleVersion
                    &&c.Ammunition.Before>=1&&c.Ammunition.Before<=initial.MagazineCapacity&&c.Ammunition.After==c.Ammunition.Before-c.Ammunition.Consumed
                    &&world.ScriptExecutionOrigins.TryGetValue(c.ActivationSequence,out var origin)&&origin.EntityId==ship.Id&&origin.AbilityId==a.Id&&origin.TimeUs==c.TimeUs);
                if(c.BombId is null)Need(c.BombPosition is null&&c.ProjectileId is null&&c.Ammunition.Consumed==0&&c.Ammunition.Cargo is null);
                else{
                    launches++;var bomb=world.Bombs.SingleOrDefault(b=>b.Id==c.BombId);var missile=world.Missiles.SingleOrDefault(m=>m.Id==c.ProjectileId);
                    Need(bomb is not null&&bomb.Body is not null&&bomb.LaunchedAtUs<c.TimeUs&&bomb.DetonateAtUs>=c.TimeUs
                        &&c.BombPosition is not null&&(c.BombPosition-c.LaunchPosition).Length()<=ScanRangeMeters&&missile is not null
                        &&missile.Id=="defender-"+c.ActivationSequence&&missile.TargetKind=="bomb"&&missile.Defender==c.Parameters
                        &&missile.SourceId==ship.Id&&missile.AbilityId==a.Id&&missile.TargetId==c.BombId&&missile.LaunchedAtUs==c.TimeUs
                        &&missile.ActivationId==c.ActivationSequence.ToString(CultureInfo.InvariantCulture)&&missile.LaunchPosition==c.LaunchPosition
                        &&c.Ammunition.Consumed==1&&c.Ammunition.Cargo is {} spend&&spend.Key==EveAmmoCargo.PoolKey(32782)&&spend.AfterConsumed==launches&&spend.BeforeConsumed==launches-1);
                }
                cycleEnd=c.CycleEndUs;reactivation=c.ReactivationReadyAtUs;previous=c.ActivationSequence;
            }
            Need(a.Activations==ordinal&&a.DefenderLaunches==launches&&a.ReadyAtUs==cycleEnd&&a.ReactivationReadyAtUs==reactivation
                &&a.TargetId is null&&world.Missiles.Count(m=>m.SourceId==ship.Id&&m.AbilityId==a.Id&&m.Defender is not null)==launches);
        }
        Need(remaining.Count==0);
    }
    public static void ValidateProjectile(WorldState world,MissileState missile,AbilityState original)
    {
        var c=world.DefenderActivations.SingleOrDefault(c=>c.ProjectileId==missile.Id);
        Need(c is not null&&Is(original)&&missile.TargetKind=="bomb"&&missile.Defender==c.Parameters&&missile.Breacher is null
            &&missile.EmitterId is null&&missile.Application is null&&missile.LaunchEffectIds is {Count:0}&&missile.LaunchRangeSamples is {Count:0}
            &&missile.LaunchSpoolCycles==0&&missile.LaunchCycleUs==c.Parameters.CycleUs&&missile.LaunchChargeKey==EveAmmoCargo.PoolKey(32782)
            &&missile.Damage==c.Parameters.VolleyDamageHP&&missile.DamageProfile==c.Parameters.Damage.Normalize()
            &&missile.Speed==c.Parameters.SpeedMetersPerSecond&&missile.SignatureRadiusMeters==c.Parameters.SignatureRadiusMeters
            &&missile.ExpiresAtUs==missile.LaunchedAtUs+c.Parameters.FlightLifetimeUs
            &&double.IsFinite(missile.Hitpoints)&&missile.Hitpoints>=0&&missile.Hitpoints<=c.Parameters.ProjectileHitpoints
            &&missile.Status is "inFlight" or "destroyed" or "expired" or "impacted" or "targetLost"
            &&world.Bombs.Any(b=>b.Id==missile.TargetId)
            &&(missile.Status=="inFlight"?missile.Hitpoints>0&&missile.ExpiresAtUs>world.TimeUs&&!missile.ReadyToImpact:true));
        WorldFactory.CheckVector(missile.Position);WorldFactory.CheckVector(missile.LaunchPosition!);
    }
}
