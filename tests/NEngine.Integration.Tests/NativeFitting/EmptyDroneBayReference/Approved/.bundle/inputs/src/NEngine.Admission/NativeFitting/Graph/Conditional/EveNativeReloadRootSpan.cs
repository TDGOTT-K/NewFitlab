namespace NEngine.Admission.NativeFitting;

public sealed record EveNativeReloadRootSpan(int SelectorOrdinal, string ModuleId, string ChargeId);

public static partial class EveNativeQualificationRootAdmission
{
    public static EveNativeQualificationRootAdmissionResult AdmitWithReloadSpans(EveFitInstancePlan instances,
        IReadOnlyList<EveNativeQualificationRoot> orderedRoots, IReadOnlyList<EveNativeReloadRootSpan> spans)
    {
        var admitted = Admit(instances, orderedRoots);
        if (!admitted.Succeeded) return admitted;
        if (spans is null) return new(null, new(EveNativeQualificationRootFailure.ReloadSpans, "spans"));
        if (spans.Count == 0) return admitted;
        var roots = admitted.Plan!.Roots;
        var owned = new EveNativeReloadRootSpan[spans.Count];
        var items = instances.Instances.ToDictionary(i => i.Id, StringComparer.Ordinal);
        var previousEnd = -1;
        for (var i = 0; i < owned.Length; i++)
        {
            var span = spans[i];
            var path = $"spans[{i}]";
            if (span is null || span.SelectorOrdinal <= previousEnd || span.SelectorOrdinal < 0
                || span.SelectorOrdinal > roots.Count - 4
                || string.IsNullOrWhiteSpace(span.ModuleId) || string.IsNullOrWhiteSpace(span.ChargeId))
                return new(null, new(EveNativeQualificationRootFailure.ReloadSpan, path));
            if (!items.TryGetValue(span.ModuleId, out var module) || module.CategoryId != 7
                || !items.TryGetValue(span.ChargeId, out var charge) || charge.CategoryId != 8
                || module.OtherId != charge.Id || charge.OtherId != module.Id)
                return new(null, new(EveNativeQualificationRootFailure.ReloadPair, path));
            var n = span.SelectorOrdinal;
            if (roots[n] != new EveNativeQualificationRoot(module.Id, 56)
                || roots[n + 1] != new EveNativeQualificationRoot(module.Id, 38)
                || roots[n + 2] != new EveNativeQualificationRoot(charge.Id, 161)
                || roots[n + 3] != new EveNativeQualificationRoot(module.Id, 1795))
                return new(null, new(EveNativeQualificationRootFailure.ReloadSpan, path));
            owned[i] = span;
            previousEnd = n + 3;
        }
        return new(new(instances, roots.ToArray(), owned), null);
    }
}
