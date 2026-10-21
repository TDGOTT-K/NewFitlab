using System.Text.Json;
using NEngine.Data;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Capacitor;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Fitted;
using NEngine.Rules.Eve.Combat.Cycles;
using NEngine.Rules.Eve.Combat.Damp;
using NEngine.Rules.Eve.Combat.Disruption;
using NEngine.Rules.Eve.Combat.Ecm;
using NEngine.Rules.Eve.Combat.Injection;
using NEngine.Rules.Eve.Combat.Neutralizers;
using NEngine.Rules.Eve.Combat.Nos;
using NEngine.Rules.Eve.Combat.Painter;
using NEngine.Rules.Eve.Combat.RemoteCapacitor;
using NEngine.Rules.Eve.Combat.Repairs;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Warp;
using NEngine.Rules.Eve.Combat.Web;

namespace NEngine.Host;

// Schema21 reads actual consumers and the same settled AttributeProgram; no reference-derived formulas.
internal static class SourceHeatProjection
{
    internal static EveModule Owner(ModuleKind kind) => kind switch
    {
        ModuleKind.LocalRepair or ModuleKind.RemoteRepair => EveModule.Repairs,
        ModuleKind.Neutralizer => EveModule.Neutralizers, ModuleKind.Nos => EveModule.Nos,
        ModuleKind.Injection => EveModule.Injection, ModuleKind.RemoteCapacitor => EveModule.RemoteCapacitor,
        ModuleKind.Ecm => EveModule.Ecm, ModuleKind.SensorDamp => EveModule.Damp,
        ModuleKind.TrackingDisruption => EveModule.Disruption, ModuleKind.WarpDisruption => EveModule.Warp,
        ModuleKind.StasisWeb => EveModule.Web, ModuleKind.TargetPainter => EveModule.Painter,
        _ => EveModule.Turrets,
    };

    internal static int Code(ModuleKind kind, bool activate) => kind switch
    {
        ModuleKind.Turret or ModuleKind.Missile => activate ? 3 : 5,
        ModuleKind.SensorDamp => activate ? 91 : 3,
        ModuleKind.TrackingDisruption or ModuleKind.WarpDisruption or ModuleKind.StasisWeb
            or ModuleKind.TargetPainter => activate ? 4 : 3,
        _ => activate ? 91 : 90,
    };

    internal static void Observe(Simulation sim, CombatDefinition definition, StaticData data, JsonElement input,
        long time, IDictionary<string, double> result)
    {
        T Api<T>(EveModule owner) where T : class => sim.Api<T>(EveModules.Id(owner));
        var fitted = Api<FittedApi>(EveModule.Fitted);
        var heat = Api<ThermalApi>(EveModule.Fitted);
        var defense = Api<DefenseApi>(EveModule.Defense);
        var capacitor = Api<CapacitorApi>(EveModule.Capacitor);
        for (var s = 0; s < definition.Ships.Length; s++)
        {
            var ship = definition.Ship(s);
            var body = definition.Ships[s];
            var native = input.GetProperty("ships").EnumerateArray()
                .Single(i => i.GetProperty("id").GetString() == body.Id);
            var prefix = time + "/ships/" + body.Id + "/";
            foreach (var (key, value) in new[] { ("maxSpeed", fitted.MaxSpeed(ship)),
                ("lockRange", fitted.LockRange(ship)), ("scanResolutionMm", fitted.ScanResolution(ship)),
                ("signatureRadiusMeters", fitted.Signature(ship)), ("warpStatus", fitted.WarpStatus(ship)) })
                if (native.GetProperty("capabilities").GetProperty(key).ValueKind == JsonValueKind.Number)
                    result[prefix + "consumers/" + key] = value;
            result.Remove(prefix + "destroyed");
            if (input.TryGetProperty("nativeMissileFlightExcluded", out var excluded) && excluded.EnumerateArray()
                .Any(t => t.GetString() == body.Id))
                foreach (var hp in new[] { "shield", "armor", "hull" }) result.Remove(prefix + hp);
            result[prefix + "shieldCapacity"] = defense.Capacity(ship, RepairLayer.Shield);
            result[prefix + "shieldSeconds"] = defense.RechargeSeconds(ship);
            result[prefix + "capacitorCapacity"] = capacitor.Capacity(ship);
            result[prefix + "capacitorSeconds"] = capacitor.RechargeSeconds(ship);
            foreach (var layer in new[] { RepairLayer.Shield, RepairLayer.Armor, RepairLayer.Hull })
            {
                var path = prefix + layer.ToString().ToLowerInvariant() + "/";
                var resonance = defense.Resonances(ship, layer);
                result[path + "capacity"] = defense.Capacity(ship, layer);
                result[path + "em"] = resonance.Em; result[path + "ex"] = resonance.Explosive;
                result[path + "ki"] = resonance.Kinetic; result[path + "th"] = resonance.Thermal;
            }
            var thermal = body.Fitted?.Thermal;
            var sampled = native.GetProperty("participant").TryGetProperty("moduleThermalDamageExperiment",
                out var experiment) && experiment.ValueKind == JsonValueKind.Object;
            if (!sampled)
                foreach (var rack in new[] { "high", "mid", "low" }) result.Remove(prefix + "heat/" + rack);
            if (thermal is not null && sampled)
                for (var m = 0; m < thermal.Members.Length; m++)
                {
                    var path = time + "/members/" + body.Id + "/"
                        + HeatCombatCase.Identity(data, native, thermal.Members[m].Path) + "/";
                    var row = heat.Read(ship, m);
                    result[path + "hitpoints"] = row.Hitpoints;
                    result[path + "burnedAtUs"] = row.BurnedAtUs;
                }
            if (input.GetProperty("sourceHeat").TryGetProperty(body.Id, out var attributes))
                foreach (var attribute in attributes.EnumerateArray())
                {
                    var key = attribute.GetString()!;
                    if (!native.GetProperty("capabilities").GetProperty("nativeGraphTraces")
                        .TryGetProperty(key, out _)) continue;
                    var parts = key.Split('/');
                    var attr = int.Parse(parts[1]);
                    if (parts[0] == "ship") result[prefix + "attributes/" + key] = fitted.Hull(ship, attr, double.NaN);
                    else
                    {
                        var m = Enumerable.Range(0, definition.Modules.Length).Single(m =>
                            definition.Modules[m].Ship == s && definition.Modules[m].Id == parts[0][7..]);
                        result[prefix + "attributes/" + key] = fitted.Source(definition.Module(m), attr,
                            SourceScalar(definition.Modules[m], attr));
                    }
                }
        }
        for (var m = 0; m < definition.Modules.Length; m++)
        {
            var entity = definition.Module(m);
            var module = fitted.Resolve(entity);
            var row = Read(sim, module.Kind, entity);
            var path = time + "/modules/" + definition.Ships[module.Ship].Id + "/" + module.Id + "/";
            if (module.Kind == ModuleKind.Turret)
            {
                result[path + "recipient/turretTracking"] = fitted.Tracking(entity);
                result[path + "recipient/range"] = fitted.Optimal(entity);
                result[path + "recipient/turretFalloff"] = fitted.Falloff(entity);
            }
            result[path + "active"] = Api<CycleControlApi>(Owner(module.Kind)).Read(entity).DesiredActive ? 1 : 0;
            result[path + "activations"] = row.Activations;
            result[path + "readyAtUs"] = row.Ready;
            result[path + "ammo"] = row.Ammo;
            var native = input.GetProperty("ships").EnumerateArray()
                .Single(s => s.GetProperty("id").GetString() == definition.Ships[module.Ship].Id);
            if (!native.GetProperty("participant").TryGetProperty("moduleOverloadExperiment", out var enrolled)
                || enrolled.ValueKind != JsonValueKind.Array
                || !enrolled.EnumerateArray().Any(e => e.GetString() == module.Id)) continue;
            var thermal = heat.Read(definition.Ship(module.Ship), module.ThermalMember);
            result[path + "requested"] = thermal.Requested ? 1 : 0;
            result[path + "applied"] = thermal.Applied ? 1 : 0;
        }
    }

