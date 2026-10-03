using NEngine.Host.Static;
using NEngine.Host.Static.Files;
using NEngine.Integration.Tests.Host.Static.Explanation.Output;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Explanation;

internal static class ExplanationFilesAssertions
{
    internal static EveNativeStaticFileResult Explain(FileFixture files)
        => EveNativeStaticFiles.ExplainInitialEvaluation(files.ManifestPath, files.DataRoot, files.BindingPath,
            files.RequestPath, files.QueriesPath);

    internal static string[] Arguments(FileFixture files)
    {
        var arguments = files.Arguments;
        arguments[0] = "native-static-explain";
        return arguments;
    }

    internal static void Output(EveNativeStaticExplanationResult expected, int code, byte[] bytes)
    {
        Assert.Equal(ExplanationOutputAssertions.Check(expected), bytes);
        Assert.Equal((byte)'{', bytes[0]); Assert.Equal((byte)'}', bytes[^1]);
        var success = expected.State == EveNativeStaticState.Evaluated
            && expected.Explanation!.Evaluation.Results.All(r => r.Status
                == NEngine.Admission.Static.StaticQueryStatus.Success);
        Assert.Equal(success ? 0 : 1, code);
    }

    internal static EveNativeStaticFileResult Parity(FileFixture files, int code, string stage, string category)
        => Parity([files.ManifestPath, files.DataRoot, files.BindingPath, files.RequestPath, files.QueriesPath],
            code, stage, category);

    internal static EveNativeStaticFileResult Parity(string[] paths, int code, string stage, string category)
    {
        var ordinary = EveNativeStaticFiles.Run(paths[0], paths[1], paths[2], paths[3], paths[4]);
        var explained = EveNativeStaticFiles.ExplainInitialEvaluation(paths[0], paths[1], paths[2], paths[3], paths[4]);
        using var error = FileFixture.Error(explained, code, stage, category);
        Assert.Equal(ordinary.ExitCode, explained.ExitCode);
        Assert.Equal(ordinary.Output, explained.Output);
        return explained;
    }
}
