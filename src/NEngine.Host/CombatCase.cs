using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat.Drones;

namespace NEngine.Host;

/// <summary>Versioned, single-partition compiled-input fixture; fitting is captured separately.</summary>
public sealed record CombatCase(int SchemaVersion, string Id, string Group, string Ruleset, int Partition,
    CombatCaseInput Input, long[] ObserveAtUs, string[]? Sources = null, string? CaptureFamily = null)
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
        if (result.SchemaVersion is not
<<<<<<< HEAD
            (1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 10 or 11 or 12 or 13 or 14 or 15 or 16
                or 17 or 18 or 19 or 21)
=======
            (1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 10 or 11 or 12 or 13 or 14 or 15 or 16 or 17
                or 18 or 19 or 21)
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
            || result.Ruleset != "eve-sde-3503375-combat-slice-v1"
            || result.Partition != 0 || result.Id != Path.GetFileNameWithoutExtension(path)
            || result.ObserveAtUs.Length == 0 || result.ObserveAtUs[0] != 0
            || (result.SchemaVersion == 2 && result.ObserveAtUs.Length != 1)
            || (result.SchemaVersion != 18 && result.Input.NavigationCommands is not null)
            || (result.SchemaVersion == 18 && !NavigationCombatCase.Valid(result))
            || (result.SchemaVersion is 19 or 21 && !RuntimeDroneCombatCase.Valid(result))
<<<<<<< HEAD
            || (result.SchemaVersion == 21) != (result.CaptureFamily == "drone-return-orbit-v1")
            || (result.SchemaVersion != 21 && result.CaptureFamily is not null)
=======
>>>>>>> 1b2fa5fd (fix(combat): distinguish carrier loss from drone destruction)
            || (result.SchemaVersion is not (19 or 21) && (result.Input.DroneGroups is not null
                || result.Input.DroneCommands is not null
                || result.Input.Ships.Any(s => s.Drone?.InitialStatus != null)))
            || (result.SchemaVersion == 1 && result.Input.Ships.Any(s => s.MotionEft is not null))
            || (result.SchemaVersion < 3 && result.Input.Ships.Any(s =>
                s.Modules.Any(m => m.Kind == ModuleKind.Missile) || s.MotionThrust is not null))
            || (result.SchemaVersion == 3 && result.Sources is not { Length: > 0 })
            || (result.SchemaVersion < 4 && result.Input.Ships.Any(s => s.Drone is not null || s.DroneEft is not null))
            || (result.SchemaVersion == 4 && !result.Input.Ships.Any(s => s.Drone is not null))
            || (result.SchemaVersion == 5 && (result.Input.Commands is null
                || result.Input.Ships.Length != 3 || result.Input.Ships.Any(s => s.MotionEft is not null
                    || s.Drone is not null || s.Modules.Any(m => m.Kind != ModuleKind.Turret))))
            || (result.SchemaVersion is not (5 or 21) && result.Input.Commands is not null)
            || (result.SchemaVersion != 6 && result.Input.Ships.Any(s => s.NeutralizerEft is not null
                || s.Modules.Any(m => m.Kind == ModuleKind.Neutralizer)))
            || (result.SchemaVersion is not (6 or 7 or 8 or 9 or 10 or 11 or 12 or 13 or 14 or 15 or 16 or 17)
                && result.Input.Ships.Any(s => s.Modules.Any(m => m.FitPath is not null)))
            || (result.SchemaVersion != 17 && (result.Input.ReloadCommands is not null
                || result.Input.Ships.Any(s => s.ReloadEft is not null
                    || s.Modules.Any(m => m.ReloadChargeTypeId != 0))))
            || (result.SchemaVersion == 17 && (result.Input.ReloadCommands is null
                || result.Input.Ships.Any(s => s.ReloadEft is null)))
            || (result.SchemaVersion != 7 && result.Input.Ships.Any(s => s.NosEft is not null
                || s.Modules.Any(m => m.Kind == ModuleKind.Nos)))
            || (result.SchemaVersion != 8 && result.Input.Ships.Any(s => s.InjectionEft is not null
                || s.Modules.Any(m => m.Kind == ModuleKind.Injection)))
            || (result.SchemaVersion != 9 && result.Input.Ships.Any(s => s.EcmEft is not null
                || s.Modules.Any(m => m.Kind == ModuleKind.Ecm)))
            || (result.SchemaVersion != 11 && result.Input.Ships.Any(s => s.DisruptionEft is not null
                || s.Modules.Any(m => m.Kind == ModuleKind.TrackingDisruption)))
            || (result.SchemaVersion is not (11 or 12 or 13 or 14)
                && result.Input.Ships.Any(s => s.Modules.Any(m => m.StopAtUs is not null)))
            || (result.SchemaVersion != 13 && result.Input.Ships.Any(s => s.WebEft is not null
                || s.Modules.Any(m => m.Kind == ModuleKind.StasisWeb || m.WebPercent is not null)))
            || (result.SchemaVersion != 14 && result.Input.Ships.Any(s => s.PainterEft is not null
                || s.Modules.Any(m => m.Kind == ModuleKind.TargetPainter || m.PainterPercent is not null)))
            || (result.SchemaVersion != 16 && result.Input.Ships.Any(s => s.RemoteCapacitorEft is not null
                || s.Modules.Any(m => m.Kind == ModuleKind.RemoteCapacitor || m.RemoteCapacitor is not null)))
            || (result.SchemaVersion == 16 && result.Input.Ships.Any(s => s.RemoteCapacitorEft is null
                || s.Modules.Any(m => m.Kind != ModuleKind.RemoteCapacitor)))
            || (result.SchemaVersion != 15 && result.Input.Ships.Any(s => s.RepairEft is not null
                || s.Modules.Any(m => m.Kind == ModuleKind.RemoteRepair)))
            || (result.SchemaVersion == 15 && result.Input.Ships.Any(s => s.RepairEft is null
                || s.MotionEft is not null || s.Drone is not null || s.DroneEft is not null
                || s.Modules.Any(m => m.Kind != ModuleKind.RemoteRepair)))
            || (result.SchemaVersion == 14 && (result.Input.Ships.Length != 2
                || result.Input.Ships.Sum(s => s.Modules.Length) != 1
                || result.Input.Ships.Any(s => s.PainterEft is null || s.MotionEft is not null
                    || s.Drone is not null || s.DroneEft is not null
                    || s.Modules.Any(m => m.Kind != ModuleKind.TargetPainter))))
            || (result.SchemaVersion == 13 && (result.Input.Ships.Length != 2
                || result.Input.Ships.Sum(s => s.Modules.Length) != 1
                || result.Input.Ships.Any(s => s.WebEft is null || s.MotionEft is not null
                    || s.Drone is not null || s.DroneEft is not null
                    || s.Modules.Any(m => m.Kind != ModuleKind.StasisWeb))))
            || (result.SchemaVersion != 12 && result.Input.Ships.Any(s => s.WarpEft is not null
                || s.Modules.Any(m => m.Kind == ModuleKind.WarpDisruption)))
            || (result.SchemaVersion == 12 && (result.Input.Ships.Length != 2
                || result.Input.Ships.Sum(s => s.Modules.Length) != 1
                || result.Input.Ships.Any(s => s.WarpEft is null || s.MotionEft is not null
                    || s.Drone is not null || s.DroneEft is not null
                    || s.Modules.Any(m => m.Kind != ModuleKind.WarpDisruption))))
            || (result.SchemaVersion == 11 && (result.Input.Ships.Length != 2
                || result.Input.Ships.Any(s => s.DisruptionEft is null || s.MotionEft is not null
                    || s.Drone is not null || s.DroneEft is not null || s.Modules.Length != 1
                    || s.Modules.Any(m => m.Kind is not (ModuleKind.Turret or ModuleKind.TrackingDisruption)))))
            || (result.SchemaVersion != 10 && (result.Input.DampStopAtUs is not null
                || result.Input.Ships.Any(s => s.DampEft is not null
                    || s.Modules.Any(m => m.Kind == ModuleKind.SensorDamp))))
            || (result.SchemaVersion == 10 && (result.Input.Ships.Length != 2
                || result.Input.DampStopAtUs is not > 0 || result.Input.Ships.Sum(s => s.Modules.Length) != 1
                || result.Input.Ships.Any(s => s.DampEft is null || s.MotionEft is not null
                    || s.Drone is not null || s.DroneEft is not null || s.NeutralizerEft is not null
                    || s.NosEft is not null || s.InjectionEft is not null || s.EcmEft is not null
                    || s.Modules.Any(m => m.Kind != ModuleKind.SensorDamp))))
            || (result.SchemaVersion == 9 && (result.Input.Ships.Length != 2
                || result.Input.Ships.Sum(s => s.Modules.Length) != 1
                || result.Input.Ships.Any(s => s.EcmEft is null || s.MotionEft is not null
                    || s.Drone is not null || s.DroneEft is not null || s.NeutralizerEft is not null
                    || s.NosEft is not null || s.InjectionEft is not null
                    || s.Modules.Any(m => m.Kind != ModuleKind.Ecm))))
            || (result.SchemaVersion == 8 && (result.Input.Ships.Length != 1
                || result.Input.Ships.Any(s => s.InjectionEft is null || s.MotionEft is not null
                    || s.Drone is not null || s.DroneEft is not null || s.NeutralizerEft is not null
                    || s.NosEft is not null || s.Modules.Length != 1
                    || s.Modules.Any(m => m.Kind != ModuleKind.Injection))))
            || (result.SchemaVersion == 6 && (result.Input.Ships.Length != 2
                || result.Input.Ships.Any(s => s.NeutralizerEft is null || s.MotionEft is not null
                    || s.Drone is not null || s.DroneEft is not null
                    || s.Modules.Any(m => m.Kind != ModuleKind.Neutralizer))
                || !result.Input.Ships.Any(s => s.Modules.Length != 0)))
            || (result.SchemaVersion == 7 && (result.Input.Ships.Length != 2
                || result.Input.Ships.Any(s => s.NosEft is null || s.MotionEft is not null
                    || s.Drone is not null || s.DroneEft is not null || s.NeutralizerEft is not null
                    || s.Modules.Any(m => m.Kind != ModuleKind.Nos))
                || !result.Input.Ships.Any(s => s.Modules.Length != 0)))
            || result.Input.Ships.Any(s => s.MotionThrust is not null && s.MotionEft is null)
            || result.ObserveAtUs.Zip(result.ObserveAtUs.Skip(1)).Any(p => p.First >= p.Second))
            throw new InvalidDataException("Invalid combat case envelope.");
        return result;
    }
}

