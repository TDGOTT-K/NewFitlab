using System.Text.Json.Nodes;
using NEngine.Integration.Tests.NativeFitting.ReloadReference;
using Xunit;

try
{
Assert.Equal(4, args.Length);
var root = Path.GetFullPath(args[0]);
var plan = args[1];
var identity = JsonNode.Parse(File.ReadAllBytes(Path.Combine(root, args[2])))!.AsObject();
var output = Path.Combine(root, args[3]);
ReloadRuntime.CheckInputs(root, plan, identity);
Assert.False(Directory.Exists(output));
Directory.CreateDirectory(output);
var before = ReloadRuntime.VerifyLoaded(root, identity, output);
ReloadObservation.Write(output, "runtime-before.json", before);
ReloadCapture.Run(Path.Combine(output, "cases"));
ReloadRuntime.CheckInputs(root, plan, identity);
// Verify the same PE/PDB associations and sources again without replacing the first proof's saved bytes.
var after = ReloadRuntime.VerifyLoaded(root, identity, Path.Combine(output, "after"));
ReloadObservation.Write(output, "runtime-after.json", after);
ReloadObservation.Write(output, "run.json", new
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
