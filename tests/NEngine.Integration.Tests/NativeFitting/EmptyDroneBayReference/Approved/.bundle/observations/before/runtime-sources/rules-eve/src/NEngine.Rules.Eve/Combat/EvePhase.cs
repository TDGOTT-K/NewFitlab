using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat;

/// <summary>
/// The EVE boundary pipeline, in frozen <c>Simulation.Boundary</c> order (anchors in
/// docs/contracts/phase-contract.json). A module acts in a phase only through queue events it scheduled for
/// that phase; nothing here scans all entities. New mechanisms add phases only by architecture review.
/// </summary>
public enum EvePhase
{
    /// <summary>Boundary.cs:208 <c>ResolveRepairs()</c> before decisions: due completions apply.</summary>
    PreDecisionRepair,

    /// <summary>Boundary.cs:209 <c>ResolveReloads()</c>: due reloads load charges.</summary>
    PreDecisionReload,

    /// <summary>Boundary.cs:263 <c>ActivateDueAbilities()</c>: due cycles in (ship, module) ordinal order.</summary>
    OrdinaryActivation,

    /// <summary><c>ActivateDueAbilities</c> tail <c>ResolveRepairs()</c>: start-timing repairs apply.</summary>
    ActivationRepair,

    /// <summary>Boundary.cs:385: this boundary's damage, grouped by target, against one pre-damage state.</summary>
    DamageBatch,
}

public static class EvePhases
{
    public const int Count = 5;

    public static PhaseId Id(EvePhase phase) => new((int)phase);

    /// <summary>
    /// Activation is AfterEvent: one module's capacitor payment must be settled before the next module of the
    /// same boundary checks its own cost (frozen per-ability loop). The damage batch settles once at the end.
    /// </summary>
    public static PhasePolicy[] Policies()
    {
        var policies = new PhasePolicy[Count];
        // Repairs are AfterEvent too: two completions on one layer in the same microsecond apply in sequence.
        policies[(int)EvePhase.PreDecisionRepair] = new(PhaseCommit.AfterEvent, CommandOrder.Emission);
        policies[(int)EvePhase.OrdinaryActivation] = new(PhaseCommit.AfterEvent, CommandOrder.Emission);
        policies[(int)EvePhase.ActivationRepair] = new(PhaseCommit.AfterEvent, CommandOrder.Emission);
        policies[(int)EvePhase.DamageBatch] = new(PhaseCommit.AfterPhase, CommandOrder.Emission);
        return policies;
    }
}
