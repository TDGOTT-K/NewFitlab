namespace NEngine.Core;

/// <summary>Work counters for one simulation instance, cumulative across RunUntil calls.</summary>
public sealed record SimulationBudget(int MaximumEvents=1_000_000,int MaximumBoundaries=5_000_000)
{
    public string RuleVersion=>"simulation-work-budget-v1";
    public void Validate(){
        if(MaximumEvents is <1 or >1_000_000||MaximumBoundaries is <1 or >10_000_000)
            throw new EngineException("SIMULATION_BUDGET","Event budget 1..1000000 and boundary budget 1..10000000 required.");
    }
}
