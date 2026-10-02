using System.Text.Json;
using NEngine.Testing;

namespace NEngine.Integration.Tests.Boundary;

internal static class OracleBoundaryCapture
{
    // Explicit fixture generation, never called by a test and never substitutes for a comparison.
    public static string Capture(string root, string fixture)
    {
        var directory = Path.Combine(root, "tests", "fixtures", "boundary");
        var inputPath = Path.Combine(directory, fixture + ".input.json");
        var input = BoundaryFiles.Read<BoundaryInput>(inputPath);
        var adapter = new OracleBoundaryAdapter(input);
        var snapshots = input.BoundariesUs.Select(adapter.Advance).ToArray();
        foreach (var snapshot in snapshots) _ = snapshot.Project();
        var dll = Path.Combine(root, "oracle", "raw", "bin", "NEngine.Core.dll");
        var golden = new BoundaryGolden(input.Id, "d45e7547f6daba2a9d94707ac30d85b2e60b59c8",
            BoundarySourceContractTests.Sha256(inputPath), BoundarySourceContractTests.Sha256(dll), snapshots);
        var path = Path.Combine(directory, fixture + ".oracle.json");
        File.WriteAllText(path, JsonSerializer.Serialize(golden,
            new JsonSerializerOptions(BoundaryFiles.Json) { WriteIndented = false }) + "\n");
        return JsonSerializer.Serialize(new
        {
            fixture, boundaries = snapshots.Select(s => s.TimeUs),
            events = adapter.Simulation.Events.Select(e => new { e.TimeUs, e.Sequence, e.Kind, e.Reason }),
            inputSha256 = golden.InputSha256, expectedSha256 = BoundarySourceContractTests.Sha256(path)
        });
    }
}
