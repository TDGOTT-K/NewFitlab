using NEngine.Admission.NativeFitting;
using NEngine.Admission.Static;

namespace NEngine.Host.Static;

/// <summary>Automatic effects over the existing read-only service and its original result types.</summary>
public static class EveOrdinaryStaticService
{
    public static EveNativeStaticResult EvaluateOrdinary(this EveNativeStaticService service,
        ReadOnlyMemory<byte> requestJson, IReadOnlyList<StaticAttributeQuery> orderedQueries)
    {
        var (instances, application, graph) = Prepare(service, requestJson, orderedQueries);
        return new(instances, graph, graph?.Query?.Evaluate(), application);
    }

    public static EveNativeStaticExplanationResult ExplainOrdinaryInitialEvaluation(this EveNativeStaticService service,
        ReadOnlyMemory<byte> requestJson, IReadOnlyList<StaticAttributeQuery> orderedQueries)
    {
        var (instances, application, graph) = Prepare(service, requestJson, orderedQueries);
        return new(instances, graph, graph?.Query?.ExplainInitialEvaluation(), application);
    }

    private static (EveFitInstanceResult Instances, EveOrdinaryEffectResult? Application,
        EveNativeGraphAdmissionResult? Graph) Prepare(EveNativeStaticService service,
        ReadOnlyMemory<byte> requestJson, IReadOnlyList<StaticAttributeQuery> orderedQueries)
    {
        var instances = EveFitInstanceAdmission.Compile(requestJson, service.Data);
        if (!instances.Succeeded) return (instances, null, null);
        var application = EveOrdinaryEffectApplication.CompileWithInstallation(instances.Plan!, service.Data);
        if (!application.Succeeded) return (instances, application, null);
        var graph = EveNativeGraphAdmission.CompileExpanded(instances.Plan!, service.Data,
            application.Plan!.Expansions, orderedQueries);
        return (instances, application, graph);
    }
}
