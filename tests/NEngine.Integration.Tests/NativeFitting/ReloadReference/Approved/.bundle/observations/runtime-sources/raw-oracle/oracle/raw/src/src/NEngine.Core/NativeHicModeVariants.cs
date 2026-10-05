using NEngine.Core.Dogma;

namespace NEngine.Core;

public static class NativeHicModeVariants
{
    public const string Policy="hic-sphere-focused-shared-exchange-experiment-v1";
    public static bool Manages(NativeMotionBinding binding,string id)=>binding.ScriptVariants.GetValueOrDefault(id)?.Policy==Policy;
    static NativeMotionBinding Select(NativeMotionBinding binding,string id,EveHicModeSource source){
        var focused=new Dictionary<string,EveFocusedInterdictionInput>(binding.FocusedInterdiction,StringComparer.Ordinal);
        if(source.Focused is {} f)focused[id]=f;else focused.Remove(id);
        var costs=new Dictionary<string,NativeActivationCost>(binding.ActivationCosts,StringComparer.Ordinal){[id]=new(source.EffectId,6)};
        return binding with{FocusedInterdiction=focused,ActivationCosts=costs};
    }
    public static NativeMotionBinding ForShip(NativeMotionBinding binding,ShipState ship){
        foreach(var (id,key) in ship.ScriptSelections)if(Manages(binding,id))binding=Select(binding,id,binding.ScriptVariants[id].Variants[key].HicModeInput!.After);
        return binding;
    }
    public static NativeMotionBinding ForAbility(NativeMotionBinding binding,AbilityState ability){
        if(!Manages(binding,ability.Id))return binding;
        var effect=ability.Effects.SingleOrDefault(e=>e.FocusedInterdiction is not null)?.FocusedInterdiction?.EffectId;
        var key=effect switch{6848=>NativeScriptRegistries.Key(45010),6849=>NativeScriptRegistries.Key(29003),null when ability.Effects.Any(e=>e.Emitter is not null)=>"none",_=>throw new EngineException("NATIVE_HIC_MODE","Unknown HIC ability mode.")};
        return Select(binding,ability.Id,binding.ScriptVariants[ability.Id].Variants[key].HicModeInput!.After);
    }
    static string Canonical(DogmaGraph graph)=>Wire.Hash(graph with{Items=graph.Items.OrderBy(i=>i.Id,StringComparer.Ordinal).ToList(),Modifiers=graph.Modifiers.OrderBy(m=>m.Id,StringComparer.Ordinal).ToList()});
    public static void Validate(NativeMotionBinding binding,ShipState ship,AbilityState current,NativeScriptRegistry registry,string key,NativeScriptVariant variant){
        void Need([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){if(!ok)throw new EngineException("NATIVE_HIC_MODE_REGISTRY","HIC mode source, graph, clock, template or payment differs.");}
        var input=variant?.HicModeInput;
        Need(variant is not null&&variant.Input is null&&variant.FocusedInput is null&&input?.Before is not null&&input.After is not null&&input.Patch is not null&&variant.Template is not null);
        var v=input!;var template=variant!.Template;
        Need(v.RuleVersion==EveHicModeGraph.RuleVersion&&v.Scope=="hic_sphere_focused_source_substitution_only"&&!v.RuntimeConversionSupported
            &&v.FocusedPaymentPolicy==EveFocusedInterdictionInputs.PaymentPolicy&&v.Source==binding.Snapshot.Source&&v.ModuleId==current.Id
            &&key==NativeScriptRegistries.Key(v.DestinationScriptTypeId)&&key==NativeScriptRegistries.Key(v.After.ScriptTypeId)
            &&registry.InitialKey==NativeScriptRegistries.Key(v.Before.ScriptTypeId)&&Wire.Hash(v.Before.Inactive)==Wire.Hash(binding.Snapshot)
            &&v.BeforeTracesHash==binding.Snapshot.BaseTracesHash&&v.AfterTracesHash==v.After.Inactive.BaseTracesHash);
        Need(Wire.Hash(template with{Mechanism=current.Mechanism,CycleUs=current.CycleUs,Range=current.Range,CapacitorCost=current.CapacitorCost,Effects=current.Effects})==Wire.Hash(current)
            &&(key!=registry.InitialKey||Wire.Hash(template)==Wire.Hash(current)));
        var graph=variant.Apply(binding.Snapshot.Graph);
        // Shared patches retain definitions after unloading; only the verified union is legal.
        var definitions=new Dictionary<int,DogmaAttribute>(binding.Snapshot.Graph.Definitions);
        foreach(var (id,definition) in v.After.Inactive.Graph.Definitions){Need(!definitions.TryGetValue(id,out var previous)||previous==definition);definitions[id]=definition;}
        Need(Canonical(graph)==Canonical(v.After.Inactive.Graph with{Definitions=definitions}));
        var beforeTraces=v.Before.Inactive.EvaluateBase(v.Source);var afterTraces=v.After.Inactive.EvaluateBase(v.Source);
        var changes=beforeTraces.Keys.Union(afterTraces.Keys).Where(k=>Wire.Hash(beforeTraces.GetValueOrDefault(k))!=Wire.Hash(afterTraces.GetValueOrDefault(k))).Order(StringComparer.Ordinal);
        Need(changes.SequenceEqual(v.ChangedAttributes));
        void Source(EveHicModeSource source,AbilityState ability){
            Need(source.Source==v.Source&&source.ModuleId==current.Id&&source.ModuleTypeId==source.Inactive.Graph.Items.Single(i=>i.Id=="module."+current.Id).TypeId
                &&source.Inactive.FitHash==Wire.Hash(source.Request)&&source.TotalCostGJ==ScriptNumber.Known(ability.CapacitorCost));
            var fitted=source.Request.Items.Single(i=>i.Id==current.Id);Need(fitted.TypeId==source.ModuleTypeId&&fitted.ChargeTypeId==source.ScriptTypeId&&!fitted.Active&&fitted.Online&&!fitted.Overheated);
            source.Active.EvaluateBase(v.Source);
            Need(Wire.Hash(source.Active.Graph.Items)==Wire.Hash(source.Inactive.Graph.Items)
                &&Wire.Hash(source.Active.Graph.Modifiers.Where(m=>m.SourceId!="module."+current.Id||m.EffectId!=3380).ToArray())==Wire.Hash(source.Inactive.Graph.Modifiers));
            var sourceModule=source.Inactive.Graph.Items.Single(i=>i.Id=="module."+current.Id);
            Need(Wire.Hash(source.Active.Graph.Modifiers.Where(m=>m.SourceId==sourceModule.Id&&m.EffectId==3380).OrderBy(m=>m.Id,StringComparer.Ordinal).ToArray())
                ==Wire.Hash(EveInterdictionEmitter.Modifiers(sourceModule).OrderBy(m=>m.Id,StringComparer.Ordinal).ToArray()));
            var selected=Select(binding,current.Id,source) with{Snapshot=source.Inactive,ScriptVariants=[]};
            var owner=ship with{Abilities=ship.Abilities.Select(a=>a.Id==current.Id?ability:a).ToList()};
            var e=new DogmaEvaluator(source.Inactive.Graph);NativeActivationCostGraph.Evaluate(selected,e);
            Need(NativeActivationCostGraph.Read(current.Id,selected.ActivationCosts[current.Id],e.Traces())==ability.CapacitorCost);
            if(source.ScriptTypeId is null){
                Need(source.Kind=="sphere"&&source.EffectId==3380&&source.Sphere is not null&&source.Focused is null);
                var module=source.Inactive.Graph.Items.Single(i=>i.Id=="module."+current.Id);
                Need(source.Sphere==EveInterdictionEmitter.Project(e,module,fitted));
                NativeInterdictionEmitter.Evaluate(selected,e);NativeInterdictionEmitter.Validate(selected,owner,e.Traces());
            }else{
                Need(source.Kind=="focused"&&source.Sphere is null&&source.Focused is not null&&source.EffectId==(source.ScriptTypeId==45010?6848:6849)
                    &&source.Focused!.ScriptTypeId==source.ScriptTypeId&&Wire.Hash(source.Focused.Request)==Wire.Hash(source.Request)
                    &&Wire.Hash(source.Focused.Inactive)==Wire.Hash(source.Inactive)&&Wire.Hash(source.Focused.Active)==Wire.Hash(source.Active));
                NativeFocusedInterdiction.Evaluate(selected,e);NativeFocusedInterdiction.ValidateSource(selected,owner,current.Id,source.Focused!,e.Traces());
            }
        }
        Source(v.Before,current);Source(v.After,template);
        DogmaTrace Read(EveHicModeSource s,string node,int attribute,int unit){var trace=new DogmaEvaluator(s.Inactive.Graph).Evaluate(node,attribute);Need(trace.UnitId==unit&&double.IsFinite(trace.Value)&&trace.Value>=0);return trace;}
        Need(DogmaTraceComparison.Exact(v.ReloadMillisecondsBefore,Read(v.Before,"module."+current.Id,1795,101))
            &&DogmaTraceComparison.Exact(v.ReloadMillisecondsAfter,Read(v.After,"module."+current.Id,1795,101))
            &&v.ReloadMillisecondsBefore.Value<=3600000&&v.ReloadMillisecondsAfter.Value<=3600000
            &&DogmaTraceComparison.Exact(v.CapacityCubicMeters,Read(v.After,"module."+current.Id,38,9))&&v.CapacityCubicMeters.Value>0);
        foreach(var pair in new[]{(v.Before,v.ScriptVolumeBeforeCubicMeters),(v.After,v.ScriptVolumeAfterCubicMeters)}){
            if(pair.Item1.ScriptTypeId is null){Need(pair.Item2 is null);continue;}
            var volume=Read(pair.Item1,"charge."+current.Id,161,9);var pool=NativeScriptRegistries.Key(pair.Item1.ScriptTypeId);
            Need(pair.Item2 is not null&&DogmaTraceComparison.Exact(pair.Item2,volume)&&volume.Value>0&&volume.Value<=v.CapacityCubicMeters.Value
                &&ship.AmmoCargo.ContainsKey(pool)&&binding.AmmoCargo!.Entries.Single(e=>e.PoolKey==pool).UnitCubicMeters==volume.Value);
        }
    }
    public static void ValidateHistory(WorldState world){
        foreach(var ship in world.Ships.Where(s=>world.FittingGraphs.ContainsKey(s.Id)))foreach(var ability in ship.Abilities.Where(a=>Manages(world.FittingGraphs[ship.Id],a.Id))){
            void Need(bool ok){if(!ok)throw new EngineException("CHECKPOINT_HIC_MODE_HISTORY","Each HIC activation requires its original mode and complete paid effect group.");}
            var groups=world.Effects.Where(e=>e.SourceId==ship.Id&&e.AbilityId==ability.Id).GroupBy(e=>e.ActivationOrdinal).OrderBy(g=>g.Key).ToArray();
            Need(groups.LongLength==ability.Activations);long previousExpiry=-1;
            for(var i=0;i<groups.Length;i++){
                var group=groups[i];var first=group.First();Need(long.TryParse(first.CauseId,out var cause)&&group.Key==i+1&&first.StartedAtUs>=previousExpiry);
                var template=ScriptSwitching.Template(world,ship,ability,cause);
                Need(group.Count()==template.Effects.Count&&group.Select(e=>e.RuleId).Order().SequenceEqual(template.Effects.Select(e=>e.RuleId).Order())
                    &&group.All(e=>e.CauseId==first.CauseId&&e.StartedAtUs==first.StartedAtUs&&e.ExpiresAtUs==first.ExpiresAtUs));
                if(template.Mechanism=="selfEffect")Need(group.All(e=>e.TargetId==ship.Id&&e.Emitter is not null));
                else Need(group.Count(e=>e.RuleId=="source"&&e.Channel==EffectChannel.RemoteRepairInhibit&&e.TargetId==ship.Id)==1&&group.Count(e=>e.FocusedInterdiction is not null)==1);
                previousExpiry=first.ExpiresAtUs;
            }
            if(groups.Length>0)Need(ability.ReadyAtUs==previousExpiry);
        }
    }
}
