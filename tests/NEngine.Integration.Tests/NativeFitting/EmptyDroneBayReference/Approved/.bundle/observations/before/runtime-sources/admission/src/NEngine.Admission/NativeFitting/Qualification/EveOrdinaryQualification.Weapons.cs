using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public static partial class EveOrdinaryQualification
{
    private static EveOrdinaryQualificationResult ConsumeWeapons(EveOrdinaryQualificationPlan plan,
        EveNativeQualificationSession session, List<EveOrdinaryQualificationDiagnostic> diagnostics,
        List<EveOrdinaryQualificationDiagnostic> warnings, List<EveOrdinaryQualificationResource> resources)
    {
        var completed = new List<EveOrdinaryCompletedWeaponCheck>();
        EveOrdinaryQualificationFailure? failure = null;
        foreach (var pair in plan.WeaponPlan!.Pairs)
        {
            failure = ConsumeFinalPair(pair, session, out var final);
            if (failure is not null) break;
            completed.Add(final!);
        }
        return new(plan, failure, diagnostics, warnings, resources, session.Reads, completed);
    }

    internal static EveOrdinaryQualificationFailure? ConsumeFinalPair(EveOrdinaryWeaponPairPlan pair,
        EveNativeQualificationSession session, out EveOrdinaryCompletedWeaponCheck? final)
    {
        final = null;
        EveOrdinaryQualificationFailure? failure = null;
        var reader = new EveOrdinaryWeaponPairReader(pair, session);
        var reads = new List<EveNativeQualificationRead>();
        var damageReads = new List<EveNativeQualificationRead>();
        var components = new double[4];
        var turret = pair.CompletedPair.Family == EveOrdinaryChargeFamily.ConventionalTurret;
        for (var i = 0; i < components.Length; i++)
        {
            var damage = Read();
            if (failure is not null) return failure;
            damageReads.Add(damage);
            EveNativeQualificationRead? multiplier = null;
            if (turret)
            {
                multiplier = Read();
                if (failure is not null) return failure;
                damageReads.Add(multiplier);
            }
            var left = damage.Value!.Value;
            var right = multiplier?.Value ?? 1.0;
            var fault = AttributeScalarArithmetic.FiniteMultiply(left, right, out components[i]);
            if (fault != AttributeFault.None)
            {
                Arithmetic(EveOrdinaryWeaponOperation.FiniteMultiply,
                    multiplier is null ? [damage] : [damage, multiplier], [left, right], components[i], fault);
                return failure;
            }
        }
        var cycleRead = Read();
        if (failure is not null) return failure;
        var cycle = AttributeScalarArithmetic.IeeeDivide(cycleRead.Value!.Value, 1000.0);
        if (cycle <= 0 || components.Any(c => c < 0))
        {
            Rule(EveOrdinaryQualificationFailureKind.WeaponValue, "EVE_WEAPON_VALUE",
                pair.Installation.InstanceId);
            return failure;
        }
        var sumFault = AttributeScalarArithmetic.OrderedSumFinite(components, out var volley);
        if (sumFault != AttributeFault.None)
        {
            Arithmetic(EveOrdinaryWeaponOperation.OrderedSumFinite, damageReads, components, volley, sumFault);
            return failure;
        }
        EveOrdinaryTurretParameters? turretParameters = null;
        EveOrdinaryMissileParameters? missileParameters = null;
        if (turret)
        {
            var optimal = Read(); if (failure is not null) return failure;
            var tracking = Read(); if (failure is not null) return failure;
            var resolution = Read(); if (failure is not null) return failure;
            var falloff = Read(); if (failure is not null) return failure;
            var t = tracking.Value!.Value; var r = resolution.Value!.Value; var f = falloff.Value!.Value;
            if (!double.IsFinite(t) || t <= 0 || !double.IsFinite(r) || r <= 0
                || !double.IsFinite(f) || f < 0)
            {
                Rule(EveOrdinaryQualificationFailureKind.WeaponParameters, "TURRET_PARAMETERS",
                    "Positive tracking/resolution and nonnegative falloff required.");
                return failure;
            }
            turretParameters = new(optimal.Value!.Value, t, r, f);
        }
        else
        {
            var radius = Read(); if (failure is not null) return failure;
            var velocity = Read(); if (failure is not null) return failure;
            var factor = Read(); if (failure is not null) return failure;
            var r = radius.Value!.Value; var v = velocity.Value!.Value; var f = factor.Value!.Value;
            if (!double.IsFinite(r) || r <= 0 || !double.IsFinite(v) || v <= 0 || !double.IsFinite(f) || f <= 0)
            {
                Rule(EveOrdinaryQualificationFailureKind.WeaponParameters, "MISSILE_APPLICATION_PARAMETERS",
                    "Positive finite explosion radius, velocity and reduction exponent required.");
                return failure;
            }
            missileParameters = new(r, v, f);
        }
        final = new(pair, components, cycle, volley, turretParameters, missileParameters, reads);
        return null;

        EveNativeQualificationRead Read()
        {
            var expected = pair.Roots[reads.Count];
            var read = reader.ReadNext(expected);
            failure = reader.Failure;
            if (read.Status != EveNativeQualificationStatus.Unsupported) reads.Add(read);
            return read;
        }
        void Rule(EveOrdinaryQualificationFailureKind kind, string code, string message)
            => failure = new(kind, code, message)
            { WeaponContext = new(pair, EveOrdinaryWeaponOperation.None, reads, [], null, AttributeFault.None) };
        void Arithmetic(EveOrdinaryWeaponOperation operation, IReadOnlyList<EveNativeQualificationRead> operands,
            double[] values, double value, AttributeFault fault)
            => failure = new(EveOrdinaryQualificationFailureKind.ConsumerArithmetic,
                "NON_FINITE", "Non-finite number.")
            { WeaponContext = new(pair, operation, operands, values, value, fault) };
    }
}
