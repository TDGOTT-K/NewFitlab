using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Missiles;

namespace NEngine.Host;

/// <summary>Schema 3 projects actual flight state and fitted Pyfa range; reference answers are independent.</summary>
public static class CombatMissileObservations
{
    public static void Project(Simulation simulation, EntityId weapon, MissileParameters p, string path,
        IDictionary<string, double> result)
    {
        var row = simulation.Api<MissileApi>(EveModules.Id(EveModule.Missiles)).Read(weapon);
        var prefix = path + "missile/";
        result[prefix + "x"] = row.Position.X;
        result[prefix + "y"] = row.Position.Y;
        result[prefix + "z"] = row.Position.Z;
        result[prefix + "speed"] = row.Speed;
        result[prefix + "sample"] = row.Sample;
        result[prefix + "lifetimeUs"] = row.LifetimeUs;
        result[prefix + "signature"] = row.Signature;
        result[prefix + "targetSpeed"] = row.TargetSpeed;
        result[prefix + "factor"] = row.Factor;
        result[prefix + "damage"] = row.Damage;
        result[prefix + "impacts"] = row.Impacts;
        result[prefix + "expiries"] = row.Expiries;
        result[prefix + "flying"] = row.Flying;
        var range = MissileMath.MaxRange(p);
        result[prefix + "rangeLower"] = range.Lower;
        result[prefix + "rangeHigher"] = range.Higher;
        result[prefix + "rangeHigherChance"] = range.HigherChance;
    }
}
