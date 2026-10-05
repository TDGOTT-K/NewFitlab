namespace NEngine.Core;

public sealed record WeaponMetrics(double BaseDamage, double ModeDamage, double CycleSeconds, double? ColdDps,
    double NextShotDamage, double? NextShotDps, double? MaximumDps, long RampSteps, double RampTimeSeconds,
    string? SpoolTargetId, string Scope = "nominal_before_target_application")
{
    public CrystalStatus? Crystal { get; init; }
    public string? UnavailableDpsReason { get; init; }
    public long ReactivationReadyAtUs { get; init; }
    public DamageVector? ColdDpsComponents { get; init; }
    public DamageVector? NextShotDpsComponents { get; init; }
    public DamageVector? MaximumDpsComponents { get; init; }
    public TurretProjection? Turret { get; init; }
    public FighterWeaponProjection? FighterPrimary { get; init; }
    public MissileApplicationSettings? MissileApplication { get; init; }
    public MissileFlightProjection? MissileFlight { get; init; }
    public BombProjection? Bomb { get; init; }
    public VortonSettings? Vorton { get; init; }
    public ReloadProjection? Reload { get; init; }
    public int AmmoPerActivation { get; init; }
    public int? ActivationsBeforeReload { get; init; }
}
public sealed record RepairMetrics(string Id,string Layer,string Targeting,string Timing,double Amount,double CycleSeconds,double NominalHpPerSecond,
    string Scope="current_capability_before_missing_hp_and_completion_constraints")
{
    public string AmountSampling { get; init; } = "activation";
    public RemoteRepairRange? RemoteRange { get; init; }
}
public sealed record EnergyMetrics(string Id,string Operation,string Condition,double Amount,double ActivationCost,double CycleSeconds,double NominalGjPerSecond,
    string Scope="before_resistance_distance_conditions_capacity_and_availability_not_net_energy")
{
    public double OptimalMeters { get; init; }
    public double? FalloffMeters { get; init; }
    public double MaximumMeters=>FalloffMeters is double falloff?EnergyRange.Maximum(OptimalMeters,falloff):OptimalMeters;
    public string? RangeRuleVersion=>FalloffMeters is null?null:EnergyRange.RuleVersion;
}

