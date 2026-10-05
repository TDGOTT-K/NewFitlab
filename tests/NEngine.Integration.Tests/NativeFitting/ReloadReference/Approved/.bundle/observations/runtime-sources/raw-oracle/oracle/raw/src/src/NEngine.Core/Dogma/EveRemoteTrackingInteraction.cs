using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveRemoteTrackingOverlay(string Id,string SourceFitHash,string ModuleId,int TypeId,bool Active,
    double DistanceMeters,double OptimalMeters,double FalloffMeters,double MaximumMeters,double RangeMultiplier,
    IReadOnlyDictionary<int,double> BonusesPercent,IReadOnlyDictionary<string,DogmaTrace> Inputs);
public sealed record EveRemoteTrackingInteractionResult(EveDataBinding Data,string TargetFitHash,string TargetGraphHash,string OverlayGraphHash,
    bool AssistanceAllowed,double ReceiverMultiplier,IReadOnlyDictionary<string,TurretProjection> BaseTurrets,
    IReadOnlyDictionary<string,TurretProjection> Turrets,IReadOnlyList<EveRemoteTrackingOverlay> Sources,IReadOnlyDictionary<string,DogmaTrace> Traces)
{
    public string RuleVersion=>EveRemoteTrackingInteraction.RuleVersion;
    public string Scope=>"fixed_online_gunnery_module_potential_before_locking_payment_cycles_and_movement";
    public bool FullCombatSupported=>false;
}

