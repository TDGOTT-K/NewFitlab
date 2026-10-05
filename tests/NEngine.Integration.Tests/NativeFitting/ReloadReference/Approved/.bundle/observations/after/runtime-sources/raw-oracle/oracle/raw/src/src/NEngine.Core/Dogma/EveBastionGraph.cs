namespace NEngine.Core.Dogma;

/// <summary>Compatibility adapter over the shared source-bound mode overlay.</summary>
public static class EveBastionGraph
{
    public const string RuleVersion="bastion-source-overlay-v1";
    public static DogmaGraph Apply(DogmaGraph input,EveBastionInput binding,bool active)=>
        EveCycleModeGraph.Apply(input,binding.ModuleId,EveBastionInputs.EffectId,binding.Inactive.Graph,binding.Active.Graph,active,"BASTION");
}
