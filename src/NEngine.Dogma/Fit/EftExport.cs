using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

public static partial class Eft
{
    /// <summary>Export fitting configuration, including ordered cargo and complete mutation rolls.
    /// Active/overload states, deployed counts and skills are not represented by standard EFT.</summary>
    public static string Export(StaticData data, FitInput fit, string name = "Exported fit")
    {
        var text = new StringBuilder($"[{data.Name(data.Type(fit.HullTypeId))}, {name}]");
        var blocks = new List<FitMutation>();
        var rackNames = new[] { "Low", "Med", "High", "Rig", "Subsystem" };
        for (var r = 0; r < rackNames.Length; r++)
        {
            var modules = new List<FitModule>();
            foreach (var module in fit.Modules) if ((int)module.Rack == r) modules.Add(module);
            if (modules.Count == 0) continue;
            modules.Sort(static (a, b) => a.Index.CompareTo(b.Index));
            text.Append("\n\n");
            var next = 0;
            foreach (var module in modules)
            {
                while (next < module.Index)
                {
                    text.Append(CultureInfo.InvariantCulture, $"[Empty {rackNames[r]} slot]\n");
                    next++;
                }
                text.Append(data.Name(data.Type(module.Mutation?.BaseTypeId ?? module.TypeId)));
                if (module.ChargeTypeId is { } charge) text.Append(", ").Append(data.Name(data.Type(charge)));
                if (module.State == ModuleState.Offline) text.Append(" /offline");
                AppendMutation(text, blocks, module.Mutation);
                text.Append('\n');
                next++;
            }
            text.Length--; // Each section owns its separators, not a trailing newline.
        }
        if (fit.Drones.Count != 0)
        {
            text.Append("\n\n\n");
            foreach (var drone in fit.Drones)
            {
                text.Append(data.Name(data.Type(drone.Mutation?.BaseTypeId ?? drone.TypeId)))
                    .Append(CultureInfo.InvariantCulture, $" x{drone.Count}");
                AppendMutation(text, blocks, drone.Mutation);
                text.Append('\n');
            }
            text.Length--;
        }
        AppendInstalled(text, data, fit.Implants);
        AppendInstalled(text, data, fit.Boosters);
        if (fit.Cargo.Count != 0)
        {
            text.Append("\n\n\n[Cargo]");
            foreach (var stack in fit.Cargo)
            {
                text.Append('\n').Append(data.Name(data.Type(stack.Mutation?.BaseTypeId ?? stack.TypeId)))
                    .Append(CultureInfo.InvariantCulture, $" x{stack.Quantity}");
                AppendMutation(text, blocks, stack.Mutation);
            }
        }
        for (var i = 0; i < blocks.Count; i++)
        {
            var mutation = blocks[i];
            text.Append(CultureInfo.InvariantCulture, $"\n\n\n[{i + 1}] ")
                .Append(data.Name(data.Type(mutation.BaseTypeId))).Append('\n')
                .Append(data.Name(data.Type(mutation.MutaplasmidTypeId))).Append('\n');
            var first = true;
            foreach (var value in mutation.Values)
            {
                if (!first) text.Append(", ");
                text.Append(data.Name(data.Attribute(value.Key))).Append(' ')
                    .Append(value.Value.ToString("R", CultureInfo.InvariantCulture));
                first = false;
            }
        }
        return text.ToString();
    }

    private static void AppendInstalled(StringBuilder text, StaticData data, IReadOnlyList<int> items)
    {
        if (items.Count == 0) return;
        text.Append("\n\n\n").Append(data.Name(data.Type(items[0])));
        for (var i = 1; i < items.Count; i++) text.Append('\n').Append(data.Name(data.Type(items[i])));
    }

    private static void AppendMutation(StringBuilder text, List<FitMutation> blocks, FitMutation? mutation)
    {
        if (mutation is null) return;
        blocks.Add(mutation);
        text.Append(CultureInfo.InvariantCulture, $" [{blocks.Count}]");
    }
}
