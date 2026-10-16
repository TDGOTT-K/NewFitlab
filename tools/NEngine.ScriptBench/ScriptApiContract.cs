using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

/// <summary>Small, fail-closed reader for the declaration subset used by nengine.d.ts.</summary>
internal sealed class ScriptApiContract
{
    private sealed record Member(string Type, bool Optional, string? Parameters, Member? Next = null);
    private readonly Dictionary<string, Dictionary<string, Member>> interfaces = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> aliases = new(StringComparer.Ordinal);

    internal ScriptApiContract(string declarations)
    {
        declarations = declarations.Replace("\r\n", "\n", StringComparison.Ordinal);
        foreach (Match alias in Regex.Matches(declarations, @"(?m)^  type (\w+) = (.+);$"))
            aliases.Add(alias.Groups[1].Value, alias.Groups[2].Value);
        foreach (Match block in Regex.Matches(declarations, @"(?m)^  interface (\w+) \{([\s\S]*?)^  \}"))
        {
            var members = new Dictionary<string, Member>(StringComparer.Ordinal);
            foreach (var raw in block.Groups[2].Value.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                var match = Regex.Match(line, @"^(?:readonly )?(\w+)(\??)(\(.*\))?: (.+);$");
                if (line.StartsWith("[key: string]: ", StringComparison.Ordinal))
                    members.Add("*", new(line[15..^1], false, null));
                else if (match.Success)
                {
                    var key = match.Groups[1].Value;
                    members.TryGetValue(key, out var prior);
                    var parameters = match.Groups[3].Success ? match.Groups[3].Value : null;
                    if (prior is not null && (parameters is null || prior.Parameters is null))
                        throw new InvalidOperationException("Duplicate non-method declaration: " + line);
                    members[key] = new(match.Groups[4].Value, match.Groups[2].Value == "?", parameters, prior);
                }
                else throw new InvalidOperationException("Unsupported declaration: " + line);
            }
            interfaces.Add(block.Groups[1].Value, members);
        }
        var globals = new Dictionary<string, Member>(StringComparer.Ordinal);
        foreach (Match global in Regex.Matches(declarations, @"(?m)^  (?:const|let) (\w+): (.+);$"))
            globals.Add(global.Groups[1].Value, new(global.Groups[2].Value, false, null));
        if (globals.Count == 0) throw new InvalidOperationException("No global declarations found");
        interfaces.Add("Globals", globals);
    }

    internal IReadOnlyList<string> Compare(JsonNode observed)
    {
        var errors = new List<string>();
        CheckObject(observed["globals"]!, "Globals", "global", errors);
        var index = 0;
        foreach (var ship in observed["visible"]!.AsArray())
            Check(ship!, "Ship", $"visible[{index++}]", errors);
        index = 0;
        foreach (var station in observed["structures"]!.AsArray())
            Check(station!, "Station", $"structures[{index++}]", errors);
        return errors;
    }

    private void CheckObject(JsonNode actual, string name, string path, List<string> errors)
    {
        if (actual["kind"]!.GetValue<string>() != "object")
        { errors.Add(path + ": expected " + name); return; }
        var observed = actual["members"]!.AsObject();
        var declared = interfaces[name];
        foreach (var (key, member) in declared)
        {
            if (key == "*") continue;
            if (!observed.TryGetPropertyValue(key, out var value))
            { if (!member.Optional) errors.Add(path + "." + key + ": not injected"); continue; }
            if (member.Parameters is null) Check(value!, member.Type, path + "." + key, errors);
            else CheckMethod(value!, member, path + "." + key, errors);
        }
        foreach (var (key, value) in observed)
            if (!declared.ContainsKey(key))
            {
                if (declared.TryGetValue("*", out var index)) Check(value!, index.Type, path + "." + key, errors);
                else errors.Add(path + "." + key + ": missing declaration");
            }
    }

    private static void CheckMethod(JsonNode actual, Member member, string path, List<string> errors)
    {
        if (actual["kind"]!.GetValue<string>() != "function")
        { errors.Add(path + ": expected method"); return; }
        var arity = actual["arity"]!.GetValue<int>();
        for (var overload = member; overload is not null; overload = overload.Next)
        {
            var parameters = Split(overload.Parameters![1..^1], ',');
            var required = parameters.Count(p => !p.Contains('?', StringComparison.Ordinal)
                && !p.StartsWith("...", StringComparison.Ordinal));
            var variadic = parameters.Any(p => p.StartsWith("...", StringComparison.Ordinal));
            if (arity >= required && (variadic || arity <= parameters.Count)) return;
        }
        errors.Add(path + ": runtime arity " + arity + " disagrees with declared overloads");
    }

    private void Check(JsonNode actual, string type, string path, List<string> errors)
    {
        var alternatives = Split(type, '|');
        if (alternatives.Count > 1)
        {
            foreach (var alternative in alternatives)
            {
                var trial = new List<string>();
                Check(actual, alternative, path, trial);
                if (trial.Count == 0) return;
            }
            errors.Add(path + ": value disagrees with " + type);
            return;
        }
        var kind = actual["kind"]!.GetValue<string>();
        if (type is "unknown") return;
        if (type.StartsWith("readonly ", StringComparison.Ordinal)) type = type[9..];
        if (type.StartsWith('(') && type.EndsWith(')'))
        { Check(actual, type[1..^1], path, errors); return; }
        if (type.EndsWith("[]", StringComparison.Ordinal))
        {
            if (kind != "array") { errors.Add(path + ": expected array"); return; }
            var index = 0;
            foreach (var item in actual["items"]!.AsArray()) Check(item!, type[..^2], path + $"[{index++}]", errors);
        }
        else if (type.StartsWith("Record<string, ", StringComparison.Ordinal) && type.EndsWith('>'))
        {
            if (kind != "object") { errors.Add(path + ": expected dictionary"); return; }
            foreach (var (key, value) in actual["members"]!.AsObject()) Check(value!, type[15..^1], path + "." + key,
                errors);
        }
        else if (interfaces.ContainsKey(type)) CheckObject(actual, type, path, errors);
        else if (aliases.TryGetValue(type, out var alias)) Check(actual, alias, path, errors);
        else if (type.StartsWith('"') && type.EndsWith('"'))
        {
            if (kind != "string" || actual["value"]!.GetValue<string>() != type[1..^1])
                errors.Add(path + ": expected literal " + type);
        }
        else if (type is "number" or "string" or "boolean" or "undefined" or "null")
        { if (kind != type) errors.Add(path + ": expected " + type + ", observed " + kind); }
        else if (double.TryParse(type, NumberStyles.Float, CultureInfo.InvariantCulture, out var literal))
        {
            if (kind != "number" || actual["value"]!.GetValue<double>() != literal)
                errors.Add(path + ": expected literal " + type);
        }
        else throw new InvalidOperationException("Unsupported type: " + type);
    }

    private static List<string> Split(string text, char separator)
    {
        var result = new List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if ("<([{".Contains(text[i], StringComparison.Ordinal)) depth++;
            if (">)]}".Contains(text[i], StringComparison.Ordinal)) depth--;
            if (text[i] != separator || depth != 0) continue;
            result.Add(text[start..i].Trim()); start = i + 1;
        }
        if (start < text.Length) result.Add(text[start..].Trim());
        return result;
    }
}
