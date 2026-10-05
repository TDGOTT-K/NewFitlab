using NEngine.Host.Static.Files;

namespace NEngine.Cli.NativeStatic;

internal static class NativeStaticCommand
{
    internal static EveNativeStaticFileResult Run(string[] args, bool explain = false, bool ordinary = false)
    {
        var names = new[] { "--manifest", "--data-root", "--binding", "--request", "--queries" };
        var values = new string?[names.Length];
        for (var i = 1; i < args.Length; i += 2)
        {
            var index = Array.IndexOf(names, args[i]);
            if (index < 0) return EveNativeStaticFiles.RejectArguments(args[i], "Unknown option.");
            if (values[index] is not null)
                return EveNativeStaticFiles.RejectArguments(args[i], "Duplicate option.");
            if (i + 1 == args.Length || string.IsNullOrWhiteSpace(args[i + 1])
                || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                return EveNativeStaticFiles.RejectArguments(args[i], "Missing explicit path.");
            values[index] = args[i + 1];
        }
        for (var i = 0; i < names.Length; i++)
            if (values[i] is null) return EveNativeStaticFiles.RejectArguments(names[i], "Missing required option.");
        if (ordinary) return explain
            ? EveNativeStaticFiles.ExplainOrdinaryInitialEvaluation(values[0]!, values[1]!, values[2]!,
                values[3]!, values[4]!)
            : EveNativeStaticFiles.RunOrdinary(values[0]!, values[1]!, values[2]!, values[3]!, values[4]!);
        return explain
            ? EveNativeStaticFiles.ExplainInitialEvaluation(values[0]!, values[1]!, values[2]!, values[3]!, values[4]!)
            : EveNativeStaticFiles.Run(values[0]!, values[1]!, values[2]!, values[3]!, values[4]!);
    }
}
