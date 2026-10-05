using System.Text.Json.Serialization;

namespace NEngine.Core.Dogma;

public sealed record CapacitorAttempt([property: JsonRequired] long TimeUs,
    [property: JsonRequired] int Order, [property: JsonRequired] string InstanceId);
public sealed record CapacitorSchedule([property: JsonRequired] double InitialFraction,
    [property: JsonRequired] List<CapacitorAttempt> Attempts);
public sealed record CapacitorExperimentPlan(
    string Verification, int? BuildNumber, string? SourceSha256, string? FitHash,
    string StaticRuleVersion, double Capacity, double RechargeSeconds,
    List<CapacitorConsumer> Consumers, CapacitorSchedule Schedule);
public sealed record CapacitorAttemptResult(long TimeUs, int Order, string InstanceId,
    double Before, double Requested, double Spent, double After, bool EnergyReserved, string Reason, long ReadyAtUs);
public sealed record CapacitorExperimentResult(
    string RuleVersion, string EngineBuildHash, string PlanHash, CapacitorExperimentPlan Plan,
    long UntilUs, double Capacitor, List<CapacitorAttemptResult> Events,
    string Scope = "scheduled_energy_and_cycle_reservations_only_no_ammo_heat_targets_or_module_effects");

/// <summary>Headless energy experiment. Success reserves energy and a cycle; it does not fire a weapon.</summary>
public static class CapacitorExperiment
{
    public const string RuleVersion = "capacitor-reservations-v3";
    public const long MaxTimeUs = 3600_000_000;

    public static CapacitorExperimentPlan Bind(EveFitAnalysis fit, CapacitorSchedule schedule)
    {
        if (!fit.StaticCoverageComplete || fit.Errors.Count != 0 || fit.Capacitor is null
            || fit.RuleVersion != EveFitting.RuleVersion)
            throw new EngineException("CAP_EXPERIMENT_COVERAGE", "A valid, completely covered static fit is required.");
        var cap = fit.Capacitor;
        return Wire.Clone(new CapacitorExperimentPlan("eve_static_inputs_experimental_timing", fit.BuildNumber,
            fit.SourceSha256, fit.FitHash, fit.RuleVersion, cap.Recharge.Capacity,
            cap.Recharge.NominalRechargeSeconds, cap.Consumers.ToList(), schedule));
    }

    public static CapacitorExperimentResult Run(CapacitorExperimentPlan input, long untilUs)
    {
        var plan = Wire.Clone(input);
        Validate(plan, untilUs);
        var consumers = plan.Consumers.ToDictionary(c => c.InstanceId, StringComparer.Ordinal);
        var ready = consumers.Keys.ToDictionary(id => id, _ => 0L, StringComparer.Ordinal);
        var events = new List<CapacitorAttemptResult>();
        var amount = plan.Capacity * plan.Schedule.InitialFraction;
        var anchorUs = 0L;
        // Only successful reservations become recharge anchors. Query boundaries and failed
        // attempts must not alter floating-point integration or future decisions.
        double At(long timeUs) => timeUs == anchorUs ? amount : RechargeMath.AmountAfterNoLoad(plan.Capacity, plan.RechargeSeconds,
            plan.Capacity == 0 ? 0 : amount / plan.Capacity, (timeUs - anchorUs) / 1_000_000d);
        foreach (var attempt in plan.Schedule.Attempts.OrderBy(a => a.TimeUs).ThenBy(a => a.Order))
        {
            if (attempt.TimeUs > untilUs) break;
            var consumer = consumers[attempt.InstanceId];
            var before = At(attempt.TimeUs);
            var reservation=Reserve(consumer,attempt,before,ready[attempt.InstanceId]);
            if(reservation.Spent>0){amount=reservation.After;anchorUs=attempt.TimeUs;}
            ready[attempt.InstanceId]=reservation.ReadyAtUs;
            events.Add(reservation);
        }
        return new(RuleVersion, Checkpoint.CurrentBuildHash, Wire.Hash(plan), plan, untilUs, At(untilUs), events);
    }

    // This deliberately replays a bounded plan. It is not an incremental combat checkpoint.
    // Replaying the prefix verifies restored numeric state, not just a mutable payload hash.
    public static CapacitorExperimentResult Resume(CapacitorExperimentResult previous, long untilUs)
    {
        if (previous.RuleVersion != RuleVersion || previous.EngineBuildHash != Checkpoint.CurrentBuildHash)
            throw new EngineException("CAP_EXPERIMENT_VERSION", "Original rule and engine/runtime build required.");
        if (untilUs < previous.UntilUs)
            throw new EngineException("CAP_EXPERIMENT_TIME", "Resume cannot move backwards.");
        var replay = Run(previous.Plan, previous.UntilUs);
        if (Wire.Hash(replay) != Wire.Hash(previous))
            throw new EngineException("CAP_EXPERIMENT_STATE", "Saved result differs from its deterministic replay.");
        return Run(previous.Plan, untilUs);
    }

