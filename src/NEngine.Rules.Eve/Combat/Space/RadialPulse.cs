using System.Numerics;
using NEngine.Kernel.Determinism;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Defense;

namespace NEngine.Rules.Eve.Combat.Space;

/// <summary>A single scenario-authored pulse. ThermalDamage is raw hitpoints in the selected channel.</summary>
public readonly record struct RadialPulseRequest(double RadiusMetres, double ThermalDamage)
{
    /// <summary>The damage channel applied by Defense. Defaults to thermal.</summary>
    public PulseDamageChannel DamageChannel { get; init; }

    // The 2x divisor leaves headroom for delayed completions and other admitted Defense damage sources.
    public bool IsValid() => double.IsFinite(RadiusMetres) && RadiusMetres > 0
        && DamageChannel is >= PulseDamageChannel.Thermal and <= PulseDamageChannel.Kinetic
        && ThermalDamage > 0 && ThermalDamage <= double.MaxValue / (2 * CombatAdmission.ReplayCommandSeedLimit);
}

public static class RadialPulse
{
    private const int ThermalCode = 13;
    private const int EmCode = 18;
    private const int ExplosiveCode = 19;
    private const int KineticCode = 20;

    public static EventSeed Emit(long timeUs, long orderKey, EntityId ship, in RadialPulseRequest request)
    {
        // Keep both doubles intact and preserve the original thermal seed.
        var code = request.DamageChannel switch
        {
            PulseDamageChannel.Em => EmCode,
            PulseDamageChannel.Explosive => ExplosiveCode,
            PulseDamageChannel.Kinetic => KineticCode,
            _ => ThermalCode,
        };
        return new(timeUs, EvePhases.Id(EvePhase.PreDecisionReload), orderKey, EveModules.Id(EveModule.Space),
            code, ship, BitConverter.DoubleToInt64Bits(request.ThermalDamage), request.RadiusMetres);
    }

    internal static bool IsPulseCode(int code) => code is ThermalCode or EmCode or ExplosiveCode or KineticCode;

    internal static PulseDamageChannel Channel(int code) => code switch
    {
        EmCode => PulseDamageChannel.Em,
        ExplosiveCode => PulseDamageChannel.Explosive,
        KineticCode => PulseDamageChannel.Kinetic,
        _ => PulseDamageChannel.Thermal,
    };

    internal static bool Includes(in Vec3 offset, double radius)
    {
        var scale = Math.Max(DetMath.Abs(offset.X), Math.Max(DetMath.Abs(offset.Y), DetMath.Abs(offset.Z)));
        // A component greater than the radius is already a miss. This also rejects infinite
        // offsets from subtracting finite positions before extracting the normalization exponent.
        if (scale > radius) return false;
        if (scale == 0) return true;

        // Keep the ordinary length calculation and its rounding unchanged for existing replays.
        if (scale is > 1e-150 and < 1e150) return offset.Length() <= radius;
        return IncludesAtExtremeScale(offset, radius, scale);
    }

    private static bool IncludesAtExtremeScale(in Vec3 offset, double radius, double largest)
    {
        // Dividing by the largest component rounds each coordinate and the radius independently.
        // At an inclusive boundary that error can move an exact contact outside the sphere.
        // Normalize the largest component to [1, 2) with a binary exponent instead. This keeps
        // the ordered sum of squares in range and preserves the significant bits of the inputs.
        var bits = (ulong)BitConverter.DoubleToInt64Bits(largest);
        var biasedExponent = (int)(bits >> 52);
        // For subnormals the highest set fraction bit counts from the 2^-1074 unit.
        var shift = biasedExponent == 0 ? 1074 - BitOperations.Log2(bits) : 1023 - biasedExponent;
        var scaled = new Vec3(
            DetMath.ScaleB(offset.X, shift),
            DetMath.ScaleB(offset.Y, shift),
            DetMath.ScaleB(offset.Z, shift));
        // Compare in the normalized domain to avoid rounding the length back to a subnormal.
        // A radius that overflows after scaling still includes every normalized offset.
        var scaledRadius = DetMath.ScaleB(radius, shift);
        return scaled.Length() <= scaledRadius;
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
        ResolvePulse(context, defense, source, source, origin, item.Data.Value, amount,
            RadialPulse.Channel(item.Data.Code));
    }

    private void ResolvePulse(ModuleContext context, DefenseApi defense, EntityId source, EntityId excluded,
        in Vec3 origin, double radius, double amount, PulseDamageChannel channel, long commandSeq = -1)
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
