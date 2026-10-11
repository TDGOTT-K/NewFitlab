using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Targeting;

if (args.Length is not (2 or 3))
    throw new ArgumentException("Usage: legacy-bench converted.json static.bin [--matched]");
var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
var processAllocated = GC.GetTotalAllocatedBytes(true);
var load = Stopwatch.StartNew();
var data = StaticData.Load(args[1]);
load.Stop();
var staticAllocatedBytes = GC.GetTotalAllocatedBytes(true) - processAllocated;
var input = JsonSerializer.Deserialize<BenchInput>(File.ReadAllText(args[0]), options)!;
if (args.Length == 3)
{
    if (args[2] != "--matched") throw new ArgumentException("Unknown benchmark mode");
    var fitDifferences = new List<FitDifference>();
    for (var i = 0; i < input.Fits.Length; i++)
        FitValidation.Compare(data, input.Fits[i], input.Scenario.Ships[i], fitDifferences);
    if (fitDifferences.Count != 0) throw new InvalidDataException("Matched fit values differ");
    MatchedNew.Run(input); // Discard identical session: warm engine and observation JIT, not its state.
    var matched = MatchedNew.Run(input);
    Console.WriteLine(JsonSerializer.Serialize(new { result = matched, staticLoadMs = load.Elapsed.TotalMilliseconds,
        staticAllocatedBytes, fitDifferences }, options));
    return;
}
var setup = Stopwatch.StartNew();
var differences = new List<FitDifference>();
for (var i = 0; i < input.Fits.Length; i++)
    FitValidation.Compare(data, input.Fits[i], input.Scenario.Ships[i], differences);
var scenario = new CombatScenario(input.Scenario.Seed, input.Scenario.Ships.Select(s => s.Project()).ToArray());
var admitted = CombatAdmission.Compile(scenario);
var session = DelayedTurret.Wrap(admitted.Value ?? throw new InvalidDataException(admitted.Location),
    input.FirstActivationUs);
var simulation = new Simulation(session.Simulation);
var defense = simulation.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
var capacitor = simulation.Api<CapacitorApi>(EveModules.Id(EveModule.Capacitor));
var targeting = simulation.Api<TargetingApi>(EveModules.Id(EveModule.Targeting));
setup.Stop();
var counts = new SortedDictionary<string, long>(StringComparer.Ordinal);
long loopAllocated = 0;
double requestedDamage = 0, appliedDamage = 0;
var lastShotUs = input.FirstActivationUs + 2 * input.Scenario.Ships[0].Modules[0].CycleUs;
var boundaries = new long[] { 0, 1_000_000, 2_000_000, 3_000_000, 4_000_000,
    5_000_000, 6_000_000, 7_000_000, 8_000_000 };
double loopMs = 0, projectionMs = 0;
var checkedLocks = 0;
double capacitorSum = 0, shieldRecovery = 0;
foreach (var boundary in boundaries)
{
    var bytes = GC.GetAllocatedBytesForCurrentThread();
    var start = Stopwatch.GetTimestamp();
    simulation.AdvanceTo(boundary);
    loopMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    loopAllocated += GC.GetAllocatedBytesForCurrentThread() - bytes;
    start = Stopwatch.GetTimestamp();
    foreach (var item in simulation.DrainEvents())
    {
        var kind = ((EveEvent)item.Code).ToString();
        counts[kind] = counts.GetValueOrDefault(kind) + 1;
        if (item.Code == (int)EveEvent.DamageRequested) requestedDamage += item.Value;
        if (item.Code == (int)EveEvent.LayeredDamageResolved) appliedDamage += item.Value;
    }
    for (var i = 0; i < session.Definition.Ships.Length; i++)
    {
        var entity = session.Definition.Ship(i);
        var hp = defense.Hitpoints(entity, boundary);
        capacitorSum += capacitor.Amount(entity, boundary);
        ref readonly var ship = ref session.Definition.Ships[i];
        checkedLocks += targeting.Contains(entity, session.Definition.Ship(ship.LockedTargets[0])) ? 1 : 0;
        if (boundary == 8_000_000)
            shieldRecovery += hp.Shield - defense.Hitpoints(entity, lastShotUs).Shield;
    }
    projectionMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
}
if (counts.GetValueOrDefault("TurretResolved") != 9 * input.Scenario.Ships.Length || requestedDamage <= 0
    || appliedDamage <= 0 || shieldRecovery <= 0 || checkedLocks != boundaries.Length * input.Scenario.Ships.Length)
    throw new InvalidDataException("The converted workload did not actually fire, damage, recharge and validate locks");
var result = new { ships = input.Scenario.Ships.Length, simulatedSeconds = input.SimulatedSeconds,
    staticLoadMs = load.Elapsed.TotalMilliseconds, staticAllocatedBytes, setupMs = setup.Elapsed.TotalMilliseconds,
    loopMs, loopMsPerSimulatedSecond = loopMs / input.SimulatedSeconds, loopAllocatedBytes = loopAllocated,
    projectionMs, counts, requestedDamage, appliedDamage, presetLocks = input.Scenario.Ships.Length,
    acquiredLocks = 0, checkedLocks, capacitorReads = checkedLocks, capacitorSum, shieldRecovery,
    allocatedBytesBeforeOutput = GC.GetTotalAllocatedBytes(true) - processAllocated,
    fitDifferences = differences, runtime = Environment.Version.ToString(), stateHash = simulation.StateHash() };
Console.WriteLine(JsonSerializer.Serialize(result, options));

internal sealed record BenchInput(BenchScenario Scenario, FitInput[] Fits, long FirstActivationUs,
    int SimulatedSeconds);
internal sealed record BenchScenario(ulong Seed, BenchShip[] Ships);
internal sealed record BenchShip(string Id, string Team, Vec3 Position, Vec3 Velocity,
    double SignatureRadius, double LockRange, double DamageTakenMultiplier,
    double CapacitorCapacity, double CapacitorRechargeSeconds, double Capacitor,
    double ShieldRechargeSeconds, CombatLayerInput Shield, CombatLayerInput Armor, CombatLayerInput Hull,
    string[] LockedTargets, CombatModuleInput[] Modules)
{
    internal CombatShipInput Project() => new(Id, Team, Position, Velocity, SignatureRadius, LockRange,
        DamageTakenMultiplier, CapacitorCapacity, CapacitorRechargeSeconds, Capacitor, ShieldRechargeSeconds,
        Shield, Armor, Hull, LockedTargets, Modules);
}
