using System.Text.Json;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Admission;

namespace NEngine.Host.CombatReplay;

/// <summary>A content-bound expanded package, immutable for the lifetime of a combat session.</summary>
public sealed class CombatRuleSet
{
    internal const string FormatVersion = "combat-rules-v2";
    public const long TickUs = 1_000_000;
    public long RecordBudgetBytes { get; }
    public string Id { get; }
    public JsonElement Package { get; }
    // Private functional-fixture headroom/export only; not public options or serialized game rules.
    internal double? ScriptSpeed { get; init; }
    internal string? AdmissionDiagnosticsPath { get; init; }
    private readonly HashSet<int> disabled;
    private readonly int dataBuild;
    private readonly string sourceHash;
    internal bool Supports(int effect) => !disabled.Contains(effect);
    internal void RequireData(StaticData data)
    {
        if (data.Build != dataBuild || data.SourceSha256 != sourceHash)
            throw new ScenarioFault("VERSION_MISMATCH", "ruleSet.dataSourceSha256");
    }

    public CombatRuleSet(StaticData data, long recordBudgetBytes = 512L * 1024 * 1024,
        IReadOnlyList<int>? disabledEffects = null)
    {
        if (recordBudgetBytes <= 0) throw new ArgumentOutOfRangeException(nameof(recordBudgetBytes));
        RecordBudgetBytes = recordBudgetBytes;
        dataBuild = data.Build; sourceHash = data.SourceSha256;
        disabled = disabledEffects is null ? [] : new(disabledEffects);
        var package = new
        {
            formatVersion = FormatVersion, dataBuild = data.Build, dataSourceSha256 = data.SourceSha256,
            parameters = new
            {
                tickUs = TickUs, recordBudgetBytes, maxSessions = 4, maxShips = 100,
                inventory = "explicit-stock-v1", services = "station-c9-v1",
                commandPolicy = "owner-ordinal-script-input-manual-v1", projectionPolicy = "point-mount-v1",
                targetingPolicy = "fitted-concurrent-lock-acquisition-v2",
                targeting = new
                {
                    acquisition = "independent-per-target-v1",
                    capacity = "fitted-maxLockedTargets",
                    occupancy = "pending-and-completed",
                },
                damagePolicy = "proportional-no-bleed-v1", turretPolicy = CombatAdmissionDomain,
                missilePolicy = "signature-contact-1000000us-v1", dronePolicy = "runtime-orders-two-speed-100000us-v2",
                droneCommandsPerTick = CombatAdmission.DroneCommandLimit,
                commandSeedsPerTick = CombatAdmission.ReplayCommandSeedLimit,
                commandCapacityPolicy = "expanded-seeds-ordered-rejection-v1",
                capacitorPolicy = "analytic-recharge-v1", repairPolicy = "paid-repair-cycle-v7",
                effectPolicy = "fitted-dynamic-stacking-v1", scriptPolicy = "initial-commonjs-v1",
                scripts = new { limit = 20, burstLimit = 100, bucketMax = 10000, initialBucket = 0,
                    workers = 8, heapBytes = 268435456, memoryBytes = 2097152, checkpointTicks = 300,
                    visibility = "scenario-grid-membership-v1", observation = "owner-locked-percent-v1",
                    calibrationIterations = NEngine.Scripting.CpuCalibration.Iterations,
                    referenceMs = NEngine.Scripting.CpuCalibration.ReferenceMs },
            },
            staticCoverage = EffectCoverage.Generate(data).Select(e => disabled.Contains(e.EffectId)
                ? e with { Status = Data.Export.EffectCoverageStatus.Unimplemented,
                    Reason = "disabled by this immutable rule-set coverage policy" } : e).ToArray(),
            combatCoverage = ReplayMechanisms.Effects.Where(e => !disabled.Contains(e.Key))
                .ToDictionary(e => e.Key, e => e.Value),
        };
        using var document = JsonDocument.Parse(ReplayJson.Bytes(package));
        Package = document.RootElement.Clone();
        Id = ReplayJson.Hash(Package);
    }

    private const string CombatAdmissionDomain = "turret-hit-quality-v1";
}
