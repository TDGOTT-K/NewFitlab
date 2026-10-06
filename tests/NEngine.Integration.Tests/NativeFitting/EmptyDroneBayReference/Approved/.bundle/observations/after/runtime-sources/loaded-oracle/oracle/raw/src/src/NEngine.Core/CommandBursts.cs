using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record CommandBurstSelector(int AttributeId,string Scope,int? GroupId=null,int? RequiredSkillId=null);
public sealed record CommandBurstPayload(int BuffId,string AggregateMode,IReadOnlyList<CommandBurstSelector> Selectors)
{
    public string Policy { get; init; }=CommandBursts.Policy;
    public string Operation {get;init;}="PostPercent";
    public string? CapacityPolicy {get;init;}
}
/// <summary>Explicit team-as-fleet experiment. Source-specific native compilation is separate.</summary>
public static class CommandBursts
{
    public const string Policy="authored-team-command-burst-strongest-detached-native-receivers-experiment-v1";
    public const string OperationPolicy="authored-team-command-burst-typed-operations-experiment-v1";
    public static int OperationCode(string operation)=>operation switch{
        "ModAdd"=>2,"PostPercent"=>6,"PostAssignment"=>7,
        _=>throw new EngineException("COMMAND_BURST_OPERATION","Only explicitly reviewed additive, percentage and post-assignment operations are supported.")};
    public static bool ValidValue(CommandBurstPayload? descriptor,double value)=>double.IsFinite(value)&&
        (descriptor is {Operation:"ModAdd" or "PostAssignment",Policy:OperationPolicy}?Math.Abs(value)<=1e9:value>=-100&&value<=1000);
    public static void Validate(EffectPayload p){
        if((p.Channel==EffectChannel.CommandBurst)!=(p.CommandBurst is not null))throw new EngineException("COMMAND_BURST_PAYLOAD","Typed burst payload required only on its dedicated channel.");
        if(p.CommandBurst is not {} b)return;
        OperationCode(b.Operation);
        if(b.Policy is not (Policy or OperationPolicy or NativePhenomena.Policy)||b.Operation!="PostPercent"&&b.Policy!=OperationPolicy||b.BuffId<=0||b.AggregateMode is not ("Minimum" or "Maximum")||b.Selectors is not {Count:>0 and <=32}
            ||b.Selectors.Any(s=>s is null||s.AttributeId<=0||s.Scope is not ("ship" or "modules" or "module_group" or "module_skill" or "location" or "location_group" or "location_required_skill")
                ||(s.Scope is "module_group" or "location_group")!=(s.GroupId is not null)||s.GroupId is <=0||(s.Scope is "module_skill" or "location_required_skill")!=(s.RequiredSkillId is not null)||s.RequiredSkillId is <=0)
            ||!ValidValue(b,p.Percent)||p.LocalSensorBoost||p.LocalWeaponBoost||p.RemoteSensorBoost||p.SensorDampening||p.FighterInterception||p.FighterSupportControl||p.Ecm is not null||p.Propulsion is not null||p.Emitter is not null||p.ModuleBlock is not null||p.WarpStrength is not null||p.Scrambler is not null||p.FocusedInterdiction is not null||p.BubbleImmunity is not null
            ||p.DurationMode!="fixed"||p.Chance!=1||p.MaintainRange||p.StackingGroup is not null||p.IntrinsicSourceRestriction||b.Operation=="PostPercent"&&p.Percent<=-100)
            throw new EngineException("COMMAND_BURST_PAYLOAD","Explicit bounded typed operations, strongest aggregation, fixed duration and team experiment required.");
        if(b.Operation!="PostPercent"&&b.Selectors.Any(s=>s.Scope=="ship"&&s.AttributeId is 263 or 265))
            throw new EngineException("COMMAND_BURST_CAPACITY_POLICY","Non-percentage defense capacity operations require a separately verified state conversion policy.");
        if(b.Selectors.Any(s=>s.Scope=="ship"&&s.AttributeId is 263 or 265)?b.CapacityPolicy!=DefenseCapacitySystem.Policy:b.CapacityPolicy is not null)
            throw new EngineException("COMMAND_BURST_CAPACITY_POLICY","Capacity selectors require the explicit preserve-absolute/clamp experiment.");
        if(b.Policy==NativePhenomena.Policy&&Wire.Hash(b)!=Wire.Hash(NativePhenomena.Definition(b.BuffId)))
            throw new EngineException("NATIVE_PHENOMENA_BUFF","Phenomena policy requires the exact complete pinned DBuff definition.");
    }
    public static string EffectId(string cause,string rule,string target,bool burst)=>"effect-"+cause+"-"+rule+(burst?"-target-"+Wire.Hash(target):"");
    public static ActivationPlan Activate(ActivationContext c)=>new(){Effects=(c.Ships??[]).Where(s=>s.Team==c.Source.Team&&DroneSystem.InSpace(s))
        .Where(s=>(s.Position-c.Source.Position).Length()<=c.Ability.Range).OrderBy(s=>s.Id,StringComparer.Ordinal)
        .SelectMany(s=>c.Ability.Effects.Select(p=>new EffectRequest(c.Source.Id,c.Ability.Id,s.Id,c.ActivationId,c.Ability.Activations,c.Ability.Range,p,c.Source.CurrentModeId))).ToList()};
    public static string? TargetFailure(WorldState w,ShipState target,EffectPayload p,long? sequence=null)=>p.CommandBurst is null?null:
        target.Drone is not null||target.Fighter is not null||!w.FittingGraphs.TryGetValue(target.Id,out var binding)?"COMMAND_BURST_NATIVE_SHIP_RECEIVER_REQUIRED":
        NativeCloaking.Hidden(sequence is long cursor?NativeCloaking.Historical(w,target,cursor):target)?"COMMAND_BURST_CLOAKED_RECEIVER_UNVERIFIED":
        p.CommandBurst.Selectors.Any(s=>Targets(binding.Snapshot.Graph,s,p.CommandBurst).Any()&&!binding.Snapshot.Graph.Definitions.ContainsKey(s.AttributeId))?"COMMAND_BURST_ATTRIBUTE_UNSUPPORTED":null;
    internal static IEnumerable<DogmaItem> Targets(DogmaGraph graph,CommandBurstSelector selector)=>graph.Items.Where(i=>selector.Scope=="ship"?i.Id=="ship":selector.Scope is "location" or "location_group" or "location_required_skill"?i.LocationId=="ship"&&(selector.Scope=="location"||selector.Scope=="location_group"&&i.GroupId==selector.GroupId||selector.Scope=="location_required_skill"&&i.RequiredSkills.ContainsKey(selector.RequiredSkillId!.Value)):i.CategoryId==7&&i.Online&&
        (selector.Scope=="modules"||selector.Scope=="module_group"&&i.GroupId==selector.GroupId||selector.Scope=="module_skill"&&i.RequiredSkills.ContainsKey(selector.RequiredSkillId!.Value)));
    internal static IEnumerable<DogmaItem> Targets(DogmaGraph graph,CommandBurstSelector selector,CommandBurstPayload descriptor){
        if(descriptor.BuffId!=25)return Targets(graph,selector);
        var expected=new CommandBurstSelector(783,"location_required_skill",RequiredSkillId:3386);
        if(descriptor.Operation!="PostPercent"||descriptor.AggregateMode!="Minimum"||descriptor.Selectors.Count!=1||descriptor.Selectors[0]!=expected||selector!=expected)
            throw new EngineException("COMMAND_BURST_PAYLOAD_BINDING","Crystal preservation requires the complete reviewed DBuff25 signature.");
        return EveSemanticTargets.MountedPayloads(graph,Targets(graph,selector).Where(m=>m.GroupId==483),783,482,663);
    }
    public static void ValidateDefinitions(WorldState world){
        var definitions=Payloads(world).Where(p=>p.CommandBurst is not null).GroupBy(p=>p.CommandBurst!.BuffId).ToArray();
        foreach(var g in definitions)
            if(g.Select(p=>Wire.Hash(p.CommandBurst!)).Distinct().Count()!=1)throw new EngineException("COMMAND_BURST_DEFINITION_CONFLICT","All sources must agree on each buff selector and aggregation definition.");
        // Different assignment identities have no reviewed winner rule. Reject the ambiguous experiment at assembly,
        // before any payment, including overlap expressed through different selectors.
        foreach(var binding in world.FittingGraphs.Values){
            var graph=binding.Snapshot.Graph;var assigned=new HashSet<(string,int)>();
            foreach(var descriptor in definitions.Select(g=>g.First().CommandBurst!).Where(b=>b.Operation=="PostAssignment")){
                var targets=descriptor.Selectors.SelectMany(s=>Targets(graph,s,descriptor).Select(i=>(i.Id,s.AttributeId))).Distinct();
                foreach(var target in targets)if(!assigned.Add(target)||graph.Modifiers.Any(m=>m.Operation==7&&m.TargetId==target.Item1&&m.TargetAttribute==target.Item2))
                    throw new EngineException("COMMAND_BURST_ASSIGNMENT_CONFLICT","Overlapping independent post-assignment sources require an explicit arbitration policy.");
            }
        }
    }
    public static WorldState At(WorldState world,long sequence)=>world with{Effects=world.Effects.Select(e=>e.CommandBurst is null?e:e with{
        Status=e.StartEventSequence<sequence&&(e.EndEventSequence is null||e.EndEventSequence>=sequence)?"active":"ended"}).ToList()};
    public static WorldState SourceSample(WorldState world,long sequence){
        var historical=At(world,sequence);return historical with{Effects=historical.Effects.Where(e=>e.CommandBurst is not null).ToList()};
    }
    static IEnumerable<EffectPayload> Payloads(WorldState world)=>world.Ships.SelectMany(s=>s.Abilities).SelectMany(a=>a.Effects)
        .Concat(world.FittingGraphs.Values.SelectMany(b=>b.ChargeVariants.Values).SelectMany(r=>r.Variants.Values).SelectMany(v=>v.Template.Effects))
        .Concat(world.BeamDoomsdayBindings.Keys.Select(id=>PulsedReceiverEffects.Payload(world,id)).OfType<EffectPayload>());
    public static bool HasCapacityModifiers(WorldState world)=>Payloads(world).Any(p=>p.CommandBurst?.CapacityPolicy==DefenseCapacitySystem.Policy);
    public static bool HasTypedOperations(WorldState world)=>Payloads(world).Any(p=>p.CommandBurst?.Operation is "ModAdd" or "PostAssignment");
    public static bool CapacityReceiver(WorldState world,string id)=>HasCapacityModifiers(world)&&world.FittingGraphs.ContainsKey(id);
    public static bool ResourceSelector(EffectState effect,EffectChannel channel)=>effect.Channel==channel||effect.Channel==RechargeTimingSystem.CapacityChannel(channel)
        ||effect.CommandBurst?.Selectors.Any(s=>s.Scope=="ship"&&(s.AttributeId==RechargeTimingSystem.NativeAttribute(channel)||s.AttributeId==RechargeTimingSystem.NativeAttribute(RechargeTimingSystem.CapacityChannel(channel))))==true;
    public static bool HasReceiverModifiers(WorldState world)=>Payloads(world)
        .Any(p=>p.CommandBurst?.Selectors.Any(s=>s.Scope=="ship"&&s.AttributeId is 2112 or 2113 or 2135)==true);
    public static EffectState[] LivePropulsion(WorldState world,ShipState ship,EffectState[] effects){
        if(!world.FittingGraphs.TryGetValue(ship.Id,out var binding)||!world.Effects.Any(e=>e.TargetId==ship.Id&&e.CommandBurst is not null)||!effects.Any(e=>e.Propulsion is not null))return effects;
        var graph=NativeModeRuntime.Graph(world,ship,binding);Overlay(graph,effects);var evaluator=new DogmaEvaluator(graph);NativePropulsionGraph.Evaluate(binding,evaluator);
        return effects.Select(e=>e.Propulsion is {} p?e with{Propulsion=NativePropulsionGraph.Parameters(e.AbilityId,p.Kind,evaluator.Traces())}:e).ToArray();
    }
    internal static IEnumerable<EffectState> Winners(IReadOnlyList<EffectState> effects){
        foreach(var group in effects.Where(e=>e.CommandBurst is not null).GroupBy(e=>e.CommandBurst!.BuffId)){
            var descriptor=group.First().CommandBurst!;
            if(group.Any(e=>Wire.Hash(e.CommandBurst!)!=Wire.Hash(descriptor)))throw new EngineException("COMMAND_BURST_DEFINITION_CONFLICT","One buff identity must retain one selector and aggregation definition.");
            var winner=(descriptor.AggregateMode=="Minimum"?group.OrderBy(e=>e.Percent):group.OrderByDescending(e=>e.Percent)).ThenBy(e=>e.Id,StringComparer.Ordinal).First();
            yield return winner;
        }
    }
    public static void Overlay(DogmaGraph graph,IReadOnlyList<EffectState> effects){
        foreach(var winner in Winners(effects)){
            var descriptor=winner.CommandBurst!;
            var id="external."+winner.Id+".commandBurst";
            var operation=OperationCode(descriptor.Operation);
            var targets=new HashSet<(string,int)>();
            foreach(var selector in descriptor.Selectors){
                var selected=Targets(graph,selector,descriptor).ToArray();if(selected.Length==0)continue;
                if(!graph.Definitions.ContainsKey(selector.AttributeId))throw new EngineException("COMMAND_BURST_NATIVE_ATTRIBUTE","Receiver graph lacks a selected attribute definition.");
                foreach(var item in selected)targets.Add((item.Id,selector.AttributeId));
            }
            if(targets.Count==0)continue;
            // A sample is an operand, not an already bounded target attribute. Preserve
            // its unit without applying native bounds until the receiver is evaluated.
            IReadOnlyDictionary<int,int>? samples=null;
            if(operation==6)DogmaRuntimeSource.AddPercent(graph,id,winner.Percent,"command_burst_sampled_strength");
            else samples=DogmaRuntimeSource.AddNativeSamples(graph,id,winner.Percent,"command_burst_sampled_strength",targets.Select(t=>t.Item2));
            // Native target metadata decides whether multiplicative modifiers stack.
            // Selecting the strongest same-buff source does not exempt that winner
            // from competition with other eligible modifiers on the receiver.
            foreach(var (target,attribute) in targets)graph.Modifiers.Add(new(id+"."+target+"."+attribute,id,operation==6?DogmaRuntimeSource.PercentAttribute:samples![attribute],target,attribute,operation,true,0));
        }
    }
}
