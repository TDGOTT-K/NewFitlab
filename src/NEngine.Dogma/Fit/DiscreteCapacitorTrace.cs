using System.Collections.Generic;

namespace NEngine.Dogma.Fit;

public enum DiscreteCapacitorSamplePhase : byte
{
    Initial, Recharge, BeforePayment, AfterPayment, UnaffordablePayment
}

public sealed record DiscreteCapacitorSample(double TimeSeconds, double AmountGj,
    DiscreteCapacitorSamplePhase Phase);

public sealed record FitDiscreteCapacitorCurveResult(FitDiscreteCapacitorResult Summary,
    IReadOnlyList<DiscreteCapacitorSample>? Samples, bool Truncated);

/// <summary>A bounded observation prefix, never a second model or an extension of its stopping time.</summary>
internal sealed class DiscreteCapacitorTrace
{
    internal const int MaximumSamples = 4096;
    private readonly List<DiscreteCapacitorSample> samples = [];
    internal bool Truncated { get; private set; }

    internal void Record(double milliseconds, double amount, DiscreteCapacitorSamplePhase phase)
    {
        if (samples.Count == MaximumSamples) { Truncated = true; return; }
        samples.Add(new(milliseconds / 1000, amount, phase));
    }

    internal IReadOnlyList<DiscreteCapacitorSample>? Samples => samples.Count == 0 ? null : samples.AsReadOnly();
}
