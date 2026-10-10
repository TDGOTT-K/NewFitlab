using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.ClearScript.V8;
using NEngine.Scripting;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length == 1 && args[0] == "--native-probe")
{
    using var engine = new V8ScriptEngine();
    Console.WriteLine($"native_probe={engine.Evaluate("6 * 7")} clearscript=7.5.1");
    return 0;
}
if (args.Length == 1 && args[0] == "--limits-probe") return EngineBench.Probe() ? 0 : 1;
if (args.Length > 3 || (args.Length > 0 && args[0] is not ("--calibration" or "--reference")))
{
    Console.Error.WriteLine("Usage: ScriptBench [--calibration [referenceMs [otherUsedMs]] | --reference referenceMs]");
    return 2;
}
var measured = CpuCalibration.Measure();
var reference = args.Length > 1 ? double.Parse(args[1], CultureInfo.InvariantCulture) : CpuCalibration.ReferenceMs;
var speed = reference / measured;
Console.WriteLine($"os={RuntimeInformation.OSDescription} arch={RuntimeInformation.ProcessArchitecture} " +
    $"logical_cpus={Environment.ProcessorCount} clearscript=7.5.1 kernel_ms=not_measured");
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
return EngineBench.Run(speed);
