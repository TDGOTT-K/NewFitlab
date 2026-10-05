using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.Static;

public sealed record StaticSnapshotSource(
    int BuildNumber,
    string ArchiveSha256,
    string IndexSha256,
    string RuleVersion);

public sealed record StaticSnapshotBinding(
    string Version,
    StaticSnapshotSource Source,
    string FitHash,
    string GraphHash)
{
    public StaticSnapshotBinding(
        string version,
        int buildNumber,
        string archiveSha256,
        string indexSha256,
        string ruleVersion,
        string fitHash,
        string graphHash)
        : this(version, new(buildNumber, archiveSha256, indexSha256, ruleVersion), fitHash, graphHash)
    {
    }

    public int BuildNumber => Source.BuildNumber;
    public string ArchiveSha256 => Source.ArchiveSha256;
    public string IndexSha256 => Source.IndexSha256;
    public string RuleVersion => Source.RuleVersion;
}

public sealed record StaticAttributeQuery(
    string ItemId,
    int AttributeId,
    bool AllowDeclaredDefault = false)
{
    public AttributeKey Key => new(ItemId, AttributeId);
    public string Item => ItemId;
    public bool AllowDefault => AllowDeclaredDefault;
}

public enum StaticAdmissionError : byte
{
    None,
    InvalidDocument,
    InvalidBinding,
    UnsupportedVersion,
    BindingMismatch,
    GraphHashMismatch,
    InvalidQueries,
    GraphInvalid,
}

public sealed record StaticAdmissionResult(
    AdmittedStaticQuery? Value,
    StaticAdmissionError Error,
    string Location)
{
    public bool Accepted => Error == StaticAdmissionError.None;
}

public enum StaticQueryStatus : byte
{
    Success,
    UnknownItem,
    UnknownAttribute,
    DefaultNotAllowed,
    MissingValue,
    ArithmeticFault,
    UnsupportedCycle,
    UnsupportedQueryDepth,
    NotEvaluated,
}

public sealed record StaticDefinitionMetadata(
    int Id,
    string? Name,
    int? UnitId,
    double? DefaultValue,
    bool Stackable,
    int? LowerBoundAttributeId,
    int? UpperBoundAttributeId);

public sealed record StaticValueMetadata(double Value, string? Origin);

public sealed record StaticItemMetadata(
    string Id,
    int TypeId,
    int GroupId,
    int CategoryId,
    string OwnerId,
    string ShipId,
    string? LocationId,
    string? OtherId,
    bool Online,
    bool Overheated,
    IReadOnlyDictionary<int, int> RequiredSkills,
    IReadOnlyDictionary<int, StaticValueMetadata> Attributes);

public sealed record StaticFormulaMetadata(
    string Operation,
    double? Constant,
    string? ItemId,
    int? AttributeId,
    bool RequirePositive,
    IReadOnlyList<StaticFormulaMetadata> Arguments);

public sealed record StaticModifierMetadata(
    string Id,
    string SourceId,
    int SourceAttributeId,
    string TargetId,
    int TargetAttributeId,
    int Operation,
    bool PenaltyEligible,
    int EffectId,
    string PenaltyGroup,
    StaticFormulaMetadata? Formula);

public sealed class StaticSnapshotMetadata
{
    internal StaticSnapshotMetadata(
        string version,
        StaticSnapshotSource source,
        string fitHash,
        string graphHash,
        string baseTracesHash,
        string documentSha256,
        IReadOnlyList<string> evaluationKeys,
        IReadOnlyDictionary<int, StaticDefinitionMetadata> definitions,
        IReadOnlyDictionary<string, StaticItemMetadata> items,
        IReadOnlyList<StaticModifierMetadata> modifiers)
    {
        Version = version;
        Source = source;
        FitHash = fitHash;
        GraphHash = graphHash;
        BaseTracesHash = baseTracesHash;
        DocumentSha256 = documentSha256;
        EvaluationKeys = evaluationKeys;
        Definitions = definitions;
        Items = items;
        Modifiers = modifiers;
    }

    public string Version { get; }
    public StaticSnapshotSource Source { get; }
    public string FitHash { get; }
    public string GraphHash { get; }
    public string BaseTracesHash { get; }
    public string DocumentSha256 { get; }
    public IReadOnlyList<string> EvaluationKeys { get; }
    public IReadOnlyDictionary<int, StaticDefinitionMetadata> Definitions { get; }
    public IReadOnlyDictionary<string, StaticItemMetadata> Items { get; }
    public IReadOnlyList<StaticModifierMetadata> Modifiers { get; }
}

public sealed class StaticQueryResult
{
    internal StaticQueryResult(
        int requestIndex,
        StaticAttributeQuery query,
        StaticQueryStatus status,
        double? value,
        AttributeFault fault,
        string location,
        StaticDefinitionMetadata? definition,
        StaticItemMetadata? item,
        string? origin,
        IReadOnlyList<StaticModifierMetadata> modifiers)
    {
        RequestIndex = requestIndex;
        Query = query;
        Status = status;
        Value = value;
        Fault = fault;
        Location = location;
        Definition = definition;
        Item = item;
        Origin = origin;
        Modifiers = modifiers;
    }

    public int RequestIndex { get; }
    public StaticAttributeQuery Query { get; }
    public StaticQueryStatus Status { get; }
    public StaticQueryStatus State => Status;
    public bool Available => Status == StaticQueryStatus.Success;
    public double? Value { get; }
    public long ValueBits => Value is double value ? BitConverter.DoubleToInt64Bits(value) : 0;
    public AttributeFault Fault { get; }
    public string Location { get; }
    public StaticDefinitionMetadata? Definition { get; }
    public StaticItemMetadata? Item { get; }
    public string? Origin { get; }
    public int? UnitId => Definition?.UnitId;
    public string? DefinitionName => Definition?.Name;
    public string? OtherId => Item?.OtherId;
    public IReadOnlyList<StaticModifierMetadata> Modifiers { get; }
}

public sealed class StaticQueryEvaluation : IReadOnlyList<StaticQueryResult>
{
    private readonly IReadOnlyList<StaticQueryResult> results;
    private readonly IReadOnlyList<int> completed;

    internal StaticQueryEvaluation(
        IReadOnlyList<StaticQueryResult> results,
        IReadOnlyList<int> completed,
        int firstFaultIndex)
    {
        this.results = results;
        this.completed = completed;
        FirstFaultIndex = firstFaultIndex;
    }

    public IReadOnlyList<StaticQueryResult> Results => results;
    public IReadOnlyList<int> CompletedRootIndices => completed;
    public int CompletedRootCount => completed.Count;
    public int FirstFaultIndex { get; }
    public int FirstFaultRequestIndex => FirstFaultIndex;
    public bool Complete => FirstFaultIndex < 0 && results.All(r =>
        r.Status is not StaticQueryStatus.NotEvaluated
            and not StaticQueryStatus.UnsupportedCycle
            and not StaticQueryStatus.UnsupportedQueryDepth);
    public int Count => results.Count;
    public StaticQueryResult this[int index] => results[index];
    public IEnumerator<StaticQueryResult> GetEnumerator() => results.GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    internal static IReadOnlyList<T> ReadOnly<T>(IEnumerable<T> values) =>
        new ReadOnlyCollection<T>(values.ToArray());
}
