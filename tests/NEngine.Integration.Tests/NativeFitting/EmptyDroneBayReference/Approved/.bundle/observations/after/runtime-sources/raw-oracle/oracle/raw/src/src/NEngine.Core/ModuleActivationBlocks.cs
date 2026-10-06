using NEngine.Core.Dogma;

namespace NEngine.Core;

public sealed record ModuleActivationBlock(int RequiredSkillTypeId,int Strength);
public sealed record ModuleActivationStatus(int Count,DogmaTrace Attribute);
public static class ModuleActivationBlocks
{
    public const string RuleVersion="native-required-skill-module-block-v1";
    public static void ValidatePayload(EffectPayload p){
        if(p.Channel!=EffectChannel.ModuleActivationBlock){if(p.ModuleBlock is not null)throw new EngineException("MODULE_BLOCK_PAYLOAD","Typed block belongs only to its dedicated channel.");return;}
        if(p.ModuleBlock is not {RequiredSkillTypeId:>0,Strength:>0 and <=1000000000}||p.Percent!=0||p.Chance!=1||p.StackingGroup is not null||!p.MaintainRange
            ||p.DurationMode!="fixed"||p.FalloffMeters is not null||p.Propulsion is not null||p.Ecm is not null||p.LocalSensorBoost||p.RemoteSensorBoost||p.SensorDampening)
            throw new EngineException("MODULE_BLOCK_PAYLOAD","Positive integral source strength and required-skill selector with maintained fixed lifetime required.");
    }
    public static string? TargetFailure(WorldState w,ShipState target,EffectPayload p)=>p.Channel!=EffectChannel.ModuleActivationBlock?null:ReceiverFailure(w,target);
    public static ModuleActivationBlock? Block(EffectState e)=>e.ModuleBlock??e.Scrambler?.ModuleBlock;
    public static IEnumerable<ModuleActivationBlock> Blocks(EffectState e){if(Block(e) is {} ordinary)yield return ordinary;if(e.FocusedInterdiction is {EffectId:6848} f)yield return new(4385,f.ModuleBlockStrength);}
    public static string? ReceiverFailure(WorldState w,ShipState target)=>
        !w.FittingGraphs.TryGetValue(target.Id,out var b)||!b.Snapshot.Graph.Definitions.TryGetValue(1349,out var d)||d.Name!="activationBlocked"||d.UnitId is not null
            ||!b.Snapshot.Graph.Definitions.TryGetValue(1350,out var source)||source.Name!="activationBlockedStrenght"||source.UnitId is not null?"MODULE_BLOCK_NATIVE_RECEIVER_REQUIRED":target.EffectResistances.GetValueOrDefault(EffectChannel.ModuleActivationBlock)!=0?"MODULE_BLOCK_PERCENT_RESISTANCE_UNSUPPORTED":null;
    public static bool Matches(DogmaItem item,ModuleActivationBlock block)=>item.CategoryId==7&&item.ShipId=="ship"&&item.RequiredSkills.ContainsKey(block.RequiredSkillTypeId);
    public static void Overlay(DogmaGraph graph,IReadOnlyList<EffectState> effects){
        foreach(var e in effects)foreach(var p in Blocks(e)){
            var targets=graph.Items.Where(i=>Matches(i,p)).ToArray();
            var id="external."+e.Id+".moduleBlock"+(e.FocusedInterdiction is null?"":"."+p.RequiredSkillTypeId);graph.Items.Add(new(){Id=id,OwnerId="character",ShipId="ship",Attributes=new(){[1350]=new(p.Strength,"runtime_module_activation_block")}});
            foreach(var item in targets)graph.Modifiers.Add(new(id+"."+item.Id,id,1350,item.Id,1349,2,false,0,"default"));
        }
    }
    public static void Evaluate(NativeMotionBinding b,DogmaEvaluator evaluator){
        if(!b.Snapshot.Graph.Definitions.ContainsKey(1349))return;
        foreach(var id in b.ActivationCosts.Keys)evaluator.Evaluate("module."+id,1349);
    }
    public static IReadOnlyDictionary<string,ModuleActivationStatus> Read(NativeMotionBinding? b,IReadOnlyDictionary<string,DogmaTrace>? traces){
        var result=new SortedDictionary<string,ModuleActivationStatus>(StringComparer.Ordinal);if(b is null||traces is null)return result;
        foreach(var id in b.ActivationCosts.Keys){
            if(!traces.TryGetValue("module."+id+"/1349",out var t))continue;
            if(t.Name!="activationBlocked"||t.UnitId is not null||!double.IsFinite(t.Value)||t.Value<0||t.Value>1e9||t.Value!=Math.Truncate(t.Value))
                throw new EngineException("MODULE_BLOCK_STATUS","Only sourced nonnegative integral activation counters are admitted.");
            result.Add(id,new((int)t.Value,t));
        }
        return result;
    }
    public static IReadOnlyDictionary<string,ModuleActivationStatus> Query(WorldState w,ShipState ship){
        if(!w.FittingGraphs.TryGetValue(ship.Id,out var b))return new Dictionary<string,ModuleActivationStatus>();
        var effects=w.Effects.Where(e=>e.TargetId==ship.Id&&e.Status=="active").OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
        var ranges=effects.ToDictionary(e=>e.Id,e=>RangedEffects.Sample(w,e));return Read(b,NativeMotionGraph.Query(w,ship,effects,ranges));
    }
    public static string? Failure(ShipState ship,AbilityState ability)=>ship.Capabilities?.ModuleActivationBlocks.TryGetValue(ability.Id,out var b)==true&&b.Count>0?"MODULE_ACTIVATION_BLOCKED":null;
    public static EffectState? Cause(WorldState w,ShipState ship,AbilityState ability){
        if(!w.FittingGraphs.TryGetValue(ship.Id,out var b))return null;var item=b.Snapshot.Graph.Items.SingleOrDefault(i=>i.Id=="module."+ability.Id);if(item is null)return null;
        return w.Effects.Where(e=>e.TargetId==ship.Id&&e.Status=="active"&&Blocks(e).Any(block=>Matches(item,block))).OrderBy(e=>e.Id,StringComparer.Ordinal).FirstOrDefault();
    }
    public static bool HistoricalCause(WorldState w,ShipState ship,AbilityState ability,EffectState blocker)=>w.FittingGraphs.TryGetValue(ship.Id,out var b)&&b.Snapshot.Graph.Items.Any(i=>i.Id=="module."+ability.Id&&Blocks(blocker).Any(p=>Matches(i,p)));
}
