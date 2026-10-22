using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NEngine.Data;

namespace NEngine.Dogma.Fit;

/// <summary>EFT text import. Racks are decided by each module's slot effect, not by section order;
/// indexes count items (and [Empty X slot] lines) per rack in input order. Modules start online.</summary>
public static partial class Eft
{
    private const int CategoryModule = 7, CategoryDrone = 18, CategoryImplant = 20, CategorySubsystem = 32,
        CategoryStructureModule = 66, CategoryFighter = 87, AttributeBoosterness = 1087;

    public sealed record Result(FitInput? Fit, IReadOnlyList<string> Errors)
    {
        public IReadOnlyList<FitIssue> Warnings { get; init; } = [];
    }

    public static Result Parse(StaticData data, string text, SkillProfile skills)
        => Parse(data, text, skills, ModuleState.Online);

    /// <summary>Standard EFT implies Online. Importers may request another default; unsupported implied
    /// states become Online with a warning, unlike explicitly requested structured Dogma states.</summary>
    public static Result Parse(StaticData data, string text, SkillProfile skills,
        ModuleState impliedState)
    {
        var errors = new List<string>();
        var warnings = new List<FitIssue>();
        var lines = text.Replace("\r", "", StringComparison.Ordinal).Split('\n');
        var header = Header().Match(lines[0].Trim());
        if (!header.Success || !data.TryFindType(header.Groups[1].Value, out var hull))
            return new(null, [$"line 1: unknown hull '{lines[0].Trim()}'"]);

        var modules = new List<FitModule>();
        var drones = new List<FitDrone>();
        var implants = new List<int>();
        var boosters = new List<int>();
        var cargo = new List<FitCargo>();
        var mutations = EftMutations.Read(data, lines, errors);
        var cargoLines = EftCargo.Classify(data, lines);
        var usedMutations = new HashSet<int>();
        var next = new int[5];
        for (var n = 1; n < lines.Length; n++)
        {
            var line = lines[n].Trim();
            if (line.Length == 0 || EftCargo.IsMarker(line)) continue;
            var empty = EmptySlot().Match(line);
            if (empty.Success)
            {
                next[(int)RackOf(empty.Groups[1].Value)]++;
                continue;
            }
            if (!EftMutations.Bind(mutations, usedMutations, ref line, out var mutation, out var error))
            {
                errors.Add($"line {n + 1}: {error}");
                continue;
            }
            var state = impliedState;
            if (line.EndsWith("/offline", StringComparison.OrdinalIgnoreCase))
            {
                state = ModuleState.Offline;
                line = line[..^"/offline".Length].TrimEnd();
            }
            var quantity = Quantity().Match(line);
            var count = quantity.Success ? int.Parse(quantity.Groups[2].Value,
                System.Globalization.CultureInfo.InvariantCulture) : 1;
            var name = quantity.Success ? quantity.Groups[1].Value : line;
            var comma = name.IndexOf(',', StringComparison.Ordinal);
            var itemName = comma < 0 ? name : name[..comma];
            if (!data.TryFindType(itemName, out var typeId))
            {
                errors.Add($"line {n + 1}: unknown item '{itemName}'");
                continue;
            }
            if (mutation is not null)
            {
                if (typeId != mutation.BaseTypeId && typeId != mutation.ResultTypeId)
                {
                    errors.Add($"line {n + 1}: MUTATION_PAIR: item does not match block base/result");
                    continue;
                }
                typeId = mutation.ResultTypeId;
            }
            ref readonly var type = ref data.Type(typeId);
            if (cargoLines[n])
            {
                cargo.Add(new(typeId, count) { Mutation = mutation });
                continue;
            }
            switch (type.CategoryId)
            {
                case CategoryDrone or CategoryFighter:
                    drones.Add(new(drones.Count, typeId, count) { Mutation = mutation });
                    break;
                case CategoryImplant:
                    if (data.TryGetTypeAttribute(type, AttributeBoosterness, out _)) boosters.Add(typeId);
                    else implants.Add(typeId);
                    break;
                case CategoryModule or CategorySubsystem or CategoryStructureModule when !quantity.Success:
                    if (FitModuleRacks.Declared(data, type) is not { } rack)
                    {
                        errors.Add($"line {n + 1}: '{itemName}' has no slot effect");
                        break;
                    }
                    int? charge = null;
                    if (comma >= 0)
                    {
                        var chargeName = name[(comma + 1)..];
                        if (data.TryFindType(chargeName, out var chargeId)) charge = chargeId;
                        else errors.Add($"line {n + 1}: unknown charge '{chargeName.Trim()}'");
                    }
                    var module = new FitModule(rack, next[(int)rack]++, typeId, state, charge) { Mutation = mutation };
                    modules.Add(ImportState(data, type, module, n + 1, warnings));
                    break;
                default:
                    cargo.Add(new(typeId, count) { Mutation = mutation });
                    break;
            }
        }
        foreach (var reference in mutations.Keys)
            if (!usedMutations.Contains(reference)) errors.Add($"MUTATION_REFERENCE: unused block {reference}");
        return new(new FitInput(hull, modules, drones, implants, boosters, skills) { Cargo = cargo }, errors)
            { Warnings = warnings.AsReadOnly() };
    }

    private static FitModule ImportState(StaticData data, in TypeRow type, FitModule module, int line,
        List<FitIssue> warnings)
    {
        if (FitModuleStates.Accepts(data, type, module.State)) return module;
        warnings.Add(new(IssueSeverity.Warning, "MODULE_STATE_CLAMPED", FitInput.Path(module),
            FormattableString.Invariant($"line {line}, module {module.TypeId}, implied state {module.State}")
                + ": unsupported by type effects; imported as Online"));
        return module with { State = ModuleState.Online };
    }

    private static Rack RackOf(string word) => word.ToLowerInvariant() switch
    {
        "low" => Rack.Low, "med" => Rack.Med, "high" => Rack.High, "rig" => Rack.Rig, _ => Rack.Sub,
    };

    [GeneratedRegex(@"^\[([^,\]]+)(?:,.*)?\]$")]
    private static partial Regex Header();

    [GeneratedRegex(@"^\[Empty (Low|Med|High|Rig|Subsystem) slot\]$", RegexOptions.IgnoreCase)]
    private static partial Regex EmptySlot();

    [GeneratedRegex(@"^(.+) x(\d+)$")]
    private static partial Regex Quantity();
}
