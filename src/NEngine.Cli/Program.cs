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
var result = args.Length > 0 && args[0] == "native-static" ? NativeStaticCommand.Run(args)
    : EveNativeStaticFiles.RejectArguments("command", "Expected native-static or foundation-demo.");
using var stdout = Console.OpenStandardOutput();
stdout.Write(result.Output);
return result.ExitCode;
