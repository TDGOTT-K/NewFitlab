namespace NEngine.Core;

public sealed record MiningContinuation(string Policy,string RootCycleId,string? PreviousCycleId,string RenewalState,
    string? RenewalReason,string? NextCycleId,long? RenewalEventSequence,long? WorkedUs)
{
    public const string DeclaredDefaultsPolicy="native-miner-repeat-sourced-default-critical-experiment-v1";
    public static bool Supports(string policy)=>policy is PolicyVersion or DeclaredDefaultsPolicy;
    public const string PolicyVersion="native-miner-repeat-short-cycle-proportional-whole-units-end-range-critical-experiment-v1";
}