/// <summary>Effect6428 projected potential; source signature and native combat admission remain separate.</summary>
public static class EveRemoteTrackingInteraction
{
    public const string RuleVersion="compiled-remote-tracking-overlay-v1";
    static readonly (int Source,int Target)[] Bindings=[(351,54),(349,158),(767,160)];
    public static EveRemoteTrackingInteractionResult Analyze(SdeStore store,EveEwarInteractionRequest input)
    {
        if(input is null||input.Target is null||input.Sources is null||input.Sources.Count>64||input.Sources.Any(s=>s is null||s.Fit is null||!double.IsFinite(s.DistanceMeters)||s.DistanceMeters is <0 or >1e9)
            ||input.Sources.Select(s=>s.Id).Distinct().Count()!=input.Sources.Count)
            throw new EngineException("EVE_REMOTE_TRACKING_INPUT","A target and up to64 unique, bounded source geometries required.");
        var request=Wire.Clone(input);var calculator=new EveFitting(store);var compiled=calculator.Compile(request.Target);var graph=compiled.CopyGraph();
        // Pyfa effect6428 selects required Gunnery, not turret hull slots, weapon damage type or source ownership.
        var online=request.Target.Items.Where(i=>i.Online).Select(i=>"module."+i.Id).ToHashSet(StringComparer.Ordinal);
        var recipients=graph.Items.Where(i=>i.CategoryId==7&&i.RequiredSkills.ContainsKey(3300)&&online.Contains(i.Id)).OrderBy(i=>i.Id,StringComparer.Ordinal).ToArray();
        Dictionary<string,TurretProjection> Project(DogmaEvaluator evaluator){
            var result=new Dictionary<string,TurretProjection>(StringComparer.Ordinal);
            foreach(var node in recipients){
                double Read(int attr,int? unit){var trace=evaluator.Evaluate(node.Id,attr);if(trace.UnitId!=unit)throw new EngineException("EVE_REMOTE_TRACKING_TARGET_UNIT",trace.Key);return trace.Value;}
                var turret=new TurretProjection(Read(54,1),new(Read(160,null),Read(620,1),Read(158,1)));TurretMath.Validate(turret.Settings);
                if(!double.IsFinite(turret.OptimalMeters)||turret.OptimalMeters<0)throw new EngineException("EVE_REMOTE_TRACKING_TARGET_VALUE",node.Id);
                result.Add(node.Id[7..],turret);
            }
            return result;
        }
        var baseline=Project(new DogmaEvaluator(graph));var sources=new List<EveRemoteTrackingOverlay>();
        foreach(var source in request.Sources.OrderBy(s=>s.Id,StringComparer.Ordinal))
            sources.Add(Bind(store,calculator,graph,recipients,source));
        var evaluator=new DogmaEvaluator(graph);var blocked=evaluator.Evaluate("ship",854);var receiver=evaluator.Evaluate("ship",2135);
        if(blocked.UnitId!=137||blocked.Value is not(0 or 1)||receiver.UnitId!=108||!double.IsFinite(receiver.Value)||receiver.Value is <0 or >1)
            throw new EngineException("EVE_REMOTE_TRACKING_RECEIVER","Binary assistance permission and sourced receiver multiplier in[0,1] required.");
        var turrets=Project(evaluator);
        return new(compiled.Source,compiled.FitHash,compiled.GraphHash,Wire.Hash(graph),blocked.Value==0,receiver.Value,baseline,turrets,sources,evaluator.Traces());
    }
    internal static EveRemoteTrackingOverlay Bind(SdeStore store,EveFitting calculator,DogmaGraph graph,IReadOnlyList<DogmaItem> recipients,EveEwarEmitter source)
    {
            FittingCompiler.CheckId(source.Id);var fit=calculator.Compile(source.Fit);var sourceGraph=fit.CopyGraph();
            var item=source.Fit.Items.SingleOrDefault(i=>i.Id==source.ModuleId&&i.Online);
            if(item is null||!store.Read("typeDogma",item.TypeId).GetProperty("dogmaEffects").EnumerateArray().Any(e=>e.GetProperty("effectID").GetInt32()==EveRemoteTracking.EffectId&&e.GetProperty("isDefault").GetBoolean()))
                throw new EngineException("EVE_REMOTE_TRACKING_SOURCE","An online remote tracking module in a valid fit is required: "+source.Id);
            var node=sourceGraph.Items.Single(i=>i.Id=="module."+source.ModuleId);EveRemoteTracking.Validate(sourceGraph,node,store.Read("dogmaEffects",EveRemoteTracking.EffectId));
            var reader=new DogmaEvaluator(sourceGraph);
            double Read(int attr,int unit){var t=reader.Evaluate(node.Id,attr);if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("EVE_REMOTE_TRACKING_SOURCE_VALUE",t.Key);return t.Value;}
            var optimal=Read(54,1);var falloff=Read(2044,1);var range=RangedEffects.Apply(0,Vec3.Zero,new(source.DistanceMeters,0,0),optimal,falloff,0);
            var bonuses=Bindings.ToDictionary(b=>b.Source,b=>Read(b.Source,105));var id="external."+source.Id;
            graph.Items.Add(new(){Id=id,OwnerId=id,ShipId=id,CategoryId=7,Attributes=bonuses.ToDictionary(b=>b.Key,b=>new DogmaValue(b.Value*range.RangeMultiplier,"remote_tracking_after_range:"+source.Id))});
            DogmaFormula Ref(string target,int attr)=>new(){Operation="reference",ItemId=target,AttributeId=attr};
            DogmaFormula Mul(DogmaFormula a,DogmaFormula b)=>new(){Operation="multiply",Arguments=[a,b]};
            var allowed=new DogmaFormula{Operation="add",Arguments=[new(){Operation="constant",Constant=1},Mul(new(){Operation="constant",Constant=-1},Ref("ship",854))]};
            void ImportDefinition(int attr){
                if(!graph.Definitions.TryAdd(attr,sourceGraph.Definitions[attr]))return;
                var definition=sourceGraph.Definitions[attr];
                foreach(var bound in new[]{definition.MinAttributeId,definition.MaxAttributeId})if(bound is int dependency)ImportDefinition(dependency);
            }
            foreach(var (attr,target) in Bindings){
                ImportDefinition(attr);
                var amount=Mul(Mul(Ref(id,attr),Ref("ship",2135)),allowed);
                foreach(var recipient in recipients)graph.Modifiers.Add(new(id+"."+recipient.Id+"."+target,id,attr,recipient.Id,target,6,true,EveRemoteTracking.EffectId,"default",amount));
            }
            return new(source.Id,fit.FitHash,source.ModuleId,item.TypeId,item.Active,range.DistanceMeters,optimal,falloff,range.MaximumMeters,range.RangeMultiplier,bonuses,reader.Traces());
    }
}
