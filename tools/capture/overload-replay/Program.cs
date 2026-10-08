using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Attributes;

// dotnet run --project tools/capture/overload-replay -c Release -- <repository root> [replay output directory]
// Cold diagnostic only: the edges and replay come directly from the compiled attribute program.
var root = Path.GetFullPath(args[0]);
var diagnostic = Path.Combine(root, "cases/diagnostics/93");
var data = StaticData.LoadDefault(root);
var options = new JsonSerializerOptions { WriteIndented = true };
options.Converters.Add(new JsonStringEnumConverter());
var output = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root, "artifacts/repair-stacking-replay");
Directory.CreateDirectory(output);
using var git = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("git", "rev-parse HEAD")
{ WorkingDirectory = root, RedirectStandardOutput = true, UseShellExecute = false })!;
var engineCommit = git.StandardOutput.ReadToEnd().Trim();
git.WaitForExit();
foreach (var file in Directory.GetFiles(Path.Combine(diagnostic, "cases/fits"), "*.json").Order())
{
    using var document = JsonDocument.Parse(File.ReadAllText(file));
    var input = document.RootElement;
    var parsed = Eft.Parse(data, input.GetProperty("eft").GetString()!, SkillProfile.AllFive);
    var states = input.GetProperty("states").EnumerateObject().ToDictionary(p => p.Name,
        p => Enum.Parse<ModuleState>(p.Value.GetString()!, true));
    var fitInput = parsed.Fit! with
    {
        Modules = parsed.Fit!.Modules.Select(m => states.TryGetValue(FitInput.Path(m), out var state)
            ? m with { State = state } : m).ToArray(),
    };
    var fit = FitCompiler.Compile(data, fitInput);
    var result = fit.Evaluate();
    var replay = AttributeEvaluationReplay.ReplayInitialEvaluation(fit.Program!);
    OverloadVerdict.Verify(diagnostic, Path.GetFileNameWithoutExtension(file), data, fitInput, fit, replay);
    var slots = fit.Slots.OrderBy(s => s.Value).Select(s => new
    {
        slot = s.Value, item = fit.Items[s.Key.Item].Path, type = fit.Items[s.Key.Item].TypeId,
        attribute = s.Key.Attribute, definition = fit.Program!.Slot(s.Value),
    });
    var edges = fit.Edges.Select(e => new
    {
        e.Id, e.Operation, e.Source, e.Target, e.Formula,
        sourcePath = fit.Items[e.SourceItem].Path, sourceType = fit.Items[e.SourceItem].TypeId, e.EffectId,
        penalized = e.Penalized ?? StackingRules.Penalized(fit.Items[e.SourceItem], e.Operation),
        penaltyGroup = e.PenaltyGroup ?? StackingRules.Group(e.Operation),
    });
    var value = new
    {
        engineCommit,
        data.Build, data.SourceSha256, result.Items, result.Stats, result.Issues,
        slots, edges, replay.Events, replay.Slots,
    };
    File.WriteAllText(Path.Combine(output, Path.GetFileName(file)), JsonSerializer.Serialize(value, options) + "\n");
}
Console.WriteLine("#93 verdict PASS: four genuine capture comparisons; " +
    "canonical amount ranks/order; independent duration.");
