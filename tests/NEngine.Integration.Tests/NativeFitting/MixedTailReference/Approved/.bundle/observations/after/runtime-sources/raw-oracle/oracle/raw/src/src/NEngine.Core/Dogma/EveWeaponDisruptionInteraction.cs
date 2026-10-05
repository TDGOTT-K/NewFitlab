using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveDisruptedMissile(double FlightSpeedMetersPerSecond,double FlightTimeSeconds,double ExplosionVelocityMetersPerSecond,double ExplosionRadiusMeters);
public sealed record EveWeaponDisruptionOverlay(string Id,string SourceFitHash,EveDisruptionProjection Source,double DistanceMeters,double MaximumMeters,double RangeMultiplier,IReadOnlyDictionary<string,DogmaTrace> Inputs);
public sealed record EveWeaponDisruptionInteractionResult(EveDataBinding Data,string TargetFitHash,string TargetGraphHash,string OverlayGraphHash,
    bool OffensiveModifiersAllowed,double ReceiverMultiplier,IReadOnlyDictionary<string,TurretProjection> BaseTurrets,IReadOnlyDictionary<string,TurretProjection> Turrets,
    IReadOnlyDictionary<string,EveDisruptedMissile> BaseMissiles,IReadOnlyDictionary<string,EveDisruptedMissile> Missiles,
    IReadOnlyList<EveWeaponDisruptionOverlay> Sources,IReadOnlyDictionary<string,DogmaTrace> Traces)
{
    public string RuleVersion=>EveWeaponDisruptionInteraction.RuleVersion;
    public string Scope=>"fixed_online_weapon_disruption_potential_before_locking_payment_firing_and_movement";
    public bool FullCombatSupported=>false;
}
public static class EveWeaponDisruptionInteraction
{
    public const string RuleVersion="compiled-weapon-disruption-overlay-v1";
    static readonly (EffectChannel Channel,int Source,int Target)[] TurretBindings=[(EffectChannel.TurretTracking,767,160),(EffectChannel.TurretOptimal,351,54),(EffectChannel.TurretFalloff,349,158)];
    static readonly (EffectChannel Channel,int Source,int Target)[] MissileBindings=[(EffectChannel.MissileFlightSpeed,547,37),(EffectChannel.MissileFlightTime,596,281),(EffectChannel.MissileExplosionVelocity,847,653),(EffectChannel.MissileExplosionRadius,848,654)];
    public static EveWeaponDisruptionInteractionResult Analyze(SdeStore store,EveEwarInteractionRequest input)
    {
        if(input is null||input.Target is null||input.Sources is null||input.Sources.Count>64
            ||input.Sources.Any(s=>s is null||s.Fit is null||string.IsNullOrEmpty(s.ModuleId)||!double.IsFinite(s.DistanceMeters)||s.DistanceMeters is <0 or >1e9)
            ||input.Sources.Select(s=>s.Id).Distinct(StringComparer.Ordinal).Count()!=input.Sources.Count)
            throw new EngineException("EVE_WEAPON_DISRUPTION_INPUT","Complete target and up to64 unique bounded source geometries required.");
        var request=Wire.Clone(input);var calculator=new EveFitting(store);var target=calculator.Compile(request.Target);var graph=target.CopyGraph();
        var online=request.Target.Items.Where(i=>i.Online).Select(i=>"module."+i.Id).ToHashSet(StringComparer.Ordinal);
        var turrets=graph.Items.Where(i=>i.CategoryId==7&&i.RequiredSkills.ContainsKey(3300)&&online.Contains(i.Id)).OrderBy(i=>i.Id,StringComparer.Ordinal).ToArray();
        var missiles=EveSemanticTargets.MountedMissiles(graph,"ship",3319).Where(i=>online.Contains(i.OtherId!)).ToArray();
        var baseline=new DogmaEvaluator(graph);var baseGuns=Guns(baseline,turrets);var baseMissiles=Charges(baseline,missiles);var sources=new List<EveWeaponDisruptionOverlay>();
        foreach(var source in request.Sources.OrderBy(s=>s.Id,StringComparer.Ordinal))
            sources.Add(Bind(calculator,graph,turrets,missiles,source));
        var evaluator=new DogmaEvaluator(graph);var immunity=evaluator.Evaluate("ship",872);
        if(immunity.UnitId is not null||immunity.Value is not(0 or 1))throw new EngineException("EVE_WEAPON_DISRUPTION_RECEIVER","Binary offensive immunity required.");
        var multiplier=EveDisruption.Receiver(evaluator);var guns=Guns(evaluator,turrets);var charges=Charges(evaluator,missiles);
        return new(target.Source,target.FitHash,target.GraphHash,Wire.Hash(graph),immunity.Value==0,multiplier,baseGuns,guns,baseMissiles,charges,sources,evaluator.Traces());
    }
    internal static double Read(DogmaEvaluator e,string id,int attr,int? unit){var t=e.Evaluate(id,attr);if(t.UnitId!=unit||!double.IsFinite(t.Value)||t.Value<0)throw new EngineException("EVE_WEAPON_DISRUPTION_TARGET",t.Key);return t.Value;}
    internal static Dictionary<string,TurretProjection> Guns(DogmaEvaluator e,IReadOnlyList<DogmaItem> turrets)=>turrets.ToDictionary(i=>i.Id[7..],i=>new TurretProjection(Read(e,i.Id,54,1),new(Read(e,i.Id,160,null),Read(e,i.Id,620,1),Read(e,i.Id,158,1))),StringComparer.Ordinal);
    internal static Dictionary<string,EveDisruptedMissile> Charges(DogmaEvaluator e,IReadOnlyList<DogmaItem> missiles)=>missiles.ToDictionary(i=>i.OtherId![7..],i=>new EveDisruptedMissile(Read(e,i.Id,37,11),Read(e,i.Id,281,101)/1000,Read(e,i.Id,653,10),Read(e,i.Id,654,1)),StringComparer.Ordinal);
    internal static EveWeaponDisruptionOverlay Bind(EveFitting calculator,DogmaGraph graph,IReadOnlyList<DogmaItem> turrets,IReadOnlyList<DogmaItem> missiles,EveEwarEmitter source)
    {
            FittingCompiler.CheckId(source.Id);var compiled=calculator.Compile(source.Fit);var a=compiled.Analysis;
            if(!a.Disruption.TryGetValue(source.ModuleId,out var projection)||projection.EffectId is not(6423 or 6424))
                throw new EngineException("EVE_WEAPON_DISRUPTION_SOURCE","An online tracking or guidance disruptor in a complete fit is required: "+source.Id);
            var sourceGraph=compiled.CopyGraph();var bindings=projection.EffectId==6424?TurretBindings:MissileBindings;var recipients=projection.EffectId==6424?turrets:missiles;
            var range=RangedEffects.Apply(0,Vec3.Zero,new(source.DistanceMeters,0,0),projection.OptimalMeters,projection.FalloffMeters,0);var id="external."+source.Id;
            graph.Items.Add(new(){Id=id,OwnerId=id,ShipId=id,CategoryId=7,Attributes=bindings.ToDictionary(b=>b.Source,b=>new DogmaValue(projection.Strengths[b.Channel]*range.RangeMultiplier,"weapon_disruption_after_range:"+source.Id))});
            DogmaFormula Ref(string item,int attr)=>new(){Operation="reference",ItemId=item,AttributeId=attr};
            DogmaFormula Mul(DogmaFormula a,DogmaFormula b)=>new(){Operation="multiply",Arguments=[a,b]};
            var allowed=new DogmaFormula{Operation="add",Arguments=[new(){Operation="constant",Constant=1},Mul(new(){Operation="constant",Constant=-1},Ref("ship",872))]};
            void Import(int attr){if(!graph.Definitions.TryAdd(attr,sourceGraph.Definitions[attr]))return;foreach(var bound in new[]{sourceGraph.Definitions[attr].MinAttributeId,sourceGraph.Definitions[attr].MaxAttributeId})if(bound is int dependency)Import(dependency);}
            foreach(var (_,attr,destination) in bindings){Import(attr);var amount=Mul(Mul(Ref(id,attr),Ref("ship",2113)),allowed);
                foreach(var recipient in recipients)graph.Modifiers.Add(new(id+"."+recipient.Id+"."+destination,id,attr,recipient.Id,destination,6,true,projection.EffectId,"default",amount));}
            var traces=new SortedDictionary<string,DogmaTrace>(StringComparer.Ordinal);var pending=new Queue<string>(projection.AttributeKeys);
            while(pending.TryDequeue(out var key)){if(traces.ContainsKey(key))continue;var trace=a.Attributes[key];traces.Add(key,trace);foreach(var dependency in trace.Dependencies)pending.Enqueue(dependency);}
            return new(source.Id,compiled.FitHash,projection,range.DistanceMeters,range.MaximumMeters,range.RangeMultiplier,traces);
    }
}
