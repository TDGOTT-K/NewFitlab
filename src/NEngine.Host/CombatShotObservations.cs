using System.Globalization;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Turrets;

namespace NEngine.Host;

/// <summary>Cold shot projection for C2's first volley at time zero.</summary>
internal static class CombatShotObservations
{
    internal static void Project(CombatDefinition definition, DomainEvent e,
        IDictionary<int, long> ordinals, IDictionary<string, double> stats)
    {
        ref readonly var module = ref definition.ModuleOf(e.Subject);
        var ordinal = ordinals.TryGetValue(e.Subject.Index, out var previous) ? previous + 1 : 1;
        ordinals[e.Subject.Index] = ordinal;
        var source = definition.Ships[definition.ShipOrdinal(e.Source)];
        var target = definition.Ships[definition.ShipOrdinal(e.Target)];
        var angular = TurretMath.Angular(source.Position, source.Velocity, target.Position, target.Velocity,
            out var distance);
        var path = e.TimeUs.ToString(CultureInfo.InvariantCulture) + "/shots/"
            + definition.Name(e.Source) + "/" + module.Id
            + "/" + ordinal.ToString(CultureInfo.InvariantCulture) + "/";
        stats[path + "chance"] = TurretMath.Chance(distance, angular, target.SignatureRadius,
            module.Range, module.Tracking, module.SignatureResolution, module.Falloff);
        stats[path + "sample"] = module.HitSample!.Sample(ordinal);
        stats[path + "hit"] = e.Reason == (int)EveReason.Miss ? 0 : 1;
        stats[path + "wrecking"] = e.Reason == (int)EveReason.Wrecking ? 1 : 0;
        stats[path + "multiplier"] = e.Value / module.Damage;
        stats[path + "damage"] = e.Value;
    }
}
