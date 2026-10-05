namespace NEngine.Core.Dogma;

/// <summary>Source-verified graph preparation; not a battle lifecycle or admission policy.</summary>
public static class EveCycleModeGraph
{
    public const string RuleVersion="cycle-mode-source-overlay-v1";

    // The caller must verify the retained input with the corresponding input compiler before use.
    // Selector topology is fixed here. Runtime inventory changes need a separately verified binding.
    public static DogmaGraph Apply(DogmaGraph input,EveCycleModeInput binding,bool active)=>
        Apply(input,binding.ModuleId,binding.EffectId,binding.Inactive.Graph,binding.Active.Graph,active,"CYCLE_MODE");

    internal static DogmaGraph Apply(DogmaGraph input,string moduleId,int effectId,DogmaGraph baseline,DogmaGraph activeGraph,bool active,string diagnosticPrefix)
    {
        var source="module."+moduleId;
        bool Own(DogmaModifier m)=>m.SourceId==source&&m.EffectId==effectId;

        var expected=activeGraph.Modifiers.Where(Own).ToArray();
        if(expected.Length==0||baseline.Modifiers.Any(Own))
            throw new EngineException(diagnosticPrefix+"_OVERLAY_BINDING","Nonempty active-only source modifiers required.");
        // Values may change under other native overlays. Identity and selector metadata may not.
        object Topology(DogmaGraph g)=>g.Items.OrderBy(i=>i.Id,StringComparer.Ordinal).Select(i=>new{
            i.Id,i.TypeId,i.GroupId,i.CategoryId,i.OwnerId,i.ShipId,i.LocationId,i.OtherId,
            Skills=i.RequiredSkills.OrderBy(p=>p.Key).ToArray()}).ToArray();
        if(Wire.Hash(Topology(input))!=Wire.Hash(Topology(baseline)))
            throw new EngineException(diagnosticPrefix+"_OVERLAY_TOPOLOGY","Graph selector topology differs from the verified native fitting.");
        var existing=input.Modifiers.Where(Own).ToArray();
        if(existing.Length!=0&&Wire.Hash(existing.OrderBy(m=>m.Id,StringComparer.Ordinal))!=Wire.Hash(expected.OrderBy(m=>m.Id,StringComparer.Ordinal)))
            throw new EngineException(diagnosticPrefix+"_OVERLAY_MODIFIERS","Existing mode modifiers differ from the registered source set.");
        var graph=DogmaGraphCopy.Copy(input);
        foreach(var (id,definition) in activeGraph.Definitions){
            if(graph.Definitions.TryGetValue(id,out var old)&&old!=definition)
                throw new EngineException(diagnosticPrefix+"_OVERLAY_DEFINITION","Conflicting native attribute definition: "+id);
            graph.Definitions[id]=definition;
        }
        graph.Modifiers.RemoveAll(Own);
        if(active){
            if(graph.Items.Single(i=>i.Id==source) is not {Online:true})
                throw new EngineException(diagnosticPrefix+"_OVERLAY_OFFLINE","Offline source cannot contribute active modifiers.");
            foreach(var modifier in expected){
                if(graph.Modifiers.Any(m=>m.Id==modifier.Id))
                    throw new EngineException(diagnosticPrefix+"_OVERLAY_COLLISION","Native modifier identity collision: "+modifier.Id);
                graph.Modifiers.Add(Wire.Clone(modifier));
            }
        }
        return graph;
    }
}
