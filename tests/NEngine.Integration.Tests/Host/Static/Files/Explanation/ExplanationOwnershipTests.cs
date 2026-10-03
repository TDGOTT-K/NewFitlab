using NEngine.Host.Static;
using NEngine.Host.Static.Files;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;
using NEngine.Integration.Tests.NativeFitting.Graph;
using NEngine.Integration.Tests.NativeFitting.Input;
using Xunit;

namespace NEngine.Integration.Tests.Host.Static.Files.Explanation;

[Collection("T119Files")]
public sealed class ExplanationOwnershipTests
{
    [Fact]
    public async Task Non_ascii_space_paths_and_independent_outputs_keep_all_input_bytes_unchanged()
    {
        var data = NativeGraphFixture.Files(); data.Seal();
        var request = InstanceFixture.Bytes(EffectFixture.Request());
        NEngine.Admission.Static.StaticAttributeQuery[] roots = [new("ship", 37)];
        var expected = EveNativeStaticExplanation.ExplainInitialEvaluation(new(data.Admit()), request, [], roots);
        using var files = new FileFixture(data, request, [], roots);
        var before = files.Snapshot();
        var relocated = files.DirectoryPath + " 配装 输入";
        Directory.Move(files.DirectoryPath, relocated);
        try
        {
            var arguments = ExplanationFilesAssertions.Arguments(files);
            for (var i = 2; i < arguments.Length; i += 2)
                arguments[i] = relocated + arguments[i][files.DirectoryPath.Length..];
            var first = EveNativeStaticFiles.ExplainInitialEvaluation(arguments[2], arguments[4], arguments[6],
                arguments[8], arguments[10]);
            var second = EveNativeStaticFiles.ExplainInitialEvaluation(arguments[2], arguments[4], arguments[6],
                arguments[8], arguments[10]);
            ExplanationFilesAssertions.Output(expected, first.ExitCode, first.Output);
            ExplanationFilesAssertions.Output(expected, second.ExitCode, second.Output);
            Assert.NotSame(first.Output, second.Output);
            first.Output[0] = 0;
            ExplanationFilesAssertions.Output(expected, second.ExitCode, second.Output);
            var process = await FileFixture.Process(arguments);
            ExplanationFilesAssertions.Output(expected, process.ExitCode, process.Output);
            Assert.Equal(second.Output, process.Output);
        }
        finally { Directory.Move(relocated, files.DirectoryPath); }
        files.Unchanged(before);
    }
}
