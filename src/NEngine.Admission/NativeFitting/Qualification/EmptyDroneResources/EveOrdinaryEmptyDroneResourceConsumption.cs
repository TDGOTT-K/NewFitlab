namespace NEngine.Admission.NativeFitting;

internal static class EveOrdinaryEmptyDroneResourceConsumption
{
    internal static EveOrdinaryQualificationResult Consume(EveOrdinaryQualificationPlan plan,
        EveNativeQualificationSession session, List<EveOrdinaryQualificationDiagnostic> diagnostics,
        List<EveOrdinaryQualificationDiagnostic> warnings, List<EveOrdinaryQualificationResource> resources,
        List<EveOrdinaryCompletedWeaponCheck> finals, List<EveOrdinaryCompletedMissileFlight> flights,
        List<EveOrdinaryCompletedWeaponTail> tails)
    {
        EveOrdinaryQualificationFailure? failure = null;
        var count = Read(null);
        if (failure is not null) return Result();
        var maximum = count.Value!.Value;
        if (maximum < 0 || maximum != Math.Truncate(maximum))
        {
            failure = new(EveOrdinaryQualificationFailureKind.DroneCount, "EVE_DRONE_COUNT",
                "Integral nonnegative drone control limit required.");
            return Result();
        }
        var bay = Read(9);
        if (failure is not null) return Result();
        var bandwidth = Read(128);
        if (failure is not null) return Result();
        var rows = new[]
        {
            new EveOrdinaryQualificationResource("droneBay", "m3", 0, bay.Value!.Value,
                Array.AsReadOnly(new[] { bay })),
            new EveOrdinaryQualificationResource("droneBandwidth", "Mbit/s", 0, bandwidth.Value!.Value,
                Array.AsReadOnly(new[] { bandwidth })),
            new EveOrdinaryQualificationResource("activeDrones", "count", 0, maximum,
                Array.AsReadOnly(new[] { count })),
        };
        var index = 3;
        foreach (var row in rows)
        {
            if (!double.IsFinite(row.Used) || !double.IsFinite(row.Capacity) || row.Used < 0 || row.Capacity < 0)
            {
                failure = new(EveOrdinaryQualificationFailureKind.ResourceValue, "EVE_DRONE_VALUE", row.Id);
                return Result();
            }
            resources.Insert(index++, row);
        }
        if (plan.EmptyDroneBay)
            return EveOrdinaryEmptyDroneBayConsumption.Consume(plan, session, count, diagnostics, warnings,
                resources, finals, flights, tails);
        return Result();

        EveNativeQualificationRead Read(int? expectedUnit)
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
        EveOrdinaryQualificationResult Result()
            => new(plan, failure, diagnostics, warnings, resources, session.Reads, finals, flights, tails);
    }
}
