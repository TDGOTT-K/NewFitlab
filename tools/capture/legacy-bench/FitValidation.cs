using NEngine.Data;
using NEngine.Dogma.Fit;

// Compare the independently compiled fit to the frozen scenario values without substituting benchmark answers.
internal static class FitValidation
{
    internal static void Compare(StaticData data, FitInput input, BenchShip ship, List<FitDifference> differences)
    {
        var result = FitCompiler.Compile(data, input).Evaluate();
        if (result.Issues.Any(issue => issue.Severity == IssueSeverity.Error))
            throw new InvalidDataException(string.Join("; ", result.Issues.Select(issue => issue.Message)));
        double A(string path, int id) => result.Items[path].GetValueOrDefault(id, data.Attribute(id).DefaultValue);
        void Check(string path, int id, double expected)
        {
            var actual = A(path, id);
            if (Math.Abs(expected - actual) > 1e-9 * Math.Max(1, Math.Abs(expected)))
                differences.Add(new(ship.Id, path, id, expected, actual));
        }
        Check("ship", 263, ship.Shield.Capacity);
        Check("ship", 265, ship.Armor.Capacity);
        Check("ship", 9, ship.Hull.Capacity);
        Check("ship", 482, ship.CapacitorCapacity);
        Check("ship", 55, ship.CapacitorRechargeSeconds * 1000);
        Check("ship", 479, ship.ShieldRechargeSeconds * 1000);
        Check("ship", 552, ship.SignatureRadius);
        Check("ship", 76, ship.LockRange);
        for (var i = 0; i < ship.Modules.Length; i++)
        {
            var module = ship.Modules[i];
            var path = "high:" + i;
            Check(path, 51, module.CycleUs / 1000.0);
            Check(path, 54, module.Range);
            Check(path, 6, module.CapacitorCost);
            Check(path, 160, module.Tracking);
            Check(path, 620, module.SignatureResolution);
            Check(path, 158, module.Falloff);
            var charge = path + "/charge";
            var damage = A(path, 64) * (A(charge, 114) + A(charge, 116) + A(charge, 117) + A(charge, 118));
            if (Math.Abs(module.Damage - damage) > 1e-9 * Math.Max(1, Math.Abs(module.Damage)))
                differences.Add(new(ship.Id, path, 64, module.Damage, damage));
        }
    }
}

internal sealed record FitDifference(string Ship, string Path, int AttributeId, double Legacy, double New);
