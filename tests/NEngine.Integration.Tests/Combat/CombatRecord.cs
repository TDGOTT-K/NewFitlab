using System.Text.Json;
using System.Text.Json.Serialization;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Integration.Tests.Combat.Capture;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Integration.Tests.Combat;

/// <summary>A committed frozen record: the admitted input, boundary states and the full event stream.</summary>
internal sealed record CombatRecord(string Fixture, string Scope, string SourceCommit, string Oracle,
    CapturedInput Input, CapturedBoundary[] Boundaries, CapturedEvent[] Events)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    internal static CombatRecord Read(string fixture)
    {
        var path = Path.Combine(Boundary.BoundaryFiles.Root(), "tests", "fixtures", "combat", fixture + ".combat.json");
        return Parse(fixture, File.ReadAllText(path));
    }

    internal static CombatRecord Parse(string fixture, string text)
    {
        var record = JsonSerializer.Deserialize<CombatRecord>(text, Json)
            ?? throw new InvalidDataException("Missing combat record.");
        CombatRecordContract.Validate(fixture, record);
        return record;
    }

    /// <summary>The new engine's external input. Pure field copy; the record holds exactly these values.</summary>
    internal CombatScenario Scenario() => new(Input.Seed, Input.Ships.Select(s => new CombatShipInput(
        s.Id, s.Team, V(s.Position), V(s.Velocity), s.SignatureRadius, s.LockRange, s.DamageTakenMultiplier,
        s.CapacitorCapacity, s.CapacitorRechargeSeconds, s.Capacitor, s.ShieldRechargeSeconds,
        Layer(s.Shield), Layer(s.Armor), Layer(s.Hull), s.LockedTargets, s.Modules.Select(Module).ToArray()))
        .ToArray());

    private static CombatModuleInput Module(CapturedModule m) => new(m.Id,
        m.Kind switch
        {
            "turret" => ModuleKind.Turret,
            "localRepair" => ModuleKind.LocalRepair,
            _ => throw new InvalidDataException("Unknown module kind: " + m.Kind),
        }, m.Active, m.Target, m.Damage, m.CycleUs,
        m.Range, m.CapacitorCost, D(m.Profile), m.Tracking, m.SignatureResolution, m.Falloff, m.Ammo,
        m.AmmoPerActivation, m.ReloadCapacity, m.ReloadDurationUs, m.AutomaticReload, m.ReloadReserve,
        m.RepairLayer switch
        {
            "shield" => RepairLayer.Shield, "armor" => RepairLayer.Armor, "hull" => RepairLayer.Hull,
            null when m.Kind == "turret" => RepairLayer.Armor,
            _ => throw new InvalidDataException("Unknown repair layer: " + m.RepairLayer),
        },
        m.RepairAmount, m.RepairAtEnd);

    private static CombatLayerInput Layer(CapturedLayer l) => new(l.Capacity, l.Hitpoints, D(l.Resonances));
    private static Vec3 V(double[] v) => new(v[0], v[1], v[2]);
    private static DamageVector D(double[] v) => new(v[0], v[1], v[2], v[3]);
}
