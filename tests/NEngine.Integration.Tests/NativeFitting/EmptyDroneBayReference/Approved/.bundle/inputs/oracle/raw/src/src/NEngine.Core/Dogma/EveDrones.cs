namespace NEngine.Core.Dogma;

public sealed record EveFitDrone(string Id,int TypeId,bool Deployed)
{
    public EveItemMutation? Mutation { get; init; }
}
public sealed record EveDroneProjection(string InstanceId,int TypeId,bool Deployed,double VolumeCubicMeters,double BandwidthMegabitsPerSecond,
    double CycleSeconds,double VolleyDamage,double NominalDps,Dictionary<string,double> Components,TurretProjection Turret,
    DefenseMetrics Defense,double SignatureRadiusMeters,double MaximumSpeedMetersPerSecond,double CruiseSpeedMetersPerSecond,
    string Scope="conventional_combat_drone_static_before_target_application",int AmmoPerActivation=0);
