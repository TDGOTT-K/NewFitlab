using System.Globalization;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Turrets;
using NEngine.Rules.Eve.Combat.Fitted;

namespace NEngine.Host;

/// <summary>Cold shot projection for C2's first volley at time zero.</summary>
internal static class CombatShotObservations
{
    internal static void Project(CombatDefinition definition, FittedApi fitted, DomainEvent e,
        IDictionary<int, long> ordinals, IDictionary<string, double> stats)
    {
        var source = HullEndpoint(definition, e.Source);
        var target = HullEndpoint(definition, e.Target);
        ref readonly var module = ref definition.ModuleOf(e.Subject);
        var ordinal = ordinals.TryGetValue(e.Subject.Index, out var previous) ? previous + 1 : 1;
        ordinals[e.Subject.Index] = ordinal;
        var angular = TurretMath.Angular(source.Position, source.Velocity, target.Position, target.Velocity,
            out var distance);
        var path = e.TimeUs.ToString(CultureInfo.InvariantCulture) + "/shots/"
            + definition.Name(e.Source) + "/" + module.Id
            + "/" + ordinal.ToString(CultureInfo.InvariantCulture) + "/";
        stats[path + "chance"] = TurretMath.Chance(distance, angular, fitted.Signature(e.Target),
            fitted.Optimal(e.Subject), fitted.Tracking(e.Subject), module.SignatureResolution,
            fitted.Falloff(e.Subject));
        stats[path + "sample"] = module.HitSample!.Sample(ordinal);
        stats[path + "hit"] = e.Reason == (int)EveReason.Miss ? 0 : 1;
        stats[path + "wrecking"] = e.Reason == (int)EveReason.Wrecking ? 1 : 0;
        stats[path + "multiplier"] = e.Value / module.Damage;
        stats[path + "damage"] = e.Value;
    }

    /// <summary>
    /// Schema 2 exposes hull turret shots; drone lifecycle observations belong to schema 4.
    /// Reject independent endpoints before indexing hull definitions or updating shot ordinals.
    /// </summary>
    private static ShipDefinition HullEndpoint(CombatDefinition definition, EntityId entity)
    {
        if (definition.IsDrone(entity))
            throw new InvalidDataException(
                "Schema 2 shot observations do not support drone endpoints: " + definition.Name(entity));
        return definition.Ships[definition.ShipOrdinal(entity)];
    }
}
