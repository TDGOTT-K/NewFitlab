using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Admission;

namespace NEngine.Host.CombatReplay;

internal static class ScenarioReceivers
{
    internal static bool Supported(CombatModuleInput module, CombatShipInput ship, CombatShipInput target,
        IReadOnlyDictionary<string, CompiledFit> fits, int disruptors, bool checkRuntime = true)
    {
        var hull = fits[target.Id].Evaluate().Items["ship"];
        var receiver = module.Kind switch
        {
            ModuleKind.StasisWeb => 2115, ModuleKind.TargetPainter => 2114,
            ModuleKind.SensorDamp => 2112, ModuleKind.TrackingDisruption => 2113,
            _ => 0,
        };
        var rejected = receiver != 0 && (hull[receiver] != 1 || hull[872] != 0);
        if (checkRuntime && module.Kind is ModuleKind.SensorDamp or ModuleKind.TrackingDisruption)
            rejected |= ship.Velocity != Vec3.Zero || target.Velocity != Vec3.Zero
                || (ship.Position - target.Position).Length() > module.Range;
        if (module.Kind == ModuleKind.Ecm)
            rejected |= Enumerable.Range(208, 4).Count(a => hull[a] > 0) != 1 || hull[2253] is < 0 or > 1;
        rejected |= checkRuntime && module.Kind == ModuleKind.TrackingDisruption && disruptors > 1;
        rejected |= module.Kind == ModuleKind.Nos
            && fits[ship.Id].Evaluate().Items[module.Id].GetValueOrDefault(1945) != 0;
        rejected |= module.Kind is ModuleKind.RemoteRepair or ModuleKind.RemoteCapacitor
            && (target.Team != ship.Team || hull[854] != 0 || hull[872] != 0
                || !double.IsFinite(hull[2116]) || hull[2116] < 0);
        if (checkRuntime && module.Kind == ModuleKind.RemoteRepair)
        {
            var distance = (ship.Position - target.Position).Length();
            rejected |= distance > module.Range && distance <= module.Range + 3 * module.Falloff;
            rejected |= module.Falloff != 0 && (ship.Velocity != Vec3.Zero || target.Velocity != Vec3.Zero);
        }
        return !rejected;
    }
}
