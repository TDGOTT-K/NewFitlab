using System.Text.Json.Nodes;
using NEngine.Integration.Tests.NativeFitting.EmptyDroneBayReference;
using Xunit;

try
{
    if (args.Length == 3 && args[0] == "--provenance")
    {
        BayBuildProof.Run(Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
        return 0;
    }
    Assert.Equal(4, args.Length);
    var root = Path.GetFullPath(args[0]);
    var identity = JsonNode.Parse(File.ReadAllBytes(Path.Combine(root, args[2])))!.AsObject();
    var output = Path.Combine(root, args[3]);
    Assert.False(Directory.Exists(output));
    Directory.CreateDirectory(output);
    BayRuntime.CheckInputs(root, args[1], identity);
    using var runtime = new BayRuntime(root, identity);
    BayJson.Write(output, "runtime-before.json", runtime.Verify(Path.Combine(output, "before")));
    BayCapture.Run(Path.Combine(output, "cases"));
    BayRuntime.CheckInputs(root, args[1], identity);
    BayJson.Write(output, "runtime-after.json", runtime.Verify(Path.Combine(output, "after")));
    BayJson.Write(output, "assembly-loads.json", runtime.Loads);
    BayJson.Write(output, "artifact-index.json", BayCapture.Index(output));
    BayJson.Write(output, "run.json", new
    {
        format = 1, identity,
        command = new[] { Environment.ProcessPath! }.Concat(Environment.GetCommandLineArgs()).ToArray(),
        exit_code = 0, runtime_verified_by_capture = true,
    });
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error);
    return 1;
}
