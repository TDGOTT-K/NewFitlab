using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Rules.Eve.Combat.Admission;

/// <summary>Typed fitting/state input; combat parameters are derived inside Rules, never trusted from Host.</summary>
public sealed record FittedScenario(ulong Seed, int DurationSeconds, IReadOnlyList<FittedShip> Ships,
    bool AllowOfflineUnsupported, IReadOnlySet<int> DisabledEffects, FittedStation? Station = null,
    bool ScriptControls = false)
{
    public IReadOnlyList<DisplacementRequest>? Displacements { get; init; }
    public int PulseCommandsPerTick { get; init; }
    public IReadOnlyList<DelayedRadialPulseRequest>? DelayedPulses { get; init; }
}

public sealed record FittedShip(string Id, string Team, FitInput Fit, FittedInitialState State);
public sealed record FittedFractions(double Shield = 1, double Armor = 1, double Hull = 1, double Capacitor = 1);
public sealed record FittedSupply(int Loaded, int Reserve);
public sealed record FittedStock(string Path, FittedSupply Supply);
public sealed record FittedInitialModule(string Path, ModuleState State, string? TargetId = null);
public sealed record FittedInitialDrone(string Path, int State, string? TargetId = null);
public sealed record FittedInitialState(string Id, Vec3 Position, Vec3 Velocity, FittedFractions Fractions,
    IReadOnlyList<FittedStock> Supplies, IReadOnlyList<string> Locks,
    IReadOnlyList<FittedInitialModule> Modules, IReadOnlyList<FittedInitialDrone> Drones);
public sealed record FittedStation(long ServiceDurationUs, int ChargeTypeId, long InitialQuantity);
public sealed record CombatMechanismDiagnostic(string Path, int TypeId, int EffectId, string Reason);

public enum FittedAdmissionError : byte { InvalidInput, InvalidFit, UnsupportedMechanism }

/// <summary>Expected admission failure. Host projects this into its existing protocol fault and details.</summary>
public sealed record FittedAdmissionFailure(FittedAdmissionError Error, string Path,
    string? Message = null, IReadOnlyList<CombatMechanismDiagnostic>? Diagnostics = null,
    IReadOnlyList<FitIssue>? Issues = null, CombatAdmissionError? CombatError = null);

public sealed record FittedScenarioSetup(CombatSession Combat,
    IReadOnlyDictionary<string, CompiledFit> Fits,
    IReadOnlyDictionary<string, IReadOnlyDictionary<int, double>> Baselines,
    IReadOnlyList<CombatMechanismDiagnostic> Degraded, IReadOnlyList<FittedInitialState> InitialStates,
    IReadOnlyList<CombatShipInput> Bodies, IReadOnlyList<FitInput> RequestedFits);

public sealed record FittedPreparation<T>(T? Value, FittedAdmissionFailure? Failure) where T : class
{
    public bool Accepted => Failure is null;
}
