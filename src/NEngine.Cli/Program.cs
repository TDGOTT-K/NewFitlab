using System.Text.Json;
using NEngine.Host;

if (args.Length != 1 || args[0] != "foundation-demo")
{
    Console.Error.WriteLine("Usage: NEngine.Cli foundation-demo (framework sample; no EVE simulation yet)");
    return 2;
}
var result = FoundationDemo.Run();
Console.WriteLine(JsonSerializer.Serialize(result));
return result.Equal && result.Value == 5 ? 0 : 1;
