using NEngine.Kernel.Runtime;

namespace NEngine.Rules.Eve.Combat;

/// <summary>
/// Four EVE damage types. Arithmetic is written component by component in the frozen engine's order
/// (Em, Explosive, Kinetic, Thermal) so that every result is bit-identical; never reorder or vectorize.
/// </summary>
public readonly record struct DamageVector(double Em, double Explosive, double Kinetic, double Thermal)
{
    public static DamageVector Zero => default;

    /// <summary>Frozen <c>DamageVector.Total</c>: left-to-right sum.</summary>
    public double Total => Em + Explosive + Kinetic + Thermal;

    public DamageVector Scale(double f) => new(Em * f, Explosive * f, Kinetic * f, Thermal * f);

    public DamageVector Multiply(in DamageVector r) =>
        new(Em * r.Em, Explosive * r.Explosive, Kinetic * r.Kinetic, Thermal * r.Thermal);

    public static DamageVector operator +(in DamageVector a, in DamageVector b) =>
        new(a.Em + b.Em, a.Explosive + b.Explosive, a.Kinetic + b.Kinetic, a.Thermal + b.Thermal);

    /// <summary>Frozen <c>DamageVector.From(amount, profile)</c>; admission already normalized the profile.</summary>
    public static DamageVector From(double amount, in DamageVector normalizedProfile) =>
        normalizedProfile.Scale(amount);

    /// <summary>Packs a scalar and this vector into a command; receivers unpack with <see cref="Of"/>.</summary>
    public CommandData ToCommand(EntityId source, EntityId target, EntityId subject, int code, long token,
        double value) => new(source, target, subject, code, token, value, Em, Explosive, Kinetic, Thermal);

    public static DamageVector Of(in CommandData data) => new(data.A, data.B, data.C, data.D);
}
