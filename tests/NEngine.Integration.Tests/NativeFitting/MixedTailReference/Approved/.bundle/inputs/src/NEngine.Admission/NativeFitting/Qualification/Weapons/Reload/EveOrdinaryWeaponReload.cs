using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public static class EveOrdinaryWeaponReload
{
    public static EveOrdinaryWeaponReloadResult Project(EveOrdinaryWeaponReloadInputs inputs)
    {
        var capacity = inputs.CapacityRead.Value!.Value;
        var volume = inputs.ChargeVolumeRead.Value!.Value;
        var reload = AttributeScalarArithmetic.IeeeDivide(inputs.ReloadRead.Value!.Value, 1000);
        var damage = inputs.Final.VolleyDamage; var cycle = inputs.Final.CycleSeconds;
        if (!double.IsFinite(capacity) || capacity <= 0 || capacity > 1e9
            || !double.IsFinite(volume) || volume <= 0 || volume > 1e9)
            return Reject(inputs, EveOrdinaryWeaponReloadFailureKind.Volume, "EVE_RELOAD_VOLUME",
                "Explicit finite positive magazine and charge volumes required.");
        var divisor = (decimal)volume;
        if (divisor == 0)
            return Reject(inputs, EveOrdinaryWeaponReloadFailureKind.VolumePrecision, "EVE_RELOAD_VOLUME",
                "Charge volume is below decimal representation precision.");
        if (AttributeScalarArithmetic.IeeeDivide(capacity, volume) > 100001)
            return Reject(inputs, EveOrdinaryWeaponReloadFailureKind.CapacityLimit, "EVE_RELOAD_CAPACITY",
                "Magazine exceeds supported capacity.");
        var count = decimal.Floor((decimal)capacity / divisor);
        if (count < 1 || count > 100000)
            return Reject(inputs, EveOrdinaryWeaponReloadFailureKind.CapacityCount, "EVE_RELOAD_CAPACITY",
                "Magazine must contain 1..100000 charges.");
        if (!double.IsFinite(reload) || reload < 0 || !double.IsFinite(damage) || damage < 0
            || !double.IsFinite(cycle) || cycle <= 0)
            return Reject(inputs, EveOrdinaryWeaponReloadFailureKind.ReloadProjection, "RELOAD_PROJECTION",
                "Positive activation count and cycle, nonnegative finite damage/reload required.");
        var numerator = AttributeScalarArithmetic.Multiply(damage, (int)count);
        var denominator = AttributeScalarArithmetic.Add(
            AttributeScalarArithmetic.Multiply((int)count, cycle), reload);
        var dps = AttributeScalarArithmetic.IeeeDivide(numerator, denominator);
        var fault = AttributeScalarArithmetic.Finite(dps);
        if (fault != AttributeFault.None)
            return new(inputs, null, new(EveOrdinaryWeaponReloadFailureKind.ConsumerArithmetic,
                "NON_FINITE", "Non-finite number.", dps, fault));
        return new(inputs, new(inputs, (int)count, reload, dps), null);
    }

    private static EveOrdinaryWeaponReloadResult Reject(EveOrdinaryWeaponReloadInputs inputs,
        EveOrdinaryWeaponReloadFailureKind kind, string code, string message)
        => new(inputs, null, new(kind, code, message));
}
