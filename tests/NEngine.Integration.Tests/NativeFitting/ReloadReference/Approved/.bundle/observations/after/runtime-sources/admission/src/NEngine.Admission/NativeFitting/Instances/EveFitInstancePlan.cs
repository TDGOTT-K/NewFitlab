using System.Collections.ObjectModel;
using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public enum EveFitInstanceFailure { Json, Structure, Identity, Reference, State, DataSource, Budget, Capability }
public enum EveFitPendingStatus { Pending }
public enum EveFitInstanceDiagnosticKind { SkillRequired }
public sealed record EveFitInstanceError(EveFitInstanceFailure Category, string Path, string Detail,
    EveStaticRecord? Source = null);
public sealed record EveFitInstanceResult(EveFitInstancePlan? Plan, EveFitInstanceError? Error)
{
    public bool Succeeded => Plan is not null;
}
public sealed record EveFitInstanceValue(double Value, string Origin, EveStaticRecord Source);
public sealed record EveFitDeclaredState(string InstanceId, bool Active, int? SlotIndex);
public sealed record EveFitInstanceDiagnostic(EveFitInstanceDiagnosticKind Kind, string Path,
    string InstanceId, int SkillTypeId, int ActualLevel, int RequiredLevel);

public sealed class EveFitInstance
{
    internal EveFitInstance(string id, int type, int group, int category, string? location, string? other,
        bool online, bool overheated, Dictionary<int, EveFitInstanceValue> values, Dictionary<int, int> skills,
        EveStaticRecord? typeSource)
    {
        Id = id; TypeId = type; GroupId = group; CategoryId = category; LocationId = location; OtherId = other;
        Online = online; Overheated = overheated; TypeSource = typeSource;
        Attributes = new ReadOnlyDictionary<int, EveFitInstanceValue>(values);
        RequiredSkills = new ReadOnlyDictionary<int, int>(skills);
    }
    public string Id { get; }
    public int TypeId { get; }
    public int GroupId { get; }
    public int CategoryId { get; }
    public string OwnerId => "pilot";
    public string ShipId => "ship";
    public string? LocationId { get; }
    public string? OtherId { get; }
    public bool Online { get; }
    public bool Overheated { get; }
    public EveStaticRecord? TypeSource { get; }
    public IReadOnlyDictionary<int, EveFitInstanceValue> Attributes { get; }
    public IReadOnlyDictionary<int, int> RequiredSkills { get; }
}

public sealed class EveFitInstancePlan
{
    internal EveFitInstancePlan(string hash, AdmittedEveStaticData data, EveFitInput input,
        List<EveFitInstance> items, List<EveFitDeclaredState> states, List<EveFitInstanceDiagnostic> diagnostics)
    {
        InputSha256 = hash; Data = data; Id = input.Id; Name = input.Name; Notes = input.Notes;
        FolderId = input.FolderId; Tags = input.Tags.AsReadOnly();
        Instances = items.AsReadOnly(); DeclaredStates = states.AsReadOnly(); Diagnostics = diagnostics.AsReadOnly();
    }
    public string InputSha256 { get; }
    public AdmittedEveStaticData Data { get; }
    public EveStaticDataBinding Binding => Data.Binding;
    public string SubsetSha256 => Data.SubsetSha256;
    public string SourceManifestSha256 => Data.SourceManifestSha256;
    public IReadOnlyList<EveAttributeMetadata> Definitions => Data.Attributes;
    public string Id { get; }
    public string? Name { get; }
    public string? Notes { get; }
    public string? FolderId { get; }
    public IReadOnlyList<string> Tags { get; }
    public IReadOnlyList<EveFitInstance> Instances { get; }
    public IReadOnlyList<EveFitDeclaredState> DeclaredStates { get; }
    public IReadOnlyList<EveFitInstanceDiagnostic> Diagnostics { get; }
    public EveFitPendingStatus Effects => EveFitPendingStatus.Pending;
    public EveFitPendingStatus ChargeCompatibility => EveFitPendingStatus.Pending;
    public EveFitPendingStatus ActivationApplicability => EveFitPendingStatus.Pending;
    public EveFitPendingStatus Installation => EveFitPendingStatus.Pending;
    public EveFitPendingStatus Resources => EveFitPendingStatus.Pending;
}
