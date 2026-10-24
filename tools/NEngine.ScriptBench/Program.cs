using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.ClearScript.V8;
using NEngine.Scripting;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length == 2 && args[0] == "--entry-pilot") return EntryPilot.Run(args[1]);
if (args.Length == 3 && args[0] == "--entry-compare") return EntryComparison.Run(args[1], args[2]);
if (args.Length == 3 && args[0] == "--projection-bench")
    return ProjectionBench.Run(args[1], args[2]);
if (args.Length == 3 && args[0] == "--observation-encoder-compare")
    return ObservationEncoderBench.Run(args[1], args[2]);
if (args.Length == 1 && args[0] == "--native-probe")
{
    using var engine = new V8ScriptEngine { MaxRuntimeStackUsage = (UIntPtr)(512 * 1024) };
    var answer = engine.Evaluate("6 * 7");
    engine.CollectGarbage(true); // Regression for upstream #718: stack-limit reset must survive GC.
    Console.WriteLine($"native_probe={answer} stack_limit_gc=pass " +
        $"clearscript={typeof(V8ScriptEngine).Assembly.GetName().Version}");
    return 0;
}
if (args.Length == 1 && args[0] == "--limits-probe") return EngineBench.Probe() ? 0 : 1;
if (args.Length == 1 && args[0] == "--scenario-tick-only") return ScenarioTickBench.Run();
if (args.Length == 2 && args[0] == "--fixed-work") return FixedWorkBench.Run(args[1]);
if (args.Length > 3 || (args.Length > 0 && args[0] is not ("--calibration" or "--reference")))
{
    Console.Error.WriteLine("Usage: ScriptBench [--calibration [referenceMs [otherUsedMs]] | --reference referenceMs]");
    return 2;
}
var measured = CpuCalibration.Measure();
var reference = args.Length > 1 ? double.Parse(args[1], CultureInfo.InvariantCulture) : CpuCalibration.ReferenceMs;
var speed = reference / measured;
Console.WriteLine($"os={RuntimeInformation.OSDescription} arch={RuntimeInformation.ProcessArchitecture} " +
    $"logical_cpus={Environment.ProcessorCount} " +
    $"clearscript={typeof(V8ScriptEngine).Assembly.GetName().Version} kernel_ms=not_measured");
Console.WriteLine($"calibration_iterations={CpuCalibration.Iterations} reference_ms={reference:F6} " +
    $"machine_ms={measured:F6} speed={speed:F6}");
var used = CalibrationBench.Run(speed);
if (args.Length > 2)
{
    var other = double.Parse(args[2], CultureInfo.InvariantCulture);
    var difference = Math.Abs(used - other) / other;
    Console.WriteLine($"two_machine_difference={difference:P3} threshold=20% pass={difference <= 0.20}");
    if (difference > 0.20) return 1;
}
if (args.Length > 0 && args[0] == "--calibration") return 0;
if (Environment.ProcessorCount < 8)
{
    Console.Error.WriteLine("The 8-worker reference gate must not run on a machine with fewer than 8 logical CPUs.");
    return 2;
}
var engineResult = EngineBench.Run(speed);
var scenarioResult = ScenarioTickBench.Run();
return engineResult == 0 && scenarioResult == 0 ? 0 : 1;
