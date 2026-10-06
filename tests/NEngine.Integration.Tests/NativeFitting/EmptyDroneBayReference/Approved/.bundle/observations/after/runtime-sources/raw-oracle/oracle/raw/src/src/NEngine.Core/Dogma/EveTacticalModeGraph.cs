using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveModeModifier(int EffectId,int Index,string Domain,string Function,int? GroupId,int? SkillId,int SourceAttribute,int TargetAttribute,int Operation);
public sealed record EveModeVariant(EveFittingGraphSnapshot Snapshot,List<EveModeModifier> Modifiers);
public sealed record NativeTacticalModes(string Policy,string InitialMode,long CooldownUs,Dictionary<string,EveModeVariant> Variants);

public static class EveTacticalModeGraph
{
    public const string Policy="instant-native-mode-live-receiver-v1";
    private static readonly HashSet<int> ReviewedHulls=[34317,34562,34828,35683];
    public static string Key(int type)=>type.ToString(System.Globalization.CultureInfo.InvariantCulture);
    public static NativeTacticalModes Compile(SdeStore store,EveFitRequest fit)
    {
        if(!ReviewedHulls.Contains(fit.ShipTypeId))throw new EngineException("NATIVE_MODE_HULL_UNVERIFIED","Static mode mapping does not certify a native runtime hull.");
        var calculator=new EveFitting(store);var initial=calculator.Compile(fit);
        var projection=initial.Analysis.TacticalMode??throw new EngineException("NATIVE_MODE_INPUT","Explicit native tactical mode required.");
        var variants=new Dictionary<string,EveModeVariant>(StringComparer.Ordinal);
        foreach(var type in EveTacticalModes.Types(fit.ShipTypeId)){
            var compiled=calculator.Compile(fit with{TacticalModeTypeId=type});var specs=new List<EveModeModifier>();
            foreach(var reference in SdeCompiler.Array(store.Read("typeDogma",type),"dogmaEffects")){
                var id=SdeCompiler.Integer(reference,"effectID");var effect=store.Read("dogmaEffects",id);
                if(SdeCompiler.Integer(effect,"effectCategoryID")!=0)throw new EngineException("NATIVE_MODE_EFFECT","Only passive native mode modifiers are admitted.");
                var index=0;
                foreach(var m in SdeCompiler.Array(effect,"modifierInfo"))specs.Add(new(id,index++,m.GetProperty("domain").GetString()!,m.GetProperty("func").GetString()!,
                    m.TryGetProperty("groupID",out var group)?group.GetInt32():null,m.TryGetProperty("skillTypeID",out var skill)?skill.GetInt32():null,
                    SdeCompiler.Integer(m,"modifyingAttributeID"),SdeCompiler.Integer(m,"modifiedAttributeID"),SdeCompiler.Integer(m,"operation")));
            }
            variants.Add(Key(type),new(compiled.ExportGraph(),specs));
        }
        var binding=new NativeTacticalModes(Policy,Key(projection.TypeId),checked((long)Math.Round(projection.SwitchCooldownSeconds*1e6)),variants);
        Validate(binding,initial.ExportGraph());return binding;
    }
    public static DogmaGraph Apply(DogmaGraph input,NativeTacticalModes binding,string? mode)
    {
        if(mode is null||!binding.Variants.TryGetValue(mode,out var variant))throw new EngineException("NATIVE_MODE_SELECTION","Unregistered native mode.");
        var graph=DogmaGraphCopy.Copy(input);var node=Wire.Clone(variant.Snapshot.Graph.Items.Single(i=>i.Id=="mode"));
        graph.Items.RemoveAll(i=>i.Id=="mode");graph.Items.Add(node);graph.Modifiers.RemoveAll(m=>m.SourceId=="mode");
        foreach(var (id,definition) in variant.Snapshot.Graph.Definitions){
            if(graph.Definitions.TryGetValue(id,out var old)&&old!=definition)throw new EngineException("NATIVE_MODE_DEFINITION","Mode graph has conflicting attribute definitions.");
            graph.Definitions[id]=definition;
        }
        foreach(var m in variant.Modifiers){
            if(m.Operation!=5)throw new EngineException("NATIVE_MODE_OPERATION","Pinned tactical modes require post-divide modifiers.");
            foreach(var target in EveSemanticTargets.Select(graph,node,m.EffectId,m.Domain,m.Function,m.GroupId,m.SkillId,m.SourceAttribute,m.TargetAttribute,m.Operation))
                graph.Modifiers.Add(new($"mode.{m.EffectId}.{m.Index}.{target.Id}","mode",m.SourceAttribute,target.Id,m.TargetAttribute,m.Operation,false,m.EffectId));
        }
        return graph;
    }
    public static void Validate(NativeTacticalModes binding,EveFittingGraphSnapshot baseline)
    {
        var hull=baseline.Graph.Items.Single(i=>i.Id=="ship").TypeId;
        if(!ReviewedHulls.Contains(hull))throw new EngineException("NATIVE_MODE_HULL_UNVERIFIED","Static mode mapping does not certify a native runtime hull.");
        var types=EveTacticalModes.Types(hull);
        if(binding.Policy!=Policy||types.Count!=3||binding.Variants is null||binding.Variants.Count!=3||!binding.Variants.Keys.Order().SequenceEqual(types.Select(Key).Order())
            ||!binding.Variants.ContainsKey(binding.InitialMode)||binding.CooldownUs is <1000 or >3600_000_000L)
            throw new EngineException("NATIVE_MODE_BINDING","Invalid native mode family or policy.");
        if(Wire.Hash(binding.Variants[binding.InitialMode].Snapshot)!=Wire.Hash(baseline))throw new EngineException("NATIVE_MODE_BINDING","Initial mode differs from fitted baseline.");
        foreach(var (key,variant) in binding.Variants){
            if(variant is null||variant.Snapshot is null||variant.Modifiers is null||variant.Modifiers.Count is <1 or >128
                ||variant.Modifiers.Any(m=>m is null||m.Index<0||m.SourceAttribute<=0||m.TargetAttribute<=0||m.EffectId<=0)
                ||variant.Modifiers.Select(m=>(m.EffectId,m.Index)).Distinct().Count()!=variant.Modifiers.Count)
                throw new EngineException("NATIVE_MODE_BINDING","Invalid mode modifier metadata.");
            var snapshot=variant.Snapshot;var traces=snapshot.EvaluateBase(baseline.Source);
            if(snapshot.Graph.Items.Single(i=>i.Id=="mode").TypeId.ToString(System.Globalization.CultureInfo.InvariantCulture)!=key
                ||Math.Round(traces["ship/1985"].Value*1000)!=binding.CooldownUs||traces["ship/1985"].UnitId!=101
                ||Wire.Hash(snapshot.Graph.Items.Where(i=>i.Id!="mode"))!=Wire.Hash(baseline.Graph.Items.Where(i=>i.Id!="mode"))
                ||Wire.Hash(snapshot.Graph.Modifiers.Where(m=>m.SourceId!="mode"))!=Wire.Hash(baseline.Graph.Modifiers.Where(m=>m.SourceId!="mode")))
                throw new EngineException("NATIVE_MODE_BINDING","A mode changed another stored fitting item or rule.");
            var graph=Apply(baseline.Graph,binding,key);var evaluator=new DogmaEvaluator(graph);
            foreach(var k in snapshot.EvaluationKeys){var slash=k.LastIndexOf('/');evaluator.Evaluate(k[..slash],int.Parse(k[(slash+1)..],System.Globalization.CultureInfo.InvariantCulture));}
            if(Wire.Hash(evaluator.Traces())!=snapshot.BaseTracesHash)throw new EngineException("NATIVE_MODE_BINDING","Mode overlay differs from complete static compilation.");
        }
    }
}
