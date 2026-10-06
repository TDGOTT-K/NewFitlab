using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryWeaponTailConsumption
{
    internal static EveOrdinaryQualificationResult Consume(EveOrdinaryQualificationPlan plan,
        EveNativeQualificationSession session, List<EveOrdinaryQualificationDiagnostic> diagnostics,
        List<EveOrdinaryQualificationDiagnostic> warnings, List<EveOrdinaryQualificationResource> resources)
    {
        var finals = new List<EveOrdinaryCompletedWeaponCheck>();
        var flights = new List<EveOrdinaryCompletedMissileFlight>();
        var tails = new List<EveOrdinaryCompletedWeaponTail>();
        EveOrdinaryQualificationFailure? failure = null;
        foreach (var pair in plan.TailPlan!.Pairs)
        {
            failure = EveOrdinaryQualification.ConsumeFinalPair(pair.PairPlan, session, out var final);
            if (failure is not null) break;
            finals.Add(final!);
            EveOrdinaryCompletedMissileFlight? flight = null;
            if (pair.FlightPlan is { } flightPlan)
            {
                failure = EveOrdinaryQualification.ConsumeFlight(flightPlan, final!, session, out flight);
                if (failure is not null) break;
                flights.Add(flight!);
            }
            failure = ConsumeTail(pair, final!, flight, session, out var tail);
            if (failure is not null) break;
            tails.Add(tail!);
        }
        if (failure is null && plan.EmptyDroneResources)
            return EveOrdinaryEmptyDroneResourceConsumption.Consume(plan, session, diagnostics, warnings,
                resources, finals, flights, tails);
        return new(plan, failure, diagnostics, warnings, resources, session.Reads, finals, flights, tails);
    }

    private static EveOrdinaryQualificationFailure? ConsumeTail(EveOrdinaryWeaponTailPairPlan plan,
        EveOrdinaryCompletedWeaponCheck final, EveOrdinaryCompletedMissileFlight? flight,
        EveNativeQualificationSession session, out EveOrdinaryCompletedWeaponTail? completed)
    {
        completed = null;
        var reads = new List<EveNativeQualificationRead>();
        var reason = plan.Precondition.Reason;
        EveOrdinaryWeaponReloadResult? reload = null;
        if (plan.Precondition.Kind == EveOrdinaryWeaponReloadPreconditionKind.OutsideScope)
            return new(EveOrdinaryQualificationFailureKind.WeaponReload,
                "WEAPON_RELOAD_OUTSIDE_SCOPE", "Crystal reload qualification is outside this scope.")
            { WeaponContext = new(plan.PairPlan, EveOrdinaryWeaponOperation.None, [], [], null, AttributeFault.None) };
        if (plan.Precondition.Kind == EveOrdinaryWeaponReloadPreconditionKind.RequiresSelector)
        {
            var reader = new EveOrdinaryWeaponPairReader(plan.PairPlan, session);
            var selector = Read();
            if (reader.Failure is not null) return reader.Failure;
            session.ResolveReloadSpan(selector);
            if (selector.Value != 1) reason = "ONE_CHARGE_PER_ACTIVATION_REQUIRED";
            else
            {
                var capacity = Read(); if (reader.Failure is not null) return reader.Failure;
                var volume = Read(); if (reader.Failure is not null) return reader.Failure;
                var duration = Read(); if (reader.Failure is not null) return reader.Failure;
                reload = EveOrdinaryWeaponReload.Project(new(final, capacity, volume, duration));
                if (reload.Failure is { } error)
                    return new(error.Kind == EveOrdinaryWeaponReloadFailureKind.ConsumerArithmetic
                            ? EveOrdinaryQualificationFailureKind.ConsumerArithmetic
                            : EveOrdinaryQualificationFailureKind.WeaponReload, error.Code, error.Message)
                    { ReloadContext = reload };
            }

            EveNativeQualificationRead Read()
            {
                var read = reader.ReadNext(plan.Roots[reads.Count]);
                if (read.Status != EveNativeQualificationStatus.Unsupported) reads.Add(read);
                return read;
            }
        }
        var dps = AttributeScalarArithmetic.IeeeDivide(final.VolleyDamage, final.CycleSeconds);
        var fault = AttributeScalarArithmetic.Finite(dps);
        if (fault != AttributeFault.None)
        {
            var sources = final.Reads.Where(r => r.Key.Attribute is 114 or 116 or 117 or 118 or 64 or 51).ToArray();
            return new(EveOrdinaryQualificationFailureKind.ConsumerArithmetic, "NON_FINITE", "Non-finite number.")
            {
                WeaponContext = new(plan.PairPlan, EveOrdinaryWeaponOperation.FiniteDivide, sources,
                    [final.VolleyDamage, final.CycleSeconds], dps, fault),
            };
        }
        completed = new(plan, final, flight, reload, reason, dps, reads);
        return null;
    }
}
