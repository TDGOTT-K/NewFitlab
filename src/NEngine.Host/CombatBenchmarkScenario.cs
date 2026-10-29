using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Data;
using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;

namespace NEngine.Host;

/// <summary>Fixed all-V capacitor/armor-tanked rail Dominixes: 50 moving, mutually locked pairs.</summary>
public static class CombatBenchmarkScenario
{
    public const int ShipCount = 100;
    public const ulong Seed = 8008;
    public const string Eft = """
        [Dominix, combat-performance-v1]
        Large Armor Repairer II
        Multispectrum Energized Membrane II
        Multispectrum Energized Membrane II
        Damage Control II
        Capacitor Power Relay II
        Capacitor Power Relay II
        Magnetic Field Stabilizer II

        Cap Recharger II
        Cap Recharger II
        Cap Recharger II
        Cap Recharger II
        Cap Recharger II

        Dual 250mm Railgun II, Antimatter Charge L
        Dual 250mm Railgun II, Antimatter Charge L
        Dual 250mm Railgun II, Antimatter Charge L
        Dual 250mm Railgun II, Antimatter Charge L
        Dual 250mm Railgun II, Antimatter Charge L
        Dual 250mm Railgun II, Antimatter Charge L
        """;

    public static CombatSession Compile(StaticData data)
    {
        var parsed = EftInput(data);
        var ships = new CombatShipInput[ShipCount];
        for (var i = 0; i < ships.Length; i++)
        {
            // Compile every ship's actual fitting; each runtime owns its AttributeState.
            var fit = FitCompiler.Compile(data, parsed);
            var result = fit.Evaluate();
            if (fit.Program is null || result.Issues.Any(x => x.Severity == IssueSeverity.Error
                || x.Code == "ATTRIBUTE_FAULT" || x.Code == "UNSUPPORTED"))
                throw new InvalidOperationException(string.Join("; ", result.Issues.Select(x => x.Message)));
            var target = Id(i ^ 1);
            var modules = new List<CombatModuleInput>();
            foreach (var input in parsed.Modules)
            {
                var path = FitInput.Path(input);
                double A(int attribute) => Attribute(data, result, path, attribute);
                if (input.Rack == Rack.High)
                {
                    var charge = path + "/charge";
                    double C(int attribute) => Attribute(data, result, charge, attribute);
                    var profile = new DamageVector(C(114), C(116), C(117), C(118));
                    var magazine = MagazineCapacity.FromVolumes(A(38), C(161));
                    modules.Add(new(path, ModuleKind.Turret, true, target, A(64) * profile.Total,
                        Microseconds(A(51)), A(54), A(6), profile, Tracking: A(160),
                        SignatureResolution: A(620), Falloff: A(158), Ammo: magazine, AmmoPerActivation: 1,
                        ReloadCapacity: magazine, ReloadDurationUs: Microseconds(A(1795)),
                        AutomaticReload: true, ReloadReserve: 10_000));
                }
                else if (input.Rack == Rack.Low && input.Index == 0)
                    modules.Add(new(path, ModuleKind.LocalRepair, true, null, 0, Microseconds(A(73)), 0,
                        A(6), default, RepairLayer: RepairLayer.Armor, RepairAmount: A(84), RepairAtEnd: true));
            }
            double H(int attribute) => Attribute(data, result, "ship", attribute);
            CombatLayerInput Layer(int hp, int em, int explosive, int kinetic, int thermal, double fraction) =>
                new(H(hp), H(hp) * fraction, new(H(em), H(explosive), H(kinetic), H(thermal)));
            var side = i % 2 == 0 ? -1 : 1;
            ships[i] = new(Id(i), side < 0 ? "a" : "b", new(side * 15_000, (i / 2) * 100_000, 0),
                new(0, 0, side * 10), H(552), H(76), 1, H(482), H(55) / 1000, H(482), H(479) / 1000,
                Layer(263, 271, 272, 273, 274, 1), Layer(265, 267, 268, 269, 270, 0.8),
                Layer(9, 113, 111, 109, 110, 1), [target], modules,
                new(fit, new(0.6, side * 0.04, 0.79)));
        }
        var admitted = CombatAdmission.Compile(new(Seed, ships));
        return admitted.Value ?? throw new InvalidOperationException($"{admitted.Error}: {admitted.Location}");
    }

    private static FitInput EftInput(StaticData data)
    {
        var parsed = NEngine.Dogma.Fit.Eft.Parse(data, Eft, SkillProfile.AllFive);
        if (parsed.Fit is null || parsed.Errors.Count != 0)
            throw new InvalidOperationException(string.Join("; ", parsed.Errors));
        return parsed.Fit with { Modules = parsed.Fit.Modules.Select(m =>
            m.Rack == Rack.High || (m.Rack == Rack.Low && m.Index == 0)
                ? m with { State = ModuleState.Active } : m).ToArray() };
    }

    // The compiler allocates declared slots; absent attributes use the SDE definition's default.
    private static double Attribute(StaticData data, FitResult fit, string path, int attribute) =>
        fit.Items[path].TryGetValue(attribute, out var value) ? value : data.Attribute(attribute).DefaultValue;

    private static long Microseconds(double milliseconds) => checked((long)(milliseconds * 1000));
    private static string Id(int i) => "ship-" + i.ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
}
