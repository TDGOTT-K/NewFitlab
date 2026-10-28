using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Kernel.Determinism;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Host;

internal static class CombatBenchmarkFleet
{
    internal static CombatSession Compile(StaticData data, string name, int count)
    {
        var ships = new CombatShipInput[count];
        for (var i = 0; i < count; i++)
        {
            var kind = name == "mixed" ? (i / 2) % 4 : 0;
            var side = i % 2 == 0 ? -1 : 1;
            var target = name == "focus" ? count - 1 : Enemy(i, count);
            if (name == "mixed") target = i ^ 1; // Opposing ships of the same hull stay in lock range.
            var direction = Direction(i);
            var position = direction * (1000 + (i * 7919 % 4000));
            var thrust = new Vec3(-direction.Y, direction.X, direction.Z * 0.25);
            thrust *= 0.95 / thrust.Length();
            var team = name == "focus" ? (i == count - 1 ? "b" : "a") : (side < 0 ? "a" : "b");
            ships[i] = Ship(data, kind, i, target, team, position, thrust, name != "mixed",
                name == "focus" && i == count - 1);
        }
        var admitted = CombatAdmission.Compile(new(CombatBenchmarkScenario.Seed, ships));
        var session = admitted.Value ?? throw new InvalidOperationException($"{admitted.Error}: {admitted.Location}");
        return CombatBenchmarkAdapter.Wrap(session, name == "staggered");
    }

    private static int Enemy(int i, int count)
    {
        var enemies = i % 2 == 0 ? count / 2 : (count + 1) / 2;
        return 2 * ((i / 2 * 17 + 3) % enemies) + (i % 2 == 0 ? 1 : 0);
    }

    // A fixed integer sequence and DetMath generate points inside a 10 km diameter sphere.
    private static Vec3 Direction(int i)
    {
        var z = 2 * ((i * 3571 + 101) % 10007) / 10007.0 - 1;
        var azimuth = CombatBenchmarkAdapter.UnitTurn(((i * 7919 + 8008) % 10009) / 10009.0);
        var radius = DetMath.Sqrt(1 - z * z);
        return new(radius * azimuth.X, radius * azimuth.Y, z);
    }

    private static CombatShipInput Ship(StaticData data, int kind, int i, int target, string team,
        Vec3 position, Vec3 thrust, bool dense, bool victim)
    {
        // Short optimal puts part of the dense geometry into falloff; tracking sees actual fitted motion.
        var text = dense ? CombatBenchmarkScenario.Eft.Replace("Dual 250mm Railgun II", "Ion Blaster Cannon II",
            StringComparison.Ordinal) : CombatBenchmarkFits.Eft(kind);
        var eft = NEngine.Dogma.Fit.Eft.Parse(data, text, SkillProfile.AllFive);
        var parsed = eft.Fit ?? throw new InvalidOperationException(string.Join("; ", eft.Errors));
        var repairRack = kind == 3 ? Rack.Med : Rack.Low;
        parsed = parsed with { Modules = parsed.Modules.Select(m => m.Rack == Rack.High
            || (m.Rack == repairRack && m.Index == 0) ? m with { State = ModuleState.Active } : m).ToArray() };
        var fit = FitCompiler.Compile(data, parsed);
        var result = fit.Evaluate();
        if (fit.Program is null || result.Issues.Any(x => x.Severity == IssueSeverity.Error
            || x.Code is "ATTRIBUTE_FAULT" or "UNSUPPORTED"))
            throw new InvalidOperationException(string.Join("; ", result.Issues.Select(x => x.Message)));
        double A(string path, int attribute) => result.Items[path].TryGetValue(attribute, out var value)
            ? value : data.Attribute(attribute).DefaultValue;
        double H(int attribute) => A("ship", attribute);
        var modules = new List<CombatModuleInput>();
        foreach (var input in parsed.Modules)
        {
            var path = FitInput.Path(input);
            if (input.Rack == Rack.High && !victim)
            {
                var charge = path + "/charge";
                var profile = new DamageVector(A(charge, 114), A(charge, 116), A(charge, 117), A(charge, 118));
                var magazine = MagazineCapacity.FromVolumes(A(path, 38), A(charge, 161));
                modules.Add(new(path, ModuleKind.Turret, true, Id(target), A(path, 64) * profile.Total,
                    Us(A(path, 51)), A(path, 54), A(path, 6), profile, Tracking: A(path, 160),
                    SignatureResolution: A(path, 620), Falloff: A(path, 158), Ammo: magazine, AmmoPerActivation: 1,
                    ReloadCapacity: magazine, ReloadDurationUs: Us(A(path, 1795)),
                    AutomaticReload: true, ReloadReserve: 10_000));
            }
            else if (input.Rack == repairRack && input.Index == 0)
                modules.Add(new(path, ModuleKind.LocalRepair, true, null, 0,
                    Us(A(path, 73)), 0, A(path, 6), default,
                    RepairLayer: kind == 3 ? RepairLayer.Shield : RepairLayer.Armor,
                    RepairAmount: A(path, kind == 3 ? 68 : 84), RepairAtEnd: kind != 3));
        }
        CombatLayerInput Layer(int hp, int em, int explosive, int kinetic, int thermal) =>
            new(H(hp), H(hp) * 0.8, new(H(em), H(explosive), H(kinetic), H(thermal)));
        // Fixture hull buffer avoids unsupported destruction without reducing incoming damage or module work.
        // 1e9 HP exceeds even 200 ships' maximum possible wrecking damage over the full measurement.
        var hull = new CombatLayerInput(1e9, 1e9, new(H(113), H(111), H(109), H(110)));
        return new(Id(i), team, position, Vec3.Zero,
            H(552), H(76), 1, H(482), H(55) / 1000, H(482), H(479) / 1000,
            Layer(263, 271, 272, 273, 274), Layer(265, 267, 268, 269, 270), hull,
            victim ? [] : [Id(target)], modules, new(fit, thrust));
    }

    private static long Us(double milliseconds) => checked((long)(milliseconds * 1000));
    private static string Id(int i) => "ship-" + i.ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
}
