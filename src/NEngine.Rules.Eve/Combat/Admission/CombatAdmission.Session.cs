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
            if (module.Kind != ModuleKind.Turret) continue;
            var samples = new Kernel.Determinism.CompiledSampleKey[ships.Length];
            for (var target = 0; target < ships.Length; target++)
                samples[target] = SampleKeyCompiler.Compile([
                    new("domain", Text: TurretSampleDomain), new("seed", Unsigned: seed),
                    new("source", Text: ships[module.Ship].Id), new("ability", Text: module.Id),
                    new("target", Text: ships[target].Id),
                ], "ordinal");
            modules[m] = module with { TargetSamples = samples };
        }
        return CombatAdmissionError.None;
    }
}
