using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public static partial class EveOrdinaryQualification
{
    private static EveOrdinaryQualificationResult ConsumeWeaponFlights(EveOrdinaryQualificationPlan plan,
        EveNativeQualificationSession session, List<EveOrdinaryQualificationDiagnostic> diagnostics,
        List<EveOrdinaryQualificationDiagnostic> warnings, List<EveOrdinaryQualificationResource> resources)
    {
        var weapons = new List<EveOrdinaryCompletedWeaponCheck>();
        var flights = new List<EveOrdinaryCompletedMissileFlight>();
        EveOrdinaryQualificationFailure? failure = null;
        var flightIndex = 0;
        foreach (var pair in plan.WeaponPlan!.Pairs)
        {
            failure = ConsumeFinalPair(pair, session, out var final);
            if (failure is not null) break;
            weapons.Add(final!);
            if (pair.CompletedPair.Family == EveOrdinaryChargeFamily.ConventionalTurret) continue;
            var flight = plan.FlightPlan!.Pairs[flightIndex++];
            failure = ConsumeFlight(flight, final!, session, out var completed);
            if (failure is not null) break;
            flights.Add(completed!);
        }
        return new(plan, failure, diagnostics, warnings, resources, session.Reads, weapons, flights);
    }

    internal static EveOrdinaryQualificationFailure? ConsumeFlight(EveOrdinaryMissileFlightPairPlan plan,
        EveOrdinaryCompletedWeaponCheck final, EveNativeQualificationSession session,
        out EveOrdinaryCompletedMissileFlight? completed)
    {
        completed = null;
        var reader = new EveOrdinaryWeaponPairReader(plan.FinalPairPlan, session);
        var reads = new List<EveNativeQualificationRead>();
        var speedRead = Read(); if (reader.Failure is not null) return reader.Failure;
        var lifetimeRead = Read(); if (reader.Failure is not null) return reader.Failure;
        var lifetime = AttributeScalarArithmetic.IeeeDivide(lifetimeRead.Value!.Value, 1000.0);
        var hpRead = Read(); if (reader.Failure is not null) return reader.Failure;
        var signatureRead = Read(); if (reader.Failure is not null) return reader.Failure;
        var speed = speedRead.Value!.Value;
        var hp = hpRead.Value!.Value;
        var signature = signatureRead.Value!.Value;
        if (speed <= 0 || lifetime <= 0 || hp <= 0)
            return new(EveOrdinaryQualificationFailureKind.MissileFlight,
                "EVE_MISSILE_FLIGHT", "Positive flight speed, lifetime and HP required.")
            { WeaponContext = new(plan.FinalPairPlan, EveOrdinaryWeaponOperation.None,
                reads, [], null, AttributeFault.None) };
        completed = new(plan, final, speed, lifetime, hp, signature, reads);
        return null;

        EveNativeQualificationRead Read()
        {
            var read = reader.ReadNext(plan.Roots[reads.Count]);
            if (read.Status != EveNativeQualificationStatus.Unsupported) reads.Add(read);
            return read;
        }
    }
}