// The wire schema excludes live CompiledFit objects; C2 carries EFT for existing motion admission.
public sealed record CombatCaseInput(ulong Seed, CombatCaseShip[] Ships, CombatTargetCommand[]? Commands = null,
    long? DampStopAtUs = null, CombatReloadCommand[]? ReloadCommands = null,
    CombatNavigationCommand[]? NavigationCommands = null, CombatDroneGroup[]? DroneGroups = null,
    CombatDroneCommand[]? DroneCommands = null)
{
    public CombatScenario Scenario(StaticData? data = null) =>
        new(Seed, Ships.Select(s => s.Input(data)).ToArray(), Commands, DampStopAtUs, ReloadCommands,
            DroneCommands: DroneCommands, DroneGroups: DroneGroups);
}

public sealed record CombatCaseShip(string Id, string Team, Vec3 Position, Vec3 Velocity,
    double SignatureRadius, double LockRange, double DamageTakenMultiplier,
    double CapacitorCapacity, double CapacitorRechargeSeconds, double Capacitor,
    double ShieldRechargeSeconds, CombatLayerInput Shield, CombatLayerInput Armor, CombatLayerInput Hull,
    string[] LockedTargets, CombatModuleInput[] Modules, string? MotionEft = null, Vec3? MotionThrust = null,
    string? DroneEft = null, CombatDroneInput? Drone = null, string? NeutralizerEft = null, string? NosEft = null,
    string? InjectionEft = null, string? EcmEft = null, string? DampEft = null, string? DisruptionEft = null,
    string? WarpEft = null, string? WebEft = null, string? PainterEft = null, string? RepairEft = null,
    string? RemoteCapacitorEft = null, string? ReloadEft = null)
{
    public CombatShipInput Input(StaticData? data = null) => new(
        Id, Team, Position, Velocity, SignatureRadius, LockRange,
        DamageTakenMultiplier, CapacitorCapacity, CapacitorRechargeSeconds, Capacitor, ShieldRechargeSeconds,
        Shield, Armor, Hull, LockedTargets, Modules, Motion(data), DroneFit(data), Drone, NeutralizerFit(data),
        NosFit(data), InjectionFit(data), EcmFit(data), DampFit(data), DisruptionFit(data),
        WarpFit(data), WebFit(data), PainterFit(data), RepairFit(data), RemoteCapacitorFit(data), ReloadFit(data));

    private CompiledFit? ReloadFit(StaticData? data)
    {
        if (ReloadEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Reload fitting requires static data."),
            ReloadEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit);
    }

    private CompiledFit? RemoteCapacitorFit(StaticData? data)
    {
        if (RemoteCapacitorEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Remote capacitor fitting needs static data."),
            RemoteCapacitorEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit, [854, 2116]);
    }

    private CompiledFit? RepairFit(StaticData? data)
    {
        if (RepairEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Repair fitting requires static data."),
            RepairEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit, [854, 2116]);
    }

    private CompiledFit? WarpFit(StaticData? data)
    {
        if (WarpEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Warp fitting requires static data."),
            WarpEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit, [104, 872]);
    }

    private CompiledFit? WebFit(StaticData? data)
    {
        if (WebEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Web fitting requires static data."),
            WebEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit, [872, 2115]);
    }

    private CompiledFit? PainterFit(StaticData? data)
    {
        if (PainterEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Painter fitting requires static data."),
            PainterEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit, [872, 2114]);
    }

    private CompiledFit? DisruptionFit(StaticData? data)
    {
        if (DisruptionEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Disruption fitting requires static data."),
            DisruptionEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit, [872, 2113]);
    }

    private CompiledFit? DampFit(StaticData? data)
    {
        if (DampEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Damp fitting requires static data."),
            DampEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit, [872, 2112]);
    }

    private CompiledFit? EcmFit(StaticData? data)
    {
        if (EcmEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("ECM fitting requires static data."),
            EcmEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit, [872, 2253]);
    }

    private CompiledFit? InjectionFit(StaticData? data)
    {
        if (InjectionEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Injection fitting requires static data."),
            InjectionEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit);
    }

    private CompiledFit? NosFit(StaticData? data)
    {
        if (NosEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("NOS fitting requires static data."),
            NosEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit);
    }

    private CompiledFit? NeutralizerFit(StaticData? data)
    {
        if (NeutralizerEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Neutralizer fitting requires static data."),
            NeutralizerEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit);
    }

    private CompiledFit? DroneFit(StaticData? data)
    {
        if (DroneEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Drone fitting requires static data."),
            DroneEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return FitCompiler.Compile(data, parsed.Fit);
    }

    private CombatMotionInput? Motion(StaticData? data)
    {
        if (MotionEft is null) return null;
        var parsed = Eft.Parse(data ?? throw new InvalidDataException("Motion fitting requires static data."),
            MotionEft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidDataException(string.Join("; ", parsed.Errors));
        return new(FitCompiler.Compile(data, parsed.Fit), MotionThrust ?? Vec3.Zero);
    }
}
