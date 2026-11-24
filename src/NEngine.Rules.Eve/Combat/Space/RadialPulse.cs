using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Defense;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>A single scenario-authored pulse. Damage is raw thermal hitpoints before Defense.</summary>
public readonly record struct RadialPulseRequest(double RadiusMetres, double ThermalDamage)
{
    // The 2x divisor leaves headroom for delayed completions and other admitted Defense damage sources.
    public bool IsValid() => double.IsFinite(RadiusMetres) && RadiusMetres > 0
        && ThermalDamage > 0 && ThermalDamage <= double.MaxValue / (2 * CombatAdmission.ReplayCommandSeedLimit);
}

public static class RadialPulse
{
    internal const int Code = 13;

    public static EventSeed Emit(long timeUs, long orderKey, EntityId ship, in RadialPulseRequest request) =>
        new(timeUs, EvePhases.Id(EvePhase.PreDecisionReload), orderKey, EveModules.Id(EveModule.Space),
            Code, ship, BitConverter.DoubleToInt64Bits(request.ThermalDamage), request.RadiusMetres);

    internal static bool Includes(in Vec3 offset, double radius)
    {
        var scale = Math.Max(DetMath.Abs(offset.X), Math.Max(DetMath.Abs(offset.Y), DetMath.Abs(offset.Z)));
        if (scale > radius) return false;
        if (scale == 0) return true;
        if (scale is > 1e-150 and < 1e150) return offset.Length() <= radius;
        // Scale extreme inputs before squaring so a finite distance cannot overflow or vanish.
        var scaled = new Vec3(offset.X / scale, offset.Y / scale, offset.Z / scale);
        return scaled.Length() <= radius / scale;
    }
}

internal sealed partial class SpaceModule
{
    private void EmitPulse(in ScheduledEvent item, ModuleContext context)
    {
        var source = item.Data.Entity;
        var defense = context.Api<DefenseApi>(EveModules.Id(EveModule.Defense));
        var inSpace = defense.InSpace(source);
        ProjectionFacts.Command(definition, context, item, source, EntityId.None, EntityId.None,
            inSpace, inSpace ? EveReason.None : EveReason.EntityNotInSpace);
        if (!inSpace) return;

        var origin = Sample(source, context.TimeUs).Position;
        var amount = BitConverter.Int64BitsToDouble(item.Data.Token);
        ResolvePulse(context, defense, source, source, origin, item.Data.Value, amount);
    }

    private void ResolvePulse(ModuleContext context, DefenseApi defense, EntityId source, EntityId excluded,
        in Vec3 origin, double radius, double amount, PulseDamageChannel channel = PulseDamageChannel.Thermal,
        long commandSeq = -1)
    {
        var profile = channel switch
        {
            PulseDamageChannel.Em => new DamageVector(1, 0, 0, 0),
            PulseDamageChannel.Explosive => new DamageVector(0, 1, 0, 0),
            PulseDamageChannel.Kinetic => new DamageVector(0, 0, 1, 0),
            _ => new DamageVector(0, 0, 0, 1),
        };
        for (var i = 0; i < definition.Ships.Length; i++)
        {
            var target = definition.Ship(i);
            if (target == excluded || !defense.InSpace(target)) continue;
            if (!RadialPulse.Includes(Sample(target, context.TimeUs).Position - origin, radius)) continue;
            var cause = context.Emit((int)ProjectionFact.RadialPulseHit, source, target, EntityId.None, amount,
                reason: (int)channel);
            if (commandSeq >= 0)
                ProjectionFacts.CommandIdentity(context, source, target, EntityId.None, cause, commandSeq);
            pulseDamage!.Damage(source, target, EntityId.None, cause, amount, profile);
        }
    }
}
