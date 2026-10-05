using NEngine.Admission.EveStaticData;
using NEngine.Admission.Static;
using NEngine.Host.Static.Output;

namespace NEngine.Host.Static.Files;

public sealed class EveNativeStaticFileResult
{
    internal EveNativeStaticFileResult(int exitCode, byte[] output) { ExitCode = exitCode; Output = output; }
    public int ExitCode { get; }
    public byte[] Output { get; }
}

/// <summary>Cold local input workflow. Inputs must remain stable during each call.</summary>
public static class EveNativeStaticFiles
{
    public static EveNativeStaticFileResult RejectArguments(string field, string detail)
        => FileErrors.Create(2, "Argument", "Argument", field: field, detail: detail);

    public static EveNativeStaticFileResult Run(string manifestPath, string dataRoot, string bindingPath,
        string requestPath, string queriesPath)
        => RunCore(manifestPath, dataRoot, bindingPath, requestPath, queriesPath, false);

    public static EveNativeStaticFileResult ExplainInitialEvaluation(string manifestPath, string dataRoot,
        string bindingPath, string requestPath, string queriesPath)
        => RunCore(manifestPath, dataRoot, bindingPath, requestPath, queriesPath, true);

    public static EveNativeStaticFileResult RunOrdinary(string manifestPath, string dataRoot, string bindingPath,
        string requestPath, string queriesPath)
        => RunCore(manifestPath, dataRoot, bindingPath, requestPath, queriesPath, false, true);

    public static EveNativeStaticFileResult ExplainOrdinaryInitialEvaluation(string manifestPath, string dataRoot,
        string bindingPath, string requestPath, string queriesPath)
        => RunCore(manifestPath, dataRoot, bindingPath, requestPath, queriesPath, true, true);

    private static EveNativeStaticFileResult RunCore(string manifestPath, string dataRoot, string bindingPath,
        string requestPath, string queriesPath, bool explain, bool ordinary = false)
    {
        var arguments = new[] { manifestPath, dataRoot, bindingPath, requestPath, queriesPath };
        var fields = new[] { "manifest", "data-root", "binding", "request", "queries" };
        for (var i = 0; i < arguments.Length; i++)
            if (string.IsNullOrWhiteSpace(arguments[i])) return RejectArguments(fields[i], "Required explicit path.");

        AdmittedEveStaticData data;
        byte[] request;
        FileQueries control;
        try
        {
            var binding = FileProtocol.Binding(FileInputs.Read(bindingPath), bindingPath);
            var manifest = FileInputs.Read(manifestPath);
            var paths = FileProtocol.Paths(manifest, manifestPath);
            var files = FileInputs.Data(dataRoot, paths);
            var admitted = EveStaticDataAdmission.Compile(manifest, files, binding);
            if (!admitted.Succeeded) return FileErrors.Data(admitted.Error!);
            data = admitted.Data!;
            request = FileInputs.Read(requestPath);
            var queries = FileInputs.Read(queriesPath);
            control = ordinary ? FileProtocol.OrdinaryQueries(queries, queriesPath)
                : FileProtocol.Queries(queries, queriesPath);
        }
        catch (FileInputException ex) { return ex.Result; }

        // Internal service and numeric faults are outside the external-file exception boundary.
        var service = new EveNativeStaticService(data);
        if (explain)
        {
            var explanation = ordinary ? service.ExplainOrdinaryInitialEvaluation(request, control.Queries)
                : EveNativeStaticExplanation.ExplainInitialEvaluation(service, request,
                    control.Selections, control.Queries);
            var explainedSuccess = explanation.State == EveNativeStaticState.Evaluated
                && explanation.Explanation!.Evaluation.Results.All(r => r.Status == StaticQueryStatus.Success);
            return new(explainedSuccess ? 0 : 1, ordinary
                ? EveOrdinaryStaticExplanationOutput.Serialize(explanation)
                : EveNativeStaticExplanationOutput.Serialize(explanation));
        }
        var result = ordinary ? service.EvaluateOrdinary(request, control.Queries)
            : service.Evaluate(request, control.Selections, control.Queries);
        var success = result.State == EveNativeStaticState.Evaluated
            && result.Evaluation!.Results.All(r => r.Status == StaticQueryStatus.Success);
        return new(success ? 0 : 1, ordinary ? EveOrdinaryStaticOutput.Serialize(result)
            : EveNativeStaticOutput.Serialize(result));
    }
}
