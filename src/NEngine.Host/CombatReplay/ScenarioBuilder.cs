using System.Text.Json;
using System.Text.RegularExpressions;
using NEngine.Dogma.Fit;
using NEngine.Host.Fitting;
using NEngine.Rules.Eve.Combat;
using NEngine.Scripting;

namespace NEngine.Host.CombatReplay;

internal sealed class ScenarioBuilder
{
    internal ReplayInitialState State { get; private set; }
    private readonly Dictionary<string, SetupLocation?> locations = new(StringComparer.Ordinal);

    internal ScenarioBuilder(ScenarioInput input)
    {
        State = new(input.Ships.Select(s => new InitialShipState(s.Id, Vec3.Zero, Vec3.Zero, new(),
            new Dictionary<string, ScenarioSupply>(), [],
            s.Fit.Modules.Select(m => new InitialModule(Path(m), OpeningState(m.State))).ToArray(),
            s.Fit.Drones.Select(d => new InitialDrone("drone:" + d.Index, 0)).ToArray())).ToArray());
        if (input.Setup is null) return;
        string calls;
        try { calls = SetupSource.Collect(input.Setup); }
        catch (SetupSourceException error)
        {
            var match = Regex.Match(error.Message, @"setup\.js:(\d+):(\d+)");
            throw new ScenarioFault("INVALID_SETUP", "setup", error.Message, error)
            {
                SetupLocation = match.Success ? new("setup.js", int.Parse(match.Groups[1].Value),
                    int.Parse(match.Groups[2].Value)) : null,
            };
        }
        using var document = JsonDocument.Parse(calls);
        foreach (var call in document.RootElement.EnumerateArray()) Collect(call);
    }

    internal ScenarioBuilder(ReplayInitialState state) => State = state;

    internal void Locate(ScenarioFault fault)
    {
        fault.SetupLocation = locations.Where(p => fault.Path == p.Key || fault.Path.StartsWith(p.Key + "/",
            StringComparison.Ordinal)).OrderByDescending(p => p.Key.Length).Select(p => p.Value).FirstOrDefault();
    }

