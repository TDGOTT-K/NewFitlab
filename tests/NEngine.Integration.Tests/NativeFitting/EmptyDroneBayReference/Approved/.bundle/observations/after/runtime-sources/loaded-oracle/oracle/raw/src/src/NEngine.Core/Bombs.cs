namespace NEngine.Core;

public sealed record BombBody(LayeredDefense Defense,double SignatureRadiusMeters,double ExplosionRadiusMeters)
{ public double? NeutralizationGj { get; init; } public SensorStrengths? LockbreakerStrengths { get; init; } }
public sealed record BombDefinition(string SpeedRef,string FuseRef,string HitpointsRef,DamageVector Resonances,Vec3 Direction)
{ public BombBody? Body { get; init; } }
public sealed record BombSettings(double Speed,long FuseUs,double Hitpoints,DamageVector Resonances,Vec3 InitialDirection)
{ public BombBody? Body { get; init; } }
public sealed record BombProjection(double SpeedMetersPerSecond,double FuseSeconds,double BlastRadiusMeters,Vec3 Direction)
{
    public Vec3? AimPoint { get; init; }
    public double NominalPathMeters=>AttributeEvaluator.Finite(SpeedMetersPerSecond*FuseSeconds);
    public string DirectionScope { get; init; }="configured_direction";
    public double? ExplosionRadiusMeters { get; init; }
    public double? NeutralizationGj { get; init; }
    public SensorStrengths? LockbreakerStrengths { get; init; }
}
public sealed record BombState
{
    public Vec3? AimPoint { get; init; }
    public string? EmitterId { get; init; }
    public BombBody? Body { get; init; }
    public LayeredDefense? Defense { get; set; }
    public long? LockbreakDetonationSequence { get; set; }
    public List<string> LockbreakTargetIds { get; set; } = [];
    public long? EnergyDetonationSequence { get; set; }
    public List<string> EnergyTargetIds { get; set; } = [];
    public required string Id { get; init; }
    public required string SourceId { get; init; }
    public required string AbilityId { get; init; }
    public required string CauseId { get; init; }
    public string? ActivationModeId { get; init; }
    public long LaunchedAtUs { get; init; }
    public long DetonateAtUs { get; init; }
    public required Vec3 LaunchPosition { get; init; }
    public required Vec3 Direction { get; init; }
    public required Vec3 Position { get; set; }
    public double Speed { get; init; }
    public double Hitpoints { get; set; }
    public required DamageVector Resonances { get; init; }
    public double Damage { get; init; }
    public required Dogma.DamageProfile Profile { get; init; }
    public double Radius { get; init; }
    public string Status { get; set; } = "inFlight";
    public long? EndedAtUs { get; set; }
}
public sealed record BombDamageResult(string BombId,double Before,double After,DamageVector Incoming,double AfterResistances,double Applied,
    IReadOnlyList<DamageRequest> Contributions)
{ public LayeredDamageResult? Layered { get; init; } }

