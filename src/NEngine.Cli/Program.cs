using System.Text.Json;
using NEngine.Host;
using NEngine.Data;
using NEngine.Host.Fitting;

if (args.Length == 2 && args[0] == "serve" && args[1] == "--stdio")
{
    Console.InputEncoding = System.Text.Encoding.UTF8;
    Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    var session = new FittingSession(StaticData.LoadDefault(Environment.CurrentDirectory));
    await new FittingRpcServer(session).RunAsync(Console.In, Console.Out);
    return 0;
}

if (args.Length == 1 && args[0] == "foundation-demo")
{
    var demo = FoundationDemo.Run();
    Console.WriteLine(JsonSerializer.Serialize(demo));
    return demo.Equal && demo.Value == 5 ? 0 : 1;
}
if (args.Length is 1 or 2 && args[0] == "combat-benchmark" && (args.Length == 1 || args[1] == "--smoke"))
    return CombatBenchmark.Run(Environment.CurrentDirectory, args.Length == 2);
Console.Error.WriteLine("Expected serve --stdio, foundation-demo or combat-benchmark [--smoke].");
return 2;
