using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Host;

/// <summary>Versioned, single-partition compiled-input fixture; fitting is captured separately.</summary>
public sealed record CombatCase(int SchemaVersion, string Id, string Group, string Ruleset, int Partition,
    CombatCaseInput Input, long[] ObserveAtUs)
{
    public static JsonSerializerOptions JsonOptions { get; } = Options();

    private static JsonSerializerOptions Options()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            if (info.Type == typeof(DamageVector))
                info.Properties.Remove(info.Properties.Single(p => p.Name == "total"));
        });
        return new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            TypeInfoResolver = resolver,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };
    }

    public static CombatCase Read(string path)
    {
        var result = JsonSerializer.Deserialize<CombatCase>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException("Missing combat scenario.");
        if (result.SchemaVersion != 1 || result.Ruleset != "eve-sde-3503375-combat-slice-v1"
            || result.Partition != 0 || result.Id != Path.GetFileNameWithoutExtension(path)
            || result.ObserveAtUs.Length == 0 || result.ObserveAtUs[0] != 0
            || result.ObserveAtUs.Zip(result.ObserveAtUs.Skip(1)).Any(p => p.First >= p.Second))
            throw new InvalidDataException("Invalid combat case envelope.");
        return result;
    }
}

// The wire schema excludes live CompiledFit/Motion objects; C1 captures stationary, settled capabilities.
public sealed record CombatCaseInput(ulong Seed, CombatCaseShip[] Ships)
{
    public CombatScenario Scenario() => new(Seed, Ships.Select(s => s.Input()).ToArray());
}

public sealed record CombatCaseShip(string Id, string Team, Vec3 Position, Vec3 Velocity,
    double SignatureRadius, double LockRange, double DamageTakenMultiplier,
    double CapacitorCapacity, double CapacitorRechargeSeconds, double Capacitor,
    double ShieldRechargeSeconds, CombatLayerInput Shield, CombatLayerInput Armor, CombatLayerInput Hull,
    string[] LockedTargets, CombatModuleInput[] Modules)
{
    public CombatShipInput Input() => new(Id, Team, Position, Velocity, SignatureRadius, LockRange,
        DamageTakenMultiplier, CapacitorCapacity, CapacitorRechargeSeconds, Capacitor, ShieldRechargeSeconds,
        Shield, Armor, Hull, LockedTargets, Modules);
}
