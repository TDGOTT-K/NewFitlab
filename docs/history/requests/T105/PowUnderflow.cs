using System;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

internal static class PowUnderflow
{
    private static void Main(string[] args)
    {
        var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(args[0]);
        var pow = assembly.GetType("NEngine.Kernel.Determinism.DetMath")!.GetMethod("Pow")!
            .CreateDelegate<Func<double, double, double>>();
        var original = BitConverter.DoubleToUInt64Bits(Math.Pow(2.0, -1075.0));
        var patched = BitConverter.DoubleToUInt64Bits(pow(2.0, -1075.0));
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            input_x = "4000000000000000", input_y = "C090CC0000000000",
            original_crt_bits = original.ToString("X16"), patched_bits = patched.ToString("X16"),
            ulp = original >= patched ? original - patched : patched - original,
        }));
    }
}
