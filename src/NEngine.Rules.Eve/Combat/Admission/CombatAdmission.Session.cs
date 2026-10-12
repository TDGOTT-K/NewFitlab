using NEngine.Kernel.Admission;

namespace NEngine.Rules.Eve.Combat.Admission;

public static partial class CombatAdmission
{
    private static bool Has(CombatShipInput[] ships, ModuleKind kind)
    {
        foreach (var ship in ships)
            foreach (var module in ship.Modules)
                if (module.Kind == kind) return true;
        return false;
    }

    private static CombatAdmissionError SessionSamples(ulong seed, ShipDefinition[] ships,
        List<FittedModule> modules)
    {
        for (var m = 0; m < modules.Count; m++)
        {
            var module = modules[m];
            if (module.Kind is not (ModuleKind.Turret or ModuleKind.Missile or ModuleKind.Ecm)) continue;
            var samples = new Kernel.Determinism.CompiledSampleKey[ships.Length];
            for (var target = 0; target < ships.Length; target++)
                samples[target] = module.Kind == ModuleKind.Ecm ? SampleKeyCompiler.Compile([
                    new("version", Text: "sha256-canonical-v1"), new("seed", Unsigned: seed),
                    new("source", Text: ships[module.Ship].Id), new("ability", Text: module.Id),
                    new("rule", Text: "ecm"), new("target", Text: ships[target].Id),
                ], "ordinal") : SampleKeyCompiler.Compile([
                    new("domain", Text: module.Kind == ModuleKind.Turret ? TurretSampleDomain : "missile-lifetime-v1"),
                    new("seed", Unsigned: seed),
                    new("source", Text: ships[module.Ship].Id), new("ability", Text: module.Id),
                    new("target", Text: ships[target].Id),
                ], "ordinal");
            modules[m] = module with { TargetSamples = samples };
        }
        return CombatAdmissionError.None;
    }
}
