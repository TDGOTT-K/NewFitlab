namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryEmptyDroneBayConsumption
{
    internal static EveOrdinaryQualificationResult Consume(EveOrdinaryQualificationPlan plan,
        EveNativeQualificationSession session, EveNativeQualificationRead count,
        List<EveOrdinaryQualificationDiagnostic> diagnostics, List<EveOrdinaryQualificationDiagnostic> warnings,
        List<EveOrdinaryQualificationResource> resources, List<EveOrdinaryCompletedWeaponCheck> finals,
        List<EveOrdinaryCompletedMissileFlight> flights, List<EveOrdinaryCompletedWeaponTail> tails)
    {
        EveOrdinaryQualificationFailure? failure = null;
        var range = Read(1);
        if (failure is not null) return Result();
        var distance = range.Value!.Value;
        if (!double.IsFinite(distance) || distance < 0 || distance > 1e9)
        {
            failure = new(EveOrdinaryQualificationFailureKind.DroneControlRange, "EVE_DRONE_CONTROL_RANGE",
                "Finite bounded native drone control distance required.");
            return Result();
        }
        var capacity = Read(9);
        if (failure is not null) return Result();
        var bandwidth = Read(128);
        if (failure is not null) return Result();
        // Frozen 923 converts only after both repeated reads and their immediate unit checks.
        var maximumActive = checked((int)count.Value!.Value);
        return Result(new(maximumActive, count, range, capacity, bandwidth));

        EveNativeQualificationRead Read(int expectedUnit)
        {
            var read = session.ReadNextQualificationRoot();
            var key = $"{read.Key.Item}/{read.Key.Attribute}";
            if (read.Status == EveNativeQualificationStatus.Faulted)
                failure = new(EveOrdinaryQualificationFailureKind.ReadFault, "QUALIFICATION_READ_FAULT", key,
                    read.ReadIndex, read);
            else if (read.Status == EveNativeQualificationStatus.Unsupported)
                failure = new(EveOrdinaryQualificationFailureKind.Unsupported, "QUALIFICATION_UNSUPPORTED", key,
                    read.ReadIndex, read, session.Capability);
            else if (read.Source.Definition.UnitId != expectedUnit)
                failure = new(EveOrdinaryQualificationFailureKind.Unit, "EVE_UNIT", key, read.ReadIndex, read);
            return read;
        }
        EveOrdinaryQualificationResult Result(EveOrdinaryEmptyDroneBay? bay = null)
            => new(plan, failure, diagnostics, warnings, resources, session.Reads, finals, flights, tails, bay);
    }
}