/// <summary>One authority for nominal weapon projections; reload duty cycle has its own explicit scope. No time-window DPS is implied.</summary>
public static class CombatMetrics
{
    public static RepairMetrics[] Repairs(ShipState ship)=>ship.Abilities.Where(a=>a.Repair is not null&&!ModuleThermal.IsBurned(ship,a.Id)).Select(a=>new RepairMetrics(
        a.Id,a.Repair!.Layer,a.Repair.Targeting,a.Repair.Timing,ship.Capabilities!.Abilities[a.Id].RepairAmount!.Value,ship.Capabilities.Abilities[a.Id].CycleUs/1e6,
        RepairSystem.Rate(ship.Capabilities.Abilities[a.Id].RepairAmount!.Value,ship.Capabilities.Abilities[a.Id].CycleUs/1e6)){AmountSampling=a.Repair.AmountSampling,
            RemoteRange=a.Repair.Targeting=="remote"?new(ship.Capabilities.Abilities[a.Id].Range,a.Repair.FalloffMeters??0):null}).ToArray();
    public static EnergyMetrics[] Energy(ShipState ship)=>ship.Abilities.Where(a=>a.Energy is not null&&!ModuleThermal.IsBurned(ship,a.Id)).Select(a=>new EnergyMetrics(
        a.Id,ship.Capabilities!.Abilities[a.Id].Energy!.Operation,ship.Capabilities.Abilities[a.Id].Energy!.Condition,ship.Capabilities.Abilities[a.Id].Energy!.Amount,ship.Capabilities.Abilities[a.Id].CapacitorCost,
        ship.Capabilities.Abilities[a.Id].CycleUs/1e6,ship.Capabilities.Abilities[a.Id].Energy!.Amount/(ship.Capabilities.Abilities[a.Id].CycleUs/1e6)){
            OptimalMeters=ship.Capabilities.Abilities[a.Id].Range,FalloffMeters=ship.Capabilities.Abilities[a.Id].Energy!.FalloffMeters}).ToArray();
    public static Dictionary<string, WeaponMetrics> Weapons(ShipState ship)
    {
        if (ship.Capabilities is null) throw new EngineException("CAPABILITIES_MISSING", ship.Id);
        return ship.Abilities.Where(a => Mechanisms.IsDamage(a.Mechanism)&&!ModuleThermal.IsBurned(ship,a.Id)).ToDictionary(a => a.Id, a => {
            var stats = ship.Capabilities.Abilities[a.Id]; var seconds = stats.CycleUs / 1e6;
            var maximum = a.SpoolSettings is null ? 1 : 1 + a.SpoolSettings.MaximumBonusPercent / 100;
            var steps = a.SpoolSettings is null ? 0 : checked((long)Math.Ceiling(a.SpoolSettings.MaximumBonusPercent / a.SpoolSettings.StepPercent));
            var next = AttributeEvaluator.Finite(stats.Damage * Spooling.Multiplier(a));
            var manualBomb=a.Bomb?.Body is not null;
            var velocityBomb=manualBomb&&ship.Fighter is null;
            return new WeaponMetrics(a.Damage, stats.Damage, seconds, manualBomb?null:stats.Damage / seconds, next, manualBomb?null:next / seconds,
                manualBomb?null:stats.Damage * maximum / seconds, steps, steps * seconds, a.Spool.TargetId) {
                Crystal=a.CrystalStatus,UnavailableDpsReason=manualBomb?ship.Fighter is null?"BOMB_MANUAL_ACTIVATION":"FIGHTER_BOMB_FINITE_SALVO_POLICY":null,ReactivationReadyAtUs=a.ReactivationReadyAtUs,
                Turret=stats.Turret is null?null:new(stats.Range,stats.Turret),MissileApplication=stats.MissileApplication,
                FighterPrimary=stats.FighterAttack is null?null:new(stats.FighterPerMemberDamage??a.Damage,ship.Fighter!.LivingMembers,stats.Range,stats.FighterAttack),
                MissileFlight=a.Mechanism=="missile"?new(stats.MissileSpeed,stats.FlightLifetimeUs/1e6,a.MissileHp){SignatureRadiusMeters=a.MissileSignatureRadiusMeters}:null,
                Bomb=a.Bomb is null?null:new(a.Bomb.Speed,a.Bomb.FuseUs/1e6,stats.Range,velocityBomb?ship.Velocity.Length()>0?BombSystem.Direction(ship.Velocity):Vec3.Zero:
                    a.BombAimPoint is {} point?point==ship.Position?Vec3.Zero:BombSystem.LaunchDirection(ship,a):a.BombDirection!)
                    {AimPoint=a.BombAimPoint,DirectionScope=velocityBomb?"current_velocity_experiment_zero_means_no_heading":a.BombAimPoint is null?"configured_direction":"target_point_from_current_position_zero_means_at_source",
                        ExplosionRadiusMeters=a.Bomb.Body?.ExplosionRadiusMeters,NeutralizationGj=a.Bomb.Body?.NeutralizationGj,LockbreakerStrengths=a.Bomb.Body?.LockbreakerStrengths},
                Vorton=stats.Vorton,
                Reload=manualBomb?null:ReloadSystem.Project(a,stats),
                AmmoPerActivation=a.AmmoPerActivation,ActivationsBeforeReload=a.AmmoPerActivation==0?null:a.Ammo/a.AmmoPerActivation,
                ColdDpsComponents=manualBomb||a.DamageProfile is null ? null : DamageVector.From(stats.Damage/seconds,a.DamageProfile),
                NextShotDpsComponents=manualBomb||a.DamageProfile is null ? null : DamageVector.From(next/seconds,a.DamageProfile),
                MaximumDpsComponents=manualBomb||a.DamageProfile is null ? null : DamageVector.From(stats.Damage*maximum/seconds,a.DamageProfile)
            };
        });
    }
}
