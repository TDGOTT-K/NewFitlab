using System.Text.Json;
using NEngine.Host;

if (args.Length == 1 && args[0] == "foundation-demo")
{
    var demo = FoundationDemo.Run();
    Console.WriteLine(JsonSerializer.Serialize(demo));
    return demo.Equal && demo.Value == 5 ? 0 : 1;
}
Console.Error.WriteLine("Expected foundation-demo.");
return 2;
