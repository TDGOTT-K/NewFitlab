using System.Text.Json;
using NEngine.Admission.Static;
using NEngine.Host.Static;
using NEngine.Host.Static.Files;
using NEngine.Host.Static.Output;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.Host.Static.Ordinary.Output;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Ordinary;

internal static class OrdinaryFileChecks
{
    internal static FileFixture Create(StaticDataFixture data, byte[] input,
        IReadOnlyList<StaticAttributeQuery> queries)
    {
        var files = new FileFixture(data, input, [], []);
        Control(files, queries);
        return files;
    }

    internal static void Control(FileFixture files, IReadOnlyList<StaticAttributeQuery> queries)
        => File.WriteAllBytes(files.QueriesPath, JsonSerializer.SerializeToUtf8Bytes(new
        {
            queries = queries.Select(q => new
            { itemId = q.ItemId, attributeId = q.AttributeId, allowDeclaredDefault = q.AllowDeclaredDefault })
        }));

    internal static EveNativeStaticFileResult Run(FileFixture files, bool explain, string? dataRoot = null)
        => explain ? EveNativeStaticFiles.ExplainOrdinaryInitialEvaluation(files.ManifestPath,
            dataRoot ?? files.DataRoot, files.BindingPath, files.RequestPath, files.QueriesPath)
            : EveNativeStaticFiles.RunOrdinary(files.ManifestPath, dataRoot ?? files.DataRoot,
                files.BindingPath, files.RequestPath, files.QueriesPath);

    internal static string[] Arguments(FileFixture files, bool explain)
    {
        var args = files.Arguments;
        args[0] = explain ? "native-static-ordinary-explain" : "native-static-ordinary";
        return args;
    }

    internal static OutputRun Check(StaticDataFixture data, byte[] input,
        IReadOnlyList<StaticAttributeQuery> queries, FileFixture files)
    {
        var service = new EveNativeStaticService(data.Admit());
        var run = new OutputRun(service.EvaluateOrdinary(input, queries),
            service.ExplainOrdinaryInitialEvaluation(input, queries));
        OutputModelAssertions.Check(run);
        var before = files.Snapshot();
        CheckBytes(Run(files, false), run, false);
        CheckBytes(Run(files, true), run, true);
        files.Unchanged(before);
        return run;
    }

    internal static void CheckBytes(EveNativeStaticFileResult actual, OutputRun run, bool explain)
        => CheckBytes(actual.ExitCode, actual.Output, run, explain);

    internal static void CheckBytes(int exit, byte[] bytes, OutputRun run, bool explain)
    {
        var state = explain ? run.Explanation.State : run.Value.State;
        var evaluation = explain ? run.Explanation.Explanation?.Evaluation : run.Value.Evaluation;
        var success = state == EveNativeStaticState.Evaluated
            && evaluation!.Results.All(r => r.Status == StaticQueryStatus.Success);
        Assert.Equal(success ? 0 : 1, exit);
        Assert.Equal(explain ? EveOrdinaryStaticExplanationOutput.Serialize(run.Explanation)
            : EveOrdinaryStaticOutput.Serialize(run.Value), bytes);
        Assert.Equal((byte)'{', bytes[0]); Assert.Equal((byte)'}', bytes[^1]);
    }

    internal static EveNativeStaticFileResult ErrorParity(FileFixture files, int code, string stage,
        string category, bool legacy = true)
    {
        var before = files.Snapshot();
        var value = Run(files, false); var explanation = Run(files, true);
        using var error = FileFixture.Error(value, code, stage, category);
        Assert.Equal(value.ExitCode, explanation.ExitCode); Assert.Equal(value.Output, explanation.Output);
        if (legacy)
        {
            var original = files.Run();
            Assert.Equal(original.ExitCode, value.ExitCode); Assert.Equal(original.Output, value.Output);
        }
        files.Unchanged(before);
        return value;
    }
}