public static class BombSystem
{
    public const string RuleVersion="fixed-direction-bomb-v7";
    public static Vec3 PointDirection(Vec3 source,Vec3 point){
        WorldFactory.CheckVector(source);WorldFactory.CheckVector(point);
        var displacement=point-source;var length=displacement.Length();
        if(length==0)throw new EngineException("BOMB_AIM_AT_SOURCE","Aim point must differ from the launch position.");
        // Each coordinate is bounded; their difference may legitimately span twice that bound.
        return displacement*(1/length);
    }
    public static Vec3 LaunchDirection(ShipState ship,AbilityState ability)=>ability.BombAimPoint is {} point?PointDirection(ship.Position,point):ability.BombDirection!;
    public static Vec3 Direction(Vec3 direction)
    {
        WorldFactory.CheckVector(direction);var length=direction.Length();
        if(length==0)throw new EngineException("BOMB_DIRECTION","Nonzero direction required.");
        return direction*(1/length);
    }
    public static void Validate(BombSettings p)
    {
        if(!double.IsFinite(p.Speed)||p.Speed<=0||p.Speed>1e9||p.FuseUs<1000||p.FuseUs>3600_000_000||!double.IsFinite(p.Hitpoints)||p.Hitpoints<=0||p.Hitpoints>1e9)
            throw new EngineException("BOMB_PARAMETERS","Positive bounded speed/HP and 1ms..1h fuse required.");
        p.Resonances.Validate();_ = Direction(p.InitialDirection);
        if(p.Body is {} body){LayeredDamage.Validate(body.Defense);
            if(body.Defense.Destroyed||body.Defense.TotalHitpoints!=p.Hitpoints||body.Defense.Layers.Any(l=>l.Hitpoints!=l.Capacity)||p.Resonances!=new DamageVector(1,1,1,1))throw new EngineException("BOMB_BODY","Full layered body and neutral legacy resonance required.");
            _=BombApplication.Apply(1,body.SignatureRadiusMeters,body.ExplosionRadiusMeters);
            if(body.LockbreakerStrengths is {} strengths){EcmSystem.Validate(new EcmSettings(strengths,0));if(body.NeutralizationGj is not null)throw new EngineException("BOMB_BODY","Distinct utility payload required.");}
            if(body.NeutralizationGj is double amount&&(!double.IsFinite(amount)||amount<=0||amount>1e9))throw new EngineException("BOMB_BODY","Positive bounded detached neutralization required.");
        }
    }
    public static BombState Launch(ActivationContext c)=>new() {
        Id="bomb-"+c.ActivationId+(c.EmitterId is null?"":"-"+c.EmitterId),EmitterId=c.EmitterId,SourceId=c.Source.Id,AbilityId=c.Ability.Id,CauseId=c.ActivationId,ActivationModeId=c.Source.CurrentModeId,
        LaunchedAtUs=c.TimeUs,DetonateAtUs=checked(c.TimeUs+c.Ability.Bomb!.FuseUs),LaunchPosition=c.Source.Position,Position=c.Source.Position,
        AimPoint=c.Ability.BombAimPoint,Direction=LaunchDirection(c.Source,c.Ability),Speed=c.Ability.Bomb.Speed,Hitpoints=c.Ability.Bomb.Hitpoints,Resonances=c.Ability.Bomb.Resonances,
        Damage=c.Ability.Damage,Profile=c.Ability.DamageProfile!,Radius=c.Ability.Range,
        Body=c.Ability.Bomb.Body is null?null:Wire.Clone(c.Ability.Bomb.Body),Defense=c.Ability.Bomb.Body is null?null:Wire.Clone(c.Ability.Bomb.Body.Defense)
    };
    public static Vec3 PositionAt(BombState bomb,long timeUs,IEnumerable<ShipMicroJumpPlan>? jumps=null){
        return DiscreteDisplacements.BallisticPosition(bomb.LaunchPosition,bomb.Direction,bomb.Speed,bomb.LaunchedAtUs,timeUs,
            DiscreteDisplacements.History(jumps??[]),"bomb",bomb.Id);
    }
    public static List<BombDamageResult> Damage(WorldState world,IReadOnlyDictionary<string,List<DamageRequest>> requests)
    {
        var outcomes=new List<BombDamageResult>();
        foreach(var b in world.Bombs.Where(b=>b.Status=="inFlight").OrderBy(b=>b.Id,StringComparer.Ordinal))
        {
            if(!requests.TryGetValue(b.Id,out var hits))continue;
            var incoming=DamageVector.Zero;
            foreach(var hit in hits)incoming+=DamageVector.From(hit.Amount,hit.Profile??throw new EngineException("BOMB_TYPED_DAMAGE","AOE against a bomb requires explicit damage types."));
            var layered=b.Defense is null?null:LayeredDamage.Apply(b.Defense,incoming);
            var adjusted=layered?.AppliedHitpoints??incoming.Multiply(b.Resonances).Total;var before=b.Hitpoints;var applied=Math.Min(before,adjusted);
            if(layered is null)b.Hitpoints-=applied;else{b.Defense=layered.Defense;b.Hitpoints=layered.Defense.TotalHitpoints;}
            if(b.Hitpoints==0){b.Status="destroyed";b.EndedAtUs=world.TimeUs;}
            outcomes.Add(new(b.Id,before,b.Hitpoints,incoming,adjusted,applied,hits.ToArray()){Layered=layered});
        }
        return outcomes;
    }
    public static void Validate(WorldState world,WorldState initial)
    {
        if(world.Bombs.Count>50000||world.Bombs.Select(b=>b.Id).Distinct().Count()!=world.Bombs.Count)throw new EngineException("CHECKPOINT_BOMB","Invalid bomb identities or budget.");
        foreach(var b in world.Bombs)
        {
            var source=initial.Ships.FirstOrDefault(s=>s.Id==b.SourceId);var a=source?.Abilities.FirstOrDefault(a=>a.Id==b.AbilityId);
            if(a?.Bomb is null||b.Id!="bomb-"+b.CauseId+(b.EmitterId is null?"":"-"+b.EmitterId)||(source?.Fighter is null)!=(b.EmitterId is null)||!long.TryParse(b.CauseId,out var cause)||cause<=0||cause>world.EventSequence
                ||b.LaunchedAtUs<0||b.LaunchedAtUs>world.TimeUs||b.DetonateAtUs!=b.LaunchedAtUs+a.Bomb.FuseUs||b.Speed!=a.Bomb.Speed
                ||b.Resonances!=a.Bomb.Resonances||b.Profile!=a.DamageProfile||!double.IsFinite(b.Hitpoints)||b.Hitpoints<0||b.Hitpoints>a.Bomb.Hitpoints
                ||b.Status is not ("inFlight" or "detonated" or "destroyed")
                ||b.Status=="inFlight"&&(b.EndedAtUs is not null||b.DetonateAtUs<=world.TimeUs||b.Hitpoints==0)
                ||b.Status!="inFlight"&&(b.EndedAtUs is null||b.EndedAtUs<b.LaunchedAtUs||b.EndedAtUs>world.TimeUs)
                ||b.Status=="detonated"&&(b.EndedAtUs!=b.DetonateAtUs||b.Hitpoints==0)
                ||b.Status=="destroyed"&&(b.Hitpoints!=0||b.EndedAtUs>b.DetonateAtUs))
                throw new EngineException("CHECKPOINT_BOMB","Invalid bomb lifecycle or immutable payload.");
            WorldFactory.CheckVector(b.LaunchPosition);WorldFactory.CheckVector(b.Direction);WorldFactory.CheckVector(b.Position);
            if(b.AimPoint is {} aim){
                WorldFactory.CheckVector(aim);
                if(source!.Fighter is null||aim==b.LaunchPosition||b.Direction!=PointDirection(b.LaunchPosition,aim))
                    throw new EngineException("CHECKPOINT_BOMB","Point-aimed bomb must retain its launch-position direction snapshot.");
            }
            if(Wire.Hash(b.Body)!=Wire.Hash(a.Bomb.Body)||(b.Body is null)!=(b.Defense is null))throw new EngineException("CHECKPOINT_BOMB","Bomb layered source differs.");
            if(b.Defense is {} defense){LayeredDamage.Validate(defense);
                if(defense.TotalHitpoints!=b.Hitpoints||Wire.Hash(defense with{Layers=defense.Layers.Select(l=>l with{Hitpoints=l.Capacity}).ToList()})!=Wire.Hash(b.Body!.Defense))throw new EngineException("CHECKPOINT_BOMB","Bomb layers differ from source or total HP.");
            }
            if(Math.Abs(b.Direction.Length()-1)>1e-12||b.Position!=PositionAt(b,b.EndedAtUs??world.TimeUs,world.ShipJumps))throw new EngineException("CHECKPOINT_BOMB","Bomb trajectory differs from its launch snapshot.");
            if(source!.Modes.Count==0?b.ActivationModeId is not null:!source.Modes.Any(m=>m.Id==b.ActivationModeId))throw new EngineException("CHECKPOINT_BOMB","Unknown launch mode.");
            var sampled=initial with{Ships=initial.Ships.Select(s=>s.Id==source.Id?s with{CurrentModeId=b.ActivationModeId}:s).ToList()};
            var stats=EffectSystem.Query(sampled,source.Id,false).Abilities[a.Id];
            if(b.Damage!=(source.Fighter is null?stats.Damage:a.Damage)||b.Radius!=stats.Range)throw new EngineException("CHECKPOINT_BOMB","Bomb damage or radius differs from launch mode.");
        }
    }
}
