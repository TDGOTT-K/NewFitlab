namespace NEngine.Admission.NativeFitting;

public static class EveOrdinaryQualification
{
    /// <summary>Consume the supplied session. The caller closes it with the returned publication decision.</summary>
    public static EveOrdinaryQualificationResult Consume(EveOrdinaryQualificationPlan plan,
        EveNativeQualificationSession session)
    {
        var diagnostics = new List<EveOrdinaryQualificationDiagnostic>();
        var warnings = new List<EveOrdinaryQualificationDiagnostic>();
        var resources = new List<EveOrdinaryQualificationResource>();
        EveOrdinaryQualificationFailure? failure = null;
        var query = session.Query;
        if (!ReferenceEquals(query.InstancePlan, plan.InstancePlan)
            || !ReferenceEquals(query.QualificationRootPlan, plan.RootPlan)
            || !SameExpansions(plan.Application.Plan!.Expansions, query.Expansions))
            return Failed(new(EveOrdinaryQualificationFailureKind.SessionBinding,
                "QUALIFICATION_SESSION_BINDING", "session"));
        if (session.IsCompleted || session.Reads.Count != 0
            || session.Status != EveNativeQualificationStatus.Reading)
            return Failed(new(EveOrdinaryQualificationFailureKind.SessionState,
                "QUALIFICATION_SESSION_STATE", "session"));

        foreach (var slot in plan.Slots)
        {
            var capacity = Read();
            if (failure is not null) return Failed(failure);
            if (slot.SlotIndex >= capacity.Value!.Value)
            {
                var name = slot.Slot switch
                {
                    EveInstallationSlot.High => "high", EveInstallationSlot.Mid => "mid",
                    EveInstallationSlot.Low => "low", _ => "rig",
                };
                AddSlot("SLOT_UNAVAILABLE", name, slot, [capacity]);
            }
            if (slot.Slot != EveInstallationSlot.Rig) continue;
            var shipSize = Read();
            if (failure is not null) return Failed(failure);
            var moduleSize = Read();
            if (failure is not null) return Failed(failure);
            if (shipSize.Value!.Value != moduleSize.Value!.Value)
                AddSlot("RIG_SIZE", "Rig size does not match this hull.", slot, [shipSize, moduleSize]);
        }

        // Every read checks its unit immediately. Value validity belongs after the entire resource prefix.
        var resourceReads = new EveNativeQualificationRead[5 + plan.RigCount];
        for (var i = 0; i < resourceReads.Length; i++)
        {
            var read = Read();
            if (failure is not null) return Failed(failure);
            int? unit = i < 2 ? 106 : i < 4 ? 107 : i == resourceReads.Length - 1 ? 120 : null;
            if (read.Source.Definition.UnitId != unit)
                return Failed(new(EveOrdinaryQualificationFailureKind.Unit, "EVE_UNIT", Key(read),
                    read.ReadIndex, read));
            resourceReads[i] = read;
        }
        var cpu = new EveOrdinaryQualificationResource("cpu", "cpu", resourceReads[0].Value!.Value,
            resourceReads[1].Value!.Value, Array.AsReadOnly(resourceReads[..2]));
        var pg = new EveOrdinaryQualificationResource("powergrid", "pg", resourceReads[2].Value!.Value,
            resourceReads[3].Value!.Value, Array.AsReadOnly(resourceReads[2..4]));
        // Match the frozen IEnumerable selector Sum, including empty +0 and original module order.
        var calibration = new EveOrdinaryQualificationResource("calibration", "scalar",
            resourceReads.Skip(4).Take(plan.RigCount).Sum(r => r.Value!.Value), resourceReads[^1].Value!.Value,
            Array.AsReadOnly(resourceReads[4..]));
        foreach (var row in new[] { cpu, pg, calibration })
        {
            if (row.Used < 0 || row.Capacity < 0 || !double.IsFinite(row.Used) || !double.IsFinite(row.Capacity))
                return Failed(new(EveOrdinaryQualificationFailureKind.ResourceValue, "EVE_RESOURCE_VALUE", row.Id));
            resources.Add(row);
            if (row.WithinCapacity) continue;
            var dependencies = row.Id switch
            {
                "cpu" => new[] { "ship/49", "ship/48" },
                "powergrid" => new[] { "ship/15", "ship/11" },
                _ => new[] { "ship/1132" },
            };
            var ship = resourceReads[0].Source.Item;
            warnings.Add(new("RESOURCE_EXCEEDED", $"{row.Id}: {row.Used:R} > {row.Capacity:R}", null,
                new("/items", ship.TypeId, "ship", row.Id, row.Used, row.Capacity, null,
                    Array.AsReadOnly(dependencies)), null, row.Sources));
        }
        return new(plan, null, diagnostics, warnings, resources, session.Reads);

        EveNativeQualificationRead Read()
        {
            var read = session.ReadNextQualificationRoot();
            if (read.Status == EveNativeQualificationStatus.Faulted)
                failure = new(EveOrdinaryQualificationFailureKind.ReadFault, "QUALIFICATION_READ_FAULT", Key(read),
                    read.ReadIndex, read);
            else if (read.Status == EveNativeQualificationStatus.Unsupported)
                failure = new(EveOrdinaryQualificationFailureKind.Unsupported, "QUALIFICATION_UNSUPPORTED", Key(read),
                    read.ReadIndex, read, session.Capability);
            return read;
        }
        void AddSlot(string code, string message, EveInstallationSlotDescription slot,
            EveNativeQualificationRead[] sources)
        {
            var id = slot.Origin.InstanceId;
            diagnostics.Add(new(code, message, id,
                new(null, null, id, null, null, null, null, Array.AsReadOnly(sources.Select(Key).ToArray())),
                slot, Array.AsReadOnly(sources)));
        }
        EveOrdinaryQualificationResult Failed(EveOrdinaryQualificationFailure error)
            => new(plan, error, diagnostics, [], [], session.Reads);
    }

    private static string Key(EveNativeQualificationRead read) => $"{read.Key.Item}/{read.Key.Attribute}";

    private static bool SameExpansions(IReadOnlyList<EveDeclarativeEffectPlan> original,
        IReadOnlyList<EveDeclarativeEffectPlan> actual)
    {
        if (original.Count != actual.Count) return false;
        for (var i = 0; i < original.Count; i++)
            if (!ReferenceEquals(original[i], actual[i])) return false;
        return true;
    }
}
