using System.Text.Json;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Station;
using NEngine.World;

namespace NEngine.Host;

/// <summary>User-approved #340 rule tests, deliberately separate from oracle-backed CombatCase.</summary>
public sealed record StationCombatCase(string SchemaVersion, string Id, string Group, string Decision,
    long ServiceDurationUs, StationCaseShip[] Ships, StationCaseCommand[] Commands,
    StationAssertion[] Assertions)
{
    public const string CaseId = "combat-station-resupply";
    public const string DecisionUrl = "https://github.com/TDGOTT-K/NewFitlab/issues/340#issuecomment-6106920619";

    public static StationCombatCase Read(string path)
    {
        var value = JsonSerializer.Deserialize<StationCombatCase>(File.ReadAllText(path), CombatCase.JsonOptions)
            ?? throw new InvalidDataException("Missing station case.");
        if (value.SchemaVersion != "c9-station-rules-340-v1" || value.Id != CaseId
            || Path.GetFileNameWithoutExtension(path) != CaseId || value.Decision != DecisionUrl
            || value.Group != "C9 docking and station ammunition resupply (rule-based #340)"
            || value.Ships.Length != 1 || value.Commands.Length == 0 || value.Assertions.Length == 0
            || value.Assertions[0].TimeUs != 0
            || value.Assertions.Zip(value.Assertions.Skip(1)).Any(p => p.First.TimeUs >= p.Second.TimeUs)
            || value.Commands.Any(c => c.TimeUs < 0 || c.TimeUs >= value.Assertions[^1].TimeUs
                || !Enum.IsDefined(c.Kind) || !value.Ships.Any(s => s.Id == c.Ship))
            || value.Commands.Zip(value.Commands.Skip(1)).Any(p => p.First.TimeUs >= p.Second.TimeUs))
            throw new InvalidDataException("Invalid bounded C9 rule case.");
        return value;
    }

    public CombatScenario Scenario(StaticData data) => new(340,
        Ships.Select(s => s.Input(data)).ToArray(), Station: new(ServiceDurationUs));

    public IReadOnlyDictionary<string, double> Run(StaticData data)
    {
        var session = new StationCombatSession(Scenario(data));
        var result = new SortedDictionary<string, double>(StringComparer.Ordinal);
        var next = 0;
        foreach (var assertion in Assertions)
        {
            while (next < Commands.Length && Commands[next].TimeUs < assertion.TimeUs)
            {
                var command = Commands[next++];
                session.World.AdvanceTo(command.TimeUs);
                var ship = Array.FindIndex(Ships, s => s.Id == command.Ship);
                if (session.Submit(ship, command.Kind, command.Quantity) != CommandResult.Queued)
                    throw new InvalidDataException("Uncontrolled C9 ship.");
                session.World.AdvanceTo(checked(command.TimeUs + 1));
            }
            session.World.AdvanceTo(assertion.TimeUs);
            var observed = (SortedDictionary<string, double>)session.Partition.Observe(new(1));
            foreach (var (key, value) in observed) result[assertion.TimeUs + "/" + key] = value;
        }
        return result;
    }

    public IReadOnlyList<string> Failures(StaticData data)
    {
        var observed = Run(data);
        var failures = new List<string>();
        foreach (var assertion in Assertions)
        {
            var key = assertion.TimeUs + "/" + Ships[0].Id + "/";
            void Equal(string name, double expected)
            {
                if (observed[key + name] != expected)
                    failures.Add(key + name + $": expected {expected}, got {observed[key + name]}");
            }
            Equal("docked", assertion.Docked ? 1 : 0);
            Equal("sessionUntilUs", assertion.SessionUntilUs);
            Equal("protectionUntilUs", assertion.ProtectionUntilUs);
            Equal("invulnerable", assertion.Invulnerable ? 1 : 0);
            Equal("serviceUntilUs", assertion.ServiceUntilUs);
            Equal("quantity", assertion.Full ? observed[key + "capacity"] : assertion.Quantity);
            Equal("runtimeQuantity", observed[key + "quantity"]);
            Equal("accepted", assertion.Accepted);
            Equal("rejected", assertion.Rejected);
            if ((decimal)observed[key + "quantity"] * (decimal)observed[key + "chargeVolume"]
                > (decimal)observed[key + "cargoCapacity"])
                failures.Add(key + "cargo capacity exceeded");
        }
        return failures;
    }
}

public sealed record StationCaseShip(string Id, string Eft, int ChargeTypeId, long Quantity)
{
    public CombatShipInput Input(StaticData data)
    {
        var parsed = NEngine.Dogma.Fit.Eft.Parse(data, Eft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count > 0 || parsed.Fit.Cargo.Count != 0)
            throw new InvalidDataException("C9 requires a fitted ship and explicit single-type inventory.");
        var fit = FitCompiler.Compile(data, parsed.Fit, [2354, 38, 564]);
        var layer = new CombatLayerInput(1, 1, new(1, 1, 1, 1));
        return new(Id, "station", Vec3.Zero, Vec3.Zero, 1, 1, 1, 1, 1, 1, 1, layer, layer, layer, [], [],
            StationFit: new(fit, ChargeTypeId, Quantity));
    }
}

public sealed record StationCaseCommand(long TimeUs, string Ship, StationCommand Kind, long Quantity = 0);
public sealed record StationAssertion(long TimeUs, bool Docked, long SessionUntilUs, long ProtectionUntilUs,
    bool Invulnerable, long ServiceUntilUs, long Quantity, long Accepted, long Rejected, bool Full = false);