    internal static CapacitorAttemptResult Reserve(CapacitorConsumer consumer,CapacitorAttempt attempt,double before,long ready){
        var reason=attempt.TimeUs<ready?"CYCLE_NOT_READY":before<consumer.CapacitorPerCycle?"INSUFFICIENT_CAPACITOR":"ENERGY_RESERVED";
        var success=reason=="ENERGY_RESERVED";var spent=success?consumer.CapacitorPerCycle:0;
        return new(attempt.TimeUs,attempt.Order,attempt.InstanceId,before,consumer.CapacitorPerCycle,spent,before-spent,success,reason,
            success?checked(attempt.TimeUs+CycleUs(consumer)):ready);
    }
    internal static long CycleUs(CapacitorConsumer c) => checked((long)Math.Ceiling(c.CycleSeconds * 1_000_000));
    private static void Validate(CapacitorExperimentPlan p, long untilUs)
    {
        if (untilUs < 0 || untilUs > MaxTimeUs)
            throw new EngineException("CAP_EXPERIMENT_TIME", "Time must be 0..3600 seconds in integer microseconds.");
        if (p.Schedule is null || p.Schedule.Attempts is null || p.Consumers is null
            || p.Schedule.Attempts.Count > 100_000 || p.Consumers.Count > 128)
            throw new EngineException("CAP_EXPERIMENT_INPUT", "Schedule or consumer collection is absent or exceeds limits.");
        RechargeMath.CheckFraction(p.Schedule.InitialFraction);
        RechargeMath.Rate(p.Capacity, p.RechargeSeconds, p.Schedule.InitialFraction);
        if (p.Verification is not ("mathematical_fixture" or "eve_static_inputs_experimental_timing")
            || p.StaticRuleVersion != EveFitting.RuleVersion
            || p.Verification == "eve_static_inputs_experimental_timing" && (p.BuildNumber is null
                || string.IsNullOrWhiteSpace(p.SourceSha256) || string.IsNullOrWhiteSpace(p.FitHash)))
            throw new EngineException("CAP_EXPERIMENT_BINDING", "Explicit provenance and current static rules required.");
        if (p.Consumers.Any(c => c is null || string.IsNullOrWhiteSpace(c.InstanceId)
                || !double.IsFinite(c.CapacitorPerCycle) || c.CapacitorPerCycle < 0
                || !double.IsFinite(c.CycleSeconds) || c.CycleSeconds <= 0 || c.CycleSeconds > 3600
                || !double.IsFinite(c.AverageDrain) || c.AverageDrain != c.CapacitorPerCycle / c.CycleSeconds)
            || p.Consumers.Select(c => c.InstanceId).Distinct(StringComparer.Ordinal).Count() != p.Consumers.Count)
            throw new EngineException("CAP_EXPERIMENT_CONSUMER", "Unique consumers with finite nonnegative costs and positive cycles required.");
        foreach(var c in p.Consumers){
            if(c.EffectId is not (8121 or 8117)&&c.EffectDurationSeconds is null&&c.ReactivationDelaySeconds is null&&c.TimingPolicy is null)continue;
            if(c.EffectId is not (8121 or 8117)||c.EffectDurationSeconds is not double duration||!double.IsFinite(duration)||duration<=0
                ||c.ReactivationDelaySeconds is not double delay||!double.IsFinite(delay)||delay<=0||duration+delay!=c.CycleSeconds
                ||c.TimingPolicy!="natural_effect_end_plus_reactivation_delay")
                throw new EngineException("CAP_EXPERIMENT_TIMING","Duration plus delay must equal the admitted countermeasure repeat interval.");
        }
        var ids = p.Consumers.Select(c => c.InstanceId).ToHashSet(StringComparer.Ordinal);
        if (p.Schedule.Attempts.Any(a => a is null || a.TimeUs < 0 || a.TimeUs > MaxTimeUs
                || a.Order < 0 || !ids.Contains(a.InstanceId))
            || p.Schedule.Attempts.Select(a => (a.TimeUs, a.Order)).Distinct().Count() != p.Schedule.Attempts.Count)
            throw new EngineException("CAP_EXPERIMENT_SCHEDULE", "Known consumers and unique nonnegative (timeUs, order) pairs required.");
    }
}
