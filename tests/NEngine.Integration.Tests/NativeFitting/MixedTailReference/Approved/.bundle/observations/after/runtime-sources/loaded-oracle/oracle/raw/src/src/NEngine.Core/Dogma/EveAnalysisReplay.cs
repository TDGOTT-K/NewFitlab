using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

public sealed record EveAnalysisDocument
{
    public required int SchemaVersion { get; init; }
    public required string Policy { get; init; }
    public required string EngineVersion { get; init; }
    public required EveDataBinding Source { get; init; }
    public required EveFitRequest Fit { get; init; }
    public required EveMetricContext Context { get; init; }
    public required string FitHash { get; init; }
    public required string ContextHash { get; init; }
    public required string AnalysisHash { get; init; }
    public required string DocumentHash { get; init; }
}
public sealed record EveAnalysisReplayResult(string DocumentHash,string AnalysisHash,bool MatchesExpected,EveFitAnalysis Analysis);

/// <summary>Portable, source-bound static analysis input. Does not mutate fitting editor state.</summary>
public static class EveAnalysisReplay
{
    public const string Policy="eve-static-analysis-replay-v1";
    private static EveDataBinding Binding(SdeStore store)=>new(store.Manifest.Source.BuildNumber,store.Manifest.Source.Sha256,store.Manifest.IndexSha256,EveFitting.RuleVersion);
    private static string Identity(EveAnalysisDocument d)=>Wire.Hash(new{d.SchemaVersion,d.Policy,d.EngineVersion,d.Source,d.FitHash,d.ContextHash,d.AnalysisHash});
    public static EveAnalysisDocument Export(SdeStore store,EveFitRequest fit,EveMetricContext? context=null){
        if(fit is null)throw new EngineException("ANALYSIS_REPLAY_INPUT","A fitting is required.");
        var input=Wire.Clone(fit);var query=Wire.Clone(context??new EveMetricContext());
        if(query.IncomingDamage is null)throw new EngineException("ANALYSIS_REPLAY_INPUT","Incoming damage weights must not be null.");
        var analysis=new EveFitting(store).Analyze(input,query);
        // Preserve authored weights and nulls. Repeated normalization can introduce floating-point drift.
        var document=new EveAnalysisDocument{SchemaVersion=1,Policy=Policy,EngineVersion=Simulation.EngineVersion,Source=Binding(store),
            Fit=input,Context=query,FitHash=Wire.Hash(input),ContextHash=Wire.Hash(query),AnalysisHash=Wire.Hash(analysis),DocumentHash=""};
        return document with{DocumentHash=Identity(document)};
    }
    public static EveAnalysisReplayResult Replay(SdeStore store,EveAnalysisDocument document){
        if(document is null||document.SchemaVersion!=1||document.Policy!=Policy||document.Fit is null||document.Context is null||document.Source is null)
            throw new EngineException("ANALYSIS_REPLAY_DOCUMENT","A complete supported analysis document is required.");
        if(document.EngineVersion!=Simulation.EngineVersion)throw new EngineException("ANALYSIS_REPLAY_VERSION","Replay requires the recorded engine version; no automatic migration.");
        if(document.Source!=Binding(store))throw new EngineException("ANALYSIS_REPLAY_SOURCE","Replay requires the recorded dataset, index and static rule.");
        var copy=Wire.Clone(document);
        if(copy.FitHash!=Wire.Hash(copy.Fit)||copy.ContextHash!=Wire.Hash(copy.Context)||copy.DocumentHash!=Identity(copy))
            throw new EngineException("ANALYSIS_REPLAY_INTEGRITY","Analysis document content or identity has changed.");
        if(copy.Context.IncomingDamage is null)throw new EngineException("ANALYSIS_REPLAY_INPUT","Incoming damage weights must not be null.");
        var analysis=new EveFitting(store).Analyze(copy.Fit,copy.Context);var actual=Wire.Hash(analysis);
        if(actual!=copy.AnalysisHash)throw new EngineException("ANALYSIS_REPLAY_RESULT","Recomputed analysis differs from the recorded expected result.");
        return new(copy.DocumentHash,actual,true,analysis);
    }
}
