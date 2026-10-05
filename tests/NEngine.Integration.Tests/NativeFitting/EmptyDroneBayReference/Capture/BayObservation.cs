using System.Text;
using NEngine.Core;
using NEngine.Core.Data;
using NEngine.Core.Dogma;

namespace NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference;

internal static class BayObservation
{
    internal static object Observe(SdeStore store, byte[] input)
    {
        EveFitAnalysis? analysis = null;
        object? analyzeFailure = null;
        object? compiled = null;
        EveFitAnalysis? compileAnalysis = null;
        object? compileFailure = null;
        EveCompiledFit? fit = null;
        var text = Encoding.UTF8.GetString(input);
        try
        {
            var engine = new EveFitting(store, useAnalysisCache: false);
            analysis = engine.Analyze(Wire.Parse<EveFitRequest>(text));
        }
        catch (EngineException error) { analyzeFailure = Failure(error); }
        catch (OverflowException error) { analyzeFailure = Failure(error); }
        // Compile is always a separate engine/request, including when Analyze has thrown.
        try
        {
            var engine = new EveFitting(store, useAnalysisCache: false);
            fit = engine.Compile(Wire.Parse<EveFitRequest>(text));
        }
        catch (EngineException error) { compileFailure = Failure(error); }
        catch (OverflowException error) { compileFailure = Failure(error); }
        // Projection faults are unexpected capture failures, not fabricated public Compile exceptions.
        if (fit is not null)
        {
            compileAnalysis = fit.Analysis;
            compiled = new
            {
                fit.Source, fit.GraphHash, fit.FitHash, Analysis = compileAnalysis,
                ExportGraph = fit.ExportGraph(), EvaluateBase = fit.EvaluateBase(),
            };
        }
        return new
        {
            Analysis = analysis, AnalyzeFailure = analyzeFailure, Compile = compiled,
            CompileAnalysis = compileAnalysis, CompileFailure = compileFailure,
            PublicAnalyzeExecuted = true, PublicCompileExecuted = true, AnalysisCacheEnabled = false,
        };
    }

    private static object Failure(Exception error)
    {
        var engine = error as EngineException;
        return new
        {
            ThrowType = error.GetType().FullName, ThrowMessage = error.Message,
            EngineFailure = engine is null ? null : new { engine.Code, engine.Message, engine.Details, engine.Issues },
            Code = engine?.Code, Message = error.Message, Details = engine?.Details, Issues = engine?.Issues,
        };
    }
}
