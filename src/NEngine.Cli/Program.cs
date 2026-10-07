using System.Text.Json;
using NEngine.Host;

if (args.Length == 1 && args[0] == "foundation-demo")
{
    var demo = FoundationDemo.Run();
    Console.WriteLine(JsonSerializer.Serialize(demo));
    return demo.Equal && demo.Value == 5 ? 0 : 1;
}
if (args.Length is 1 or 2 && args[0] == "combat-benchmark" && (args.Length == 1 || args[1] == "--smoke"))
    return CombatBenchmark.Run(Environment.CurrentDirectory, args.Length == 2);
Console.Error.WriteLine("Expected foundation-demo or combat-benchmark [--smoke].");
return 2;
