using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record NativeBombRegistry(string Policy,Dictionary<string,EveBombLauncherProjection> Sources);
public sealed record NativeBombLaunch(string ShipId,string AbilityId,long Sequence,long Ordinal,long TimeUs,long CycleEndUs,long ReactivationUs,Vec3 Position,Vec3 Direction,Vec3 Velocity);
public static class NativeBomb
{
    public const string Policy="native-damage-bomb-point-nullsec-velocity-heading-cycle-end-v1";
    public const string VoidPolicy="native-void-bomb-point-full-neutralization-cycle-end-v1";
    public const string LockbreakerPolicy="native-lockbreaker-bomb-point-sampled-burst-cycle-end-v1";
    public const string MixedUtilityPolicy="native-bomb-point-void-and-lockbreaker-cycle-end-v1";
    public static string RequiredPolicy(IEnumerable<EveBombLauncherProjection> sources)=>sources.Any(p=>p.Payload.Kind=="lockbreaker")?sources.Any(p=>p.Payload.Kind=="energy")?MixedUtilityPolicy:LockbreakerPolicy:sources.Any(p=>p.Payload.Kind=="energy")?VoidPolicy:Policy;
    public static bool Manages(NativeMotionBinding b,string id)=>b.Bombs?.Sources.ContainsKey(id)==true;
    public static EveBombLauncherProjection? Source(WorldState w,ShipState s,AbilityState a)=>w.FittingGraphs.GetValueOrDefault(s.Id)?.Bombs?.Sources.GetValueOrDefault(a.Id);
    public static BombBody Body(EveBombPayload p)=>new(Wire.Clone(p.Defense),p.SignatureRadiusMeters,p.ExplosionRadiusMeters){NeutralizationGj=p.NeutralizerAmountGj,LockbreakerStrengths=p.LockbreakerStrengths};
    public static void ValidateLive(NativeMotionBinding binding,DogmaEvaluator evaluator,ShipState? ship=null){
        if(binding.Bombs is not {} registry)return;
        foreach(var (id,p) in registry.Sources){
            if(ship is not null&&ModuleThermal.IsBurned(ship,id))continue;
            var m=binding.Snapshot.Graph.Items.Single(i=>i.Id=="module."+id);var c=binding.Snapshot.Graph.Items.Single(i=>i.Id=="charge."+id);
            var actual=EveBombInputs.Project(evaluator,m,c,new(){Id=id,TypeId=m.TypeId,ChargeTypeId=c.TypeId},p.Payload.TypeRadiusMeters,p.Payload.TypeSource);
            if(Wire.Hash(actual)!=Wire.Hash(p))throw new EngineException("NATIVE_BOMB_TRANSITION","Bomb source changes require a registered launch snapshot transition.");
        }
    }
    public static void Validate(NativeMotionBinding b,ShipState s){
        foreach(var a in s.Abilities){var item=b.Snapshot.Graph.Items.FirstOrDefault(i=>i.Id=="module."+a.Id);
            if((item?.GroupId==862)!=Manages(b,a.Id)||a.Bomb?.Body is not null&&!Manages(b,a.Id))throw new EngineException("NATIVE_BOMB_BINDING","Native bomb cannot be relabelled as an ordinary missile or omit its registry.");}
        if(b.Bombs is not {} registry)return;
        if(registry.Policy!=RequiredPolicy(registry.Sources.Values)||registry.Sources.Count is <1 or >32)throw new EngineException("NATIVE_BOMB_POLICY","Explicit native damage bomb experiment required.");
        foreach(var (id,p) in registry.Sources){
            var a=s.Abilities.SingleOrDefault(a=>a.Id==id);var m=b.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="module."+id);
            if(a is null||m?.GroupId!=862||p.InstanceId!=id||(p.Payload.Kind!="damage"&&!(p.Payload.Kind=="energy"&&p.Payload.TypeId==27924)&&!(p.Payload.Kind=="lockbreaker"&&p.Payload.TypeId==27922))
                ||a.Mechanism!="bomb"||a.Bomb is null||a.Effects.Count!=0||a.AmmoPerActivation!=1||a.ReloadSettings is null||b.ActivationCosts.GetValueOrDefault(id)!=new NativeActivationCost(101,6))
                throw new EngineException("NATIVE_BOMB_BINDING","Complete admitted bomb source, ammunition and activation binding required.");
            var pbody=p.Payload;var profile=new DamageProfile(pbody.Components.Em,pbody.Components.Explosive,pbody.Components.Kinetic,pbody.Components.Thermal).Normalize();
            if(a.Damage!=pbody.VolleyDamage||a.CycleUs!=checked((long)Math.Round(p.CycleSeconds*1e6))||a.CapacitorCost!=p.CapacitorPerActivation||a.Range!=pbody.BlastRadiusMeters||a.DamageProfile!=profile
                ||a.Bomb.Speed!=pbody.SpeedMetersPerSecond||a.Bomb.FuseUs!=checked((long)Math.Round(pbody.FlightSeconds*1e6))||a.Bomb.Hitpoints!=pbody.Defense.TotalHitpoints||Wire.Hash(a.Bomb.Body)!=Wire.Hash(Body(pbody))
                ||a.ReloadSettings.Capacity!=p.MagazineCharges||a.ReloadSettings.DurationUs!=checked((long)Math.Round(p.ReloadSeconds*1e6)))
                throw new EngineException("NATIVE_BOMB_BINDING","Flattened bomb parameters differ from retained source.");
        }
        ValidateLive(b,new DogmaEvaluator(b.Snapshot.Graph));
    }
    public static string? Failure(WorldState w,ShipState s,AbilityState a){
        if(Source(w,s,a) is not {} p)return null;
        if(w.TimeUs<a.ReactivationReadyAtUs)return "BOMB_REACTIVATING";
        return s.Velocity.Length()<p.MinimumLaunchSpeedMetersPerSecond?"BOMB_MINIMUM_SPEED":null;
    }
    public static void Fired(WorldState w,ShipState s,AbilityState a,long sequence){
        if(Source(w,s,a) is not {} p)return;
        if(w.NativeBombLaunches.Count>=50000)throw new EngineException("NATIVE_BOMB_BUDGET","Bomb launch history budget reached.");
        a.ReactivationReadyAtUs=checked(a.ReadyAtUs+(long)Math.Round(p.ReactivationDelaySeconds*1e6));a.Active=false;a.BombDirection=BombSystem.Direction(s.Velocity);
        w.NativeBombLaunches.Add(new(s.Id,a.Id,sequence,a.Activations,w.TimeUs,a.ReadyAtUs,a.ReactivationReadyAtUs,s.Position,a.BombDirection,s.Velocity));
    }
    public static void ValidateHistory(WorldState w){
        if(w.NativeBombLaunches is null||w.NativeBombLaunches.Count>50000||w.NativeBombLaunches.Any(e=>e is null)||w.NativeBombLaunches.Select(e=>e.Sequence).Distinct().Count()!=w.NativeBombLaunches.Count)
            throw new EngineException("CHECKPOINT_NATIVE_BOMB","Invalid native bomb launch history.");
        var remaining=w.NativeBombLaunches.ToList();
        foreach(var s in w.Ships)foreach(var a in s.Abilities){
            if(Source(w,s,a) is not {} p){if(a.ReactivationReadyAtUs!=0&&a.ShipJump is null&&!NativeDefender.Is(a))throw new EngineException("CHECKPOINT_NATIVE_BOMB","Unbound bomb cooldown.");continue;}
            long ordinal=0,ready=0,cycle=0,sequence=0;Vec3? direction=null;
            foreach(var e in w.NativeBombLaunches.Where(e=>e.ShipId==s.Id&&e.AbilityId==a.Id)){
                remaining.Remove(e);var bomb=w.Bombs.SingleOrDefault(b=>b.Id=="bomb-"+e.Sequence);
                if(e.Velocity is null||e.Velocity.Length()<p.MinimumLaunchSpeedMetersPerSecond||e.Direction!=BombSystem.Direction(e.Velocity)||e.Sequence<=sequence||e.Sequence>w.EventSequence||e.Ordinal!=++ordinal||e.TimeUs<ready||e.TimeUs>w.TimeUs||e.CycleEndUs!=e.TimeUs+a.CycleUs
                    ||e.ReactivationUs!=e.CycleEndUs+checked((long)Math.Round(p.ReactivationDelaySeconds*1e6))||bomb is null||bomb.SourceId!=s.Id||bomb.AbilityId!=a.Id||bomb.LaunchedAtUs!=e.TimeUs||bomb.LaunchPosition!=e.Position||bomb.Direction!=e.Direction)
                    throw new EngineException("CHECKPOINT_NATIVE_BOMB","Native launch, paid cycle or reactivation differs from its bomb.");
                ready=e.ReactivationUs;cycle=e.CycleEndUs;sequence=e.Sequence;direction=e.Direction;
            }
            var waitingForLoad=a.ReloadSettings?.Automatic==true&&a.Reload.DueAtUs is not null&&!AmmunitionSystem.HasEnough(a)&&w.TimeUs>=ready;
            if(a.Activations!=ordinal||a.ReadyAtUs!=cycle||a.ReactivationReadyAtUs!=ready||a.Active&&!waitingForLoad||direction is not null&&a.BombDirection!=direction)
                throw new EngineException("CHECKPOINT_NATIVE_BOMB","Native bomb cooldown, forward direction or activation count differs from history.");
        }
        if(remaining.Count!=0)throw new EngineException("CHECKPOINT_NATIVE_BOMB","History references a non-native bomb.");
    }
}
