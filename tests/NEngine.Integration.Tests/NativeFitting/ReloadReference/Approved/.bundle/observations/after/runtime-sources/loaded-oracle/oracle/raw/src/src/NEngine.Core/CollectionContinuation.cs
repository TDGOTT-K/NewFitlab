namespace NEngine.Core;

/// <summary>Public causal links; excludes operator-only salvage probability samples.</summary>
public sealed record CollectionContinuation(string Policy,string RootCycleId,string? PreviousCycleId,string RenewalState,
    string? RenewalReason,string? NextCycleId,long? RenewalEventSequence);

public sealed partial class Simulation
{
    private void FinishSalvageRenewal(int index,string state,string? reason,string? next){
        var cycle=World.CollectionCycles[index];
        cycle=cycle with{SalvageContinuation=cycle.SalvageContinuation! with{RenewalState=state,RenewalReason=reason,NextCycleId=next,RenewalEventSequence=World.EventSequence+1}};
        World.CollectionCycles[index]=cycle;CollectionEvent(CombatEventKind.CollectionRenewalResolved,cycle);
    }
    private void ResolveSalvageRenewals(){
        // Like mining renewal, after commands, damage and physical terminations at this timestamp.
        foreach(var cycle in World.CollectionCycles.Where(c=>c.SalvageContinuation?.RenewalState=="pending").OrderBy(c=>c.DroneId,StringComparer.Ordinal).ThenBy(c=>c.StartSequence).ToArray()){
            var index=World.CollectionCycles.FindIndex(c=>c.Id==cycle.Id);var ship=World.Ships.Single(s=>s.Id==cycle.DroneId);
            var failure=CollectSalvageModule(ship,cycle.Command,cycle);
            FinishSalvageRenewal(index,failure is null?"renewed":"stopped",failure,failure is null?World.CollectionCycles[^1].Id:null);
        }
    }
}