    private static double SourceScalar(FittedModule module, int attr) => attr switch
    {
        6 => module.CapacitorCost, 51 or 73 => module.CycleUs / 1000d, 54 => module.Range,
        68 or 84 => module.RepairAmount, 97 => module.Neutralizer!.Amount,
        90 => module.Nos?.Amount ?? 0, 20 => module.WebPercent!.Value, 554 => module.PainterPercent!.Value,
        _ => double.NaN,
    };

    private static (long Ready, long Activations, int Ammo) Read(Simulation sim, ModuleKind kind, EntityId entity)
    {
        T Api<T>(EveModule owner) where T : class => sim.Api<T>(EveModules.Id(owner));
        switch (kind)
        {
            case ModuleKind.Turret: case ModuleKind.Missile:
                var t = Api<TurretApi>(EveModule.Turrets).Read(entity); return (t.ReadyAtUs, t.Activations, t.Ammo);
            case ModuleKind.LocalRepair: case ModuleKind.RemoteRepair:
                var r = Api<RepairApi>(EveModule.Repairs).Read(entity); return (r.ReadyAtUs, r.Activations, 0);
            case ModuleKind.Neutralizer:
                var n = Api<NeutralizerApi>(EveModule.Neutralizers).Read(entity);
                return (n.ReadyAtUs, n.Activations, 0);
            case ModuleKind.Nos:
                var nos = Api<NosApi>(EveModule.Nos).Read(entity); return (nos.ReadyAtUs, nos.Activations, 0);
            case ModuleKind.RemoteCapacitor:
                var c = Api<RemoteCapacitorApi>(EveModule.RemoteCapacitor).Read(entity);
                return (c.ReadyAtUs, c.Activations, 0);
            case ModuleKind.Injection:
                var i = Api<InjectionApi>(EveModule.Injection).Read(entity);
                return (i.ReadyAtUs, i.Activations, i.Ammo);
            case ModuleKind.Ecm:
                var e = Api<EcmApi>(EveModule.Ecm).Read(entity); return (e.ReadyAtUs, e.Activations, 0);
            case ModuleKind.SensorDamp:
                var d = Api<DampApi>(EveModule.Damp).Read(entity); return (d.ReadyAtUs, d.Activations, 0);
            case ModuleKind.TrackingDisruption:
                var td = Api<DisruptionApi>(EveModule.Disruption).Read(entity);
                return (td.ReadyAtUs, td.Activations, 0);
            case ModuleKind.WarpDisruption:
                var w = Api<WarpApi>(EveModule.Warp).Read(entity); return (w.ReadyAtUs, w.Activations, 0);
            case ModuleKind.StasisWeb:
                var web = Api<WebApi>(EveModule.Web).Read(entity); return (web.ReadyAtUs, web.Activations, 0);
            case ModuleKind.TargetPainter:
                var p = Api<PainterApi>(EveModule.Painter).Read(entity); return (p.ReadyAtUs, p.Activations, 0);
            default: throw new InvalidDataException("Unadmitted source family.");
        }
    }
}
