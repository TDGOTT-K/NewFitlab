using System.Security.Cryptography;
using System.Text.Json;
using EngineException = NEngine.Core.EngineException;
using NEngine.Core.Dogma;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

var root = Path.GetFullPath(args[0]);
var ids = Enumerable.Range(1, 129).ToArray();
var native = new AttributeGraph(ids.Select(i => new AttributeDefinition(i, 1, true)).ToArray(),
    [new("probe", ids.ToDictionary(i => i, _ => 1d))],
    ids.Skip(1).Select(i => new AttributeModifier("edge" + i, new("probe", i - 1),
        new("probe", i), (ModifierOperation)7)).ToArray());
var raw = new DogmaGraph
{
    Definitions = ids.ToDictionary(i => i, i => new DogmaAttribute(i, "attribute" + i, null, 1, true)),
    Items = [new() { Id = "probe", OwnerId = "probe", ShipId = "probe",
        Attributes = ids.ToDictionary(i => i, _ => new DogmaValue(1, "explicit")) }],
    Modifiers = ids.Skip(1).Select(i => new DogmaModifier("edge" + i, "probe", i - 1,
        "probe", i, 7, false, 1)).ToList(),
};
object Original(bool primed)
{
    var evaluator = new DogmaEvaluator(raw);
    try
    {
        if (primed) evaluator.Evaluate("probe", 1);
        var result = evaluator.Evaluate("probe", 129);
        return new { Accepted = true, Bits = (long?)BitConverter.DoubleToInt64Bits(result.Value),
            Code = (string?)null, Location = (string?)null };
    }
    catch (EngineException error)
    {
        return new { Accepted = false, Bits = (long?)null, Code = error.Code, Location = error.Message };
    }
}
object Native(bool primed)
{
    var roots = primed ? new AttributeKey[] { new("probe", 1), new("probe", 129) }
        : new AttributeKey[] { new("probe", 129) };
    var result = DogmaProgramCompiler.CompilePrefix(native, roots);
    return new { result.StoppedRootIndex, Error = result.Error.ToString(), result.Location,
        AcceptedRoots = result.Value?.RootCount,
        Bits = result.StoppedRootIndex < 0
            ? (long?)BitConverter.DoubleToInt64Bits(result.Value!.CreateState().Get(
                result.Value.RootSlot(result.Value.RootCount - 1))) : null };
}
string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
var outcome = new
{
    ObservedMain = args[1], Scenario = "129-node assignment chain; optional prefix reads leaf probe/1",
    FrozenCommit = "d45e7547f6daba2a9d94707ac30d85b2e60b59c8",
    RawCoreSha256 = Hash(Path.Combine(root, "oracle/raw/bin/NEngine.Core.dll")),
    LoadedCoreSha256 = Hash(typeof(DogmaEvaluator).Assembly.Location),
    NativeDogmaSha256 = Hash(typeof(DogmaProgramCompiler).Assembly.Location),
    NativeKernelSha256 = Hash(typeof(ModifierOperation).Assembly.Location),
    RootClosureSha256 = Hash(Path.Combine(root, "src/NEngine.Dogma/RootClosure.cs")),
    RawUnprimed = Original(false), RawPrimed = Original(true),
    NativeUnprimed = Native(false), NativePrimed = Native(true),
};
Console.WriteLine(JsonSerializer.Serialize(outcome, new JsonSerializerOptions { WriteIndented = true }));
