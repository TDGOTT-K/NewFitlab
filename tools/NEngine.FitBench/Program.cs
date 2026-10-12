using System.Globalization;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Host;

// Internal performance probe, not the product CLI. No runtime settings are changed.
var data = StaticData.LoadDefault(Environment.CurrentDirectory);
var parsed = Eft.Parse(data, Console.In.ReadToEnd(), SkillProfile.AllFive);
if (parsed.Errors.Count != 0)
{
    foreach (var error in parsed.Errors) Console.Error.WriteLine(error);
    return 1;
}
var first = FitBenchmark.MeasureFirst(data, parsed.Fit!);
Console.WriteLine(first.ToString("F6", CultureInfo.InvariantCulture));
if (args is ["steady"])
{
    var steady = FitBenchmark.Measure(data, parsed.Fit!);
    Console.WriteLine(FormattableString.Invariant(
        $"steady mean={steady.TrimmedMeanMilliseconds:F6} max={steady.RetainedMaximumMilliseconds:F6} ms"));
    return steady.Passed ? 0 : 1;
}
return 0;
