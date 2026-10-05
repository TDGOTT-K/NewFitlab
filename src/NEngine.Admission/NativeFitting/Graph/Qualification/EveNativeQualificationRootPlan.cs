using System.Security.Cryptography;
using System.Text;
using NEngine.Admission.EveStaticData;
using NEngine.Dogma;

namespace NEngine.Admission.NativeFitting;

public sealed record EveNativeQualificationRoot(string ItemId, int AttributeId)
{
    public AttributeKey Key => new(ItemId, AttributeId);
}

public enum EveNativeQualificationRootFailure
{ Instances, Roots, Root, UnknownItem, UnknownAttribute, ReloadSpans, ReloadSpan, ReloadPair }
public sealed record EveNativeQualificationRootError(EveNativeQualificationRootFailure Category, string Path);
public sealed record EveNativeQualificationRootAdmissionResult(AdmittedEveNativeQualificationRootPlan? Plan,
    EveNativeQualificationRootError? Error)
{
    public bool Succeeded => Plan is not null;
}

public sealed class AdmittedEveNativeQualificationRootPlan
{
    internal AdmittedEveNativeQualificationRootPlan(EveFitInstancePlan instances,
        EveNativeQualificationRoot[] roots)
        : this(instances, roots, []) { }

    internal AdmittedEveNativeQualificationRootPlan(EveFitInstancePlan instances,
        EveNativeQualificationRoot[] roots, EveNativeReloadRootSpan[] spans)
    {
        InstancePlan = instances; Roots = Array.AsReadOnly(roots);
        ReloadSpans = Array.AsReadOnly(spans);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        Text(spans.Length == 0 ? "native-qualification-roots" : "native-qualification-reload-roots");
        Text(spans.Length == 0 ? "native-qualification-roots-v1" : "native-qualification-reload-roots-v1");
        var binding = instances.Binding;
        Text(binding.Format); Text(binding.SourceCommit); writer.Write(binding.BuildNumber);
        Text(binding.OfficialArchiveSha256); Text(binding.ManifestSha256);
        Text(instances.SubsetSha256); Text(instances.SourceManifestSha256); Text(instances.InputSha256);
        writer.Write(roots.Length);
        foreach (var root in roots) { Text(root.ItemId); writer.Write(root.AttributeId); }
        if (spans.Length > 0)
        {
            writer.Write(spans.Length);
            foreach (var span in spans)
            { writer.Write(span.SelectorOrdinal); Text(span.ModuleId); Text(span.ChargeId); }
        }
        RootPlanSha256 = Convert.ToHexStringLower(SHA256.HashData(stream.ToArray()));
        void Text(string value)
        { var bytes = Encoding.UTF8.GetBytes(value); writer.Write(bytes.Length); writer.Write(bytes); }
    }

    public EveFitInstancePlan InstancePlan { get; }
    public IReadOnlyList<EveNativeQualificationRoot> Roots { get; }
    public IReadOnlyList<EveNativeReloadRootSpan> ReloadSpans { get; }
    public string RootPlanSha256 { get; }
}

public static partial class EveNativeQualificationRootAdmission
{
    public static EveNativeQualificationRootAdmissionResult Admit(EveFitInstancePlan instances,
        IReadOnlyList<EveNativeQualificationRoot> orderedRoots)
    {
        if (instances is null) return new(null, new(EveNativeQualificationRootFailure.Instances, "instances"));
        if (orderedRoots is null) return new(null, new(EveNativeQualificationRootFailure.Roots, "roots"));
        var items = instances.Instances.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var definitions = instances.Definitions.Select(d => d.Record.Id).ToHashSet();
        var roots = new EveNativeQualificationRoot[orderedRoots.Count];
        for (var i = 0; i < roots.Length; i++)
        {
            var root = orderedRoots[i];
            var path = $"roots[{i}]";
            if (root is null || string.IsNullOrWhiteSpace(root.ItemId) || root.AttributeId <= 0)
                return new(null, new(EveNativeQualificationRootFailure.Root, path));
            if (!items.Contains(root.ItemId))
                return new(null, new(EveNativeQualificationRootFailure.UnknownItem, path));
            if (!definitions.Contains(root.AttributeId))
                return new(null, new(EveNativeQualificationRootFailure.UnknownAttribute, path));
            roots[i] = root;
        }
        return new(new(instances, roots), null);
    }
}

public sealed class EveNativeQualificationSource
{
    internal EveNativeQualificationSource(EveFitInstance item, EveAttributeMetadata definition,
        EveUnitMetadata? unit, IReadOnlyList<EveNativeEdgeSource> modifiers)
    {
        Item = item; Definition = definition; Unit = unit; Modifiers = modifiers;
        item.Attributes.TryGetValue(definition.Record.Id, out var value);
        ExplicitValue = value;
        Origin = value?.Origin ?? (definition.DefaultValue.HasValue ? "declared_dogma_default" : null);
        BaseSource = value?.Source ?? (definition.DefaultValue.HasValue ? definition.Record : null);
    }
    public EveFitInstance Item { get; }
    public EveAttributeMetadata Definition { get; }
    public EveUnitMetadata? Unit { get; }
    public EveFitInstanceValue? ExplicitValue { get; }
    public string? Origin { get; }
    public EveStaticRecord? BaseSource { get; }
    public IReadOnlyList<EveNativeEdgeSource> Modifiers { get; }
}