    private void Collect(JsonElement call)
    {
        var name = call.GetProperty("name").GetString()!;
        var args = call.GetProperty("args");
        var location = call.GetProperty("location").Deserialize<SetupLocation>(FitEvalContract.Json);
        var path = "setup";
        try
        {
            var count = name is "place" or "setModuleState" or "setModuleTarget"
                or "setDroneState" or "setDroneTarget" ? 3 : 2;
            if (args.GetArrayLength() != count) throw Invalid();
            var id = Text(args[0]);
            path = id;
            var index = State.Ships.ToList().FindIndex(s => s.Id == id);
            if (index < 0) throw new ScenarioFault("INVALID_INPUT", id, "Unknown ship");
            var ship = State.Ships[index];
            switch (name)
            {
                case "place":
                    path += "/position"; ship = ship with { Position = Vector(args[1]), Velocity = Vector(args[2]) };
                    locations[id + "/velocity"] = location;
                    break;
                case "setFractions":
                    path += "/fractions";
                    ship = ship with { Fractions = Fractions(args[1], ship.Fractions) }; break;
                case "setSupplies":
                    path += "/supplies";
                    ship = ship with { Supplies = Supplies(args[1], path) }; break;
                case "lock":
                    path += "/locks"; ship = ship with { Locks = ship.Locks.Append(Text(args[1])).ToArray() }; break;
                case "setModuleState": case "setModuleTarget":
                    path += "/" + Text(args[1]);
                    if (!ship.Modules.Any(m => m.Path == Text(args[1])))
                        throw new ScenarioFault("INVALID_INPUT", path, "Unknown module path");
                    ship = ship with { Modules = ship.Modules.Select(m => m.Path != Text(args[1]) ? m
                        : name == "setModuleState" ? m with { State = ModuleState(args[2]) }
                        : m with { TargetId = Text(args[2]) }).ToArray() }; break;
                case "setDroneState": case "setDroneTarget":
                    path += "/" + Text(args[1]);
                    if (!ship.Drones.Any(d => d.Path == Text(args[1])))
                        throw new ScenarioFault("INVALID_INPUT", path, "Unknown drone path");
                    ship = ship with { Drones = ship.Drones.Select(d => d.Path != Text(args[1]) ? d
                        : name == "setDroneState" ? d with { State = Integer(args[2], path) }
                        : d with { TargetId = Text(args[2]) }).ToArray() }; break;
                default: throw Invalid();
            }
            locations[path] = location;
            State = new(State.Ships.Select((s, i) => i == index ? ship : s).ToArray());
        }
        catch (ScenarioFault fault) { fault.SetupLocation = location; throw; }
        catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException)
        { throw new ScenarioFault("INVALID_SETUP", path, error.Message) { SetupLocation = location }; }
    }

    private static ScenarioFault Invalid() => new("INVALID_SETUP", "setup", "Invalid builder arguments");
    private static string Text(JsonElement value) => value.ValueKind == JsonValueKind.String
        ? value.GetString()! : throw Invalid();
    private static Vec3 Vector(JsonElement value) => value.ValueKind == JsonValueKind.Array
        && value.GetArrayLength() == 3 ? new(Number(value[0]), Number(value[1]), Number(value[2]))
        : throw Invalid();
    private static double Number(JsonElement value) => value.ValueKind == JsonValueKind.Number ? value.GetDouble()
        : value.ValueKind == JsonValueKind.Object && value.TryGetProperty("$setupNumber", out _) ? double.NaN
        : throw Invalid();
    private static int Integer(JsonElement value, string path)
    {
        var number = Number(value);
        if (!double.IsFinite(number) || number < int.MinValue || number > int.MaxValue
            || number != Math.Truncate(number)) throw new ScenarioFault("INVALID_INPUT", path, "Expected integer");
        return (int)number;
    }
    private static Dictionary<string, ScenarioSupply> Supplies(JsonElement value, string path)
    {
        if (value.ValueKind != JsonValueKind.Object) throw Invalid();
        var result = new Dictionary<string, ScenarioSupply>(StringComparer.Ordinal);
        foreach (var entry in value.EnumerateObject())
        {
            var supply = entry.Value;
            if (supply.ValueKind != JsonValueKind.Object || !supply.TryGetProperty("loaded", out var loaded)
                || !supply.TryGetProperty("reserve", out var reserve)
                || supply.EnumerateObject().Any(p => p.Name is not ("loaded" or "reserve"))) throw Invalid();
            result.Add(entry.Name, new(Integer(loaded, path + "/" + entry.Name),
                Integer(reserve, path + "/" + entry.Name)));
        }
        return result;
    }
    private static InitialFractions Fractions(JsonElement value, InitialFractions fractions)
    {
        if (value.ValueKind != JsonValueKind.Object) throw Invalid();
        foreach (var property in value.EnumerateObject())
            fractions = property.Name switch
            {
                "shield" => fractions with { Shield = Number(property.Value) },
                "armor" => fractions with { Armor = Number(property.Value) },
                "hull" => fractions with { Hull = Number(property.Value) },
                "capacitor" => fractions with { Capacitor = Number(property.Value) },
                _ => throw Invalid(),
            };
        return fractions;
    }
    private static ModuleState ModuleState(JsonElement value) => Text(value) switch
    {
        "offline" => Dogma.Fit.ModuleState.Offline, "online" => Dogma.Fit.ModuleState.Online,
        "active" => Dogma.Fit.ModuleState.Active, "overload" => Dogma.Fit.ModuleState.Overload,
        _ => throw Invalid(),
    };
    internal static string Path(FitModuleRequest m) => m.Rack.ToString().ToLowerInvariant() + ":" + m.Index;

    private static ModuleState OpeningState(ModuleState state) => state == Dogma.Fit.ModuleState.Offline
        ? Dogma.Fit.ModuleState.Offline : Dogma.Fit.ModuleState.Online;
}
