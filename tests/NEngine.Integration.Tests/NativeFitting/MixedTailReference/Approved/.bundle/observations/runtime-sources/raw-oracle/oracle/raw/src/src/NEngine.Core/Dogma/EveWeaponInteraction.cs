using NEngine.Core.Data;
using NEngine.Core.Fitting;

namespace NEngine.Core.Dogma;

public sealed record EveWeaponInteractionRequest
{
    public required EveFitRequest Target { get; init; }
    public required List<EveEwarEmitter> RemoteTrackingSources { get; init; }
    public required List<EveEwarEmitter> DisruptionSources { get; init; }
}

public sealed record EveWeaponInteractionResult(EveDataBinding Data,string TargetFitHash,string TargetGraphHash,string OverlayGraphHash,
    bool AssistanceAllowed,double AssistanceMultiplier,bool OffensiveModifiersAllowed,double DisruptionMultiplier,
    IReadOnlyDictionary<string,TurretProjection> BaseTurrets,IReadOnlyDictionary<string,TurretProjection> Turrets,
    IReadOnlyDictionary<string,EveDisruptedMissile> BaseMissiles,IReadOnlyDictionary<string,EveDisruptedMissile> Missiles,
    IReadOnlyList<EveRemoteTrackingOverlay> RemoteTrackingSources,IReadOnlyList<EveWeaponDisruptionOverlay> DisruptionSources,
    IReadOnlyDictionary<string,DogmaTrace> Traces)
{
    public string RuleVersion=>EveWeaponInteraction.RuleVersion;
    public string Scope=>"fixed_online_weapon_interaction_potential_before_locking_payment_firing_and_movement";
    public bool FullCombatSupported=>false;
}

/// <summary>Two incoming source families bind to one target graph before native stacking and bounds.</summary>
public static class EveWeaponInteraction
{
    public const string RuleVersion="compiled-weapon-interaction-overlay-v1";

    public static EveWeaponInteractionResult Analyze(SdeStore store,EveWeaponInteractionRequest input)
    {
        if(input is null||input.Target is null||input.RemoteTrackingSources is null||input.DisruptionSources is null
            ||input.RemoteTrackingSources.Count+input.DisruptionSources.Count>64
            ||input.RemoteTrackingSources.Concat(input.DisruptionSources).Any(s=>s is null||s.Fit is null||string.IsNullOrEmpty(s.ModuleId)
                ||!double.IsFinite(s.DistanceMeters)||s.DistanceMeters is <0 or >1e9)
            ||input.RemoteTrackingSources.Concat(input.DisruptionSources).Select(s=>s.Id).Distinct(StringComparer.Ordinal).Count()
                !=input.RemoteTrackingSources.Count+input.DisruptionSources.Count)
            throw new EngineException("EVE_WEAPON_INTERACTION_INPUT","Complete target and up to64 unique bounded source geometries required across both families.");
        var request=Wire.Clone(input);var calculator=new EveFitting(store);var target=calculator.Compile(request.Target);var graph=target.CopyGraph();
        return Apply(store,calculator,request.Target,graph,target.Source,target.FitHash,request.RemoteTrackingSources,request.DisruptionSources);
    }

    internal static EveWeaponInteractionResult Apply(SdeStore store,EveFitting calculator,EveFitRequest fit,DogmaGraph graph,EveDataBinding data,string fitHash,IReadOnlyList<EveEwarEmitter> remoteSources,IReadOnlyList<EveEwarEmitter> disruptionSources)
    {
        var targetGraphHash=Wire.Hash(graph);
        var online=fit.Items.Where(i=>i.Online).Select(i=>"module."+i.Id).ToHashSet(StringComparer.Ordinal);
        var turrets=graph.Items.Where(i=>i.CategoryId==7&&i.RequiredSkills.ContainsKey(3300)&&online.Contains(i.Id)).OrderBy(i=>i.Id,StringComparer.Ordinal).ToArray();
        var missiles=EveSemanticTargets.MountedMissiles(graph,"ship",3319).Where(i=>online.Contains(i.OtherId!)).ToArray();
        var baseline=new DogmaEvaluator(graph);
        var baseGuns=EveWeaponDisruptionInteraction.Guns(baseline,turrets);
        var baseMissiles=EveWeaponDisruptionInteraction.Charges(baseline,missiles);
        var remote=new List<EveRemoteTrackingOverlay>();var disruption=new List<EveWeaponDisruptionOverlay>();
        foreach(var source in remoteSources.OrderBy(s=>s.Id,StringComparer.Ordinal)){
            FittingCompiler.CheckId(source.Id);
            remote.Add(EveRemoteTrackingInteraction.Bind(store,calculator,graph,turrets,source));
        }
        foreach(var source in disruptionSources.OrderBy(s=>s.Id,StringComparer.Ordinal)){
            FittingCompiler.CheckId(source.Id);
            disruption.Add(EveWeaponDisruptionInteraction.Bind(calculator,graph,turrets,missiles,source));
        }
        var evaluator=new DogmaEvaluator(graph);
        var blocked=evaluator.Evaluate("ship",854);var assistance=evaluator.Evaluate("ship",2135);
        if(blocked.UnitId!=137||blocked.Value is not(0 or 1)||assistance.UnitId!=108||!double.IsFinite(assistance.Value)||assistance.Value is <0 or >1)
            throw new EngineException("EVE_WEAPON_INTERACTION_RECEIVER","Binary assistance permission and sourced multiplier in[0,1] required.");
        var immunity=evaluator.Evaluate("ship",872);
        if(immunity.UnitId is not null||immunity.Value is not(0 or 1))
            throw new EngineException("EVE_WEAPON_INTERACTION_RECEIVER","Binary offensive immunity required.");
        var hostile=EveDisruption.Receiver(evaluator);
        return new(data,fitHash,targetGraphHash,Wire.Hash(graph),blocked.Value==0,assistance.Value,immunity.Value==0,hostile,
            baseGuns,EveWeaponDisruptionInteraction.Guns(evaluator,turrets),baseMissiles,EveWeaponDisruptionInteraction.Charges(evaluator,missiles),
            remote,disruption,evaluator.Traces());
    }
}
