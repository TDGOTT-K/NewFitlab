using System.Text.Json;
using NEngine.Host;
using NEngine.Host.Static.Files;
using NEngine.Cli.NativeStatic;

if (args.Length == 1 && args[0] == "foundation-demo")
{
    var demo = FoundationDemo.Run();
    Console.WriteLine(JsonSerializer.Serialize(demo));
    return demo.Equal && demo.Value == 5 ? 0 : 1;
}
var result = args.Length > 0 && args[0] is "native-static" or "native-static-explain"
    or "native-static-ordinary" or "native-static-ordinary-explain"
    ? NativeStaticCommand.Run(args, args[0] is "native-static-explain" or "native-static-ordinary-explain",
        args[0] is "native-static-ordinary" or "native-static-ordinary-explain")
    : EveNativeStaticFiles.RejectArguments("command",
        "Expected native-static, native-static-explain, native-static-ordinary, "
        + "native-static-ordinary-explain or foundation-demo.");
using var stdout = Console.OpenStandardOutput();
stdout.Write(result.Output);
return result.ExitCode;
