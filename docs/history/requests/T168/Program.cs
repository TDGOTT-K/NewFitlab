using System.Text.Json.Nodes;
using NEngine.Integration.Tests.NativeFitting.MixedTailReference;
using Xunit;

try
{
if (args.Length == 2 && args[0] == "export-inputs")
{
    var directory = Path.Combine(Path.GetFullPath(args[1]), "docs/requests/T168/inputs");
    Assert.False(Directory.Exists(directory));
    Directory.CreateDirectory(directory);
    foreach (var c in MixedTailCases.All)
        File.WriteAllBytes(Path.Combine(directory, c.Id + ".json"), MixedTailCases.Input(c));
    return 0;
}
Assert.Equal(4, args.Length);
var root = Path.GetFullPath(args[0]);
var plan = args[1];
var identity = JsonNode.Parse(File.ReadAllBytes(Path.Combine(root, args[2])))!.AsObject();
var output = Path.Combine(root, args[3]);
MixedTailRuntime.CheckInputs(root, plan, identity);
Assert.False(Directory.Exists(output));
Directory.CreateDirectory(output);
var before = MixedTailRuntime.VerifyLoaded(root, identity, output);
MixedTailObservation.Write(output, "runtime-before.json", before);
MixedTailCapture.Run(Path.Combine(output, "cases"));
MixedTailRuntime.CheckInputs(root, plan, identity);
// Verify the same PE/PDB associations and sources again without replacing the first proof's saved bytes.
var after = MixedTailRuntime.VerifyLoaded(root, identity, Path.Combine(output, "after"));
MixedTailObservation.Write(output, "runtime-after.json", after);
MixedTailObservation.Write(output, "run.json", new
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
