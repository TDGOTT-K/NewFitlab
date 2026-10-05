using NEngine.Admission.EveStaticData;
using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public sealed record EveNativeEffectSelection(string SourceId, int EffectId);
public enum EveNativeGraphFailure { DataBinding, Selections, Queries, Budget, Effect, RequiresAdapter, Graph }
public sealed record EveNativeGraphError(EveNativeGraphFailure Category, string Path,
    int? SelectionIndex = null, EveDeclarativeEffectError? EffectError = null,
    GraphError GraphError = GraphError.None, string Location = "");
public sealed record EveNativeGraphAdmissionResult(AdmittedEveNativeQuery? Query, EveNativeGraphError? Error,
    IReadOnlyList<EveDeclarativeSemanticBinding> SemanticBindings)
{
    public bool Succeeded => Query is not null;
}

public sealed record EveNativeEdgeSource(int SelectionIndex, EveNativeEffectSelection Selection,
    EveStaticRecord EffectSource, EveDeclarativeEdge Edge);
public sealed record EveNativeQueryValue(int RequestIndex, StaticAttributeQuery Query, StaticQueryStatus Status,
    double? Value, AttributeFault Fault, string Location, EveAttributeMetadata? Definition,
    EveFitInstance? Item, string? Origin, IReadOnlyList<EveNativeEdgeSource> Modifiers)
{
    public long? ValueBits => Value is double value ? BitConverter.DoubleToInt64Bits(value) : null;
}
public sealed record EveNativeQueryEvaluation(IReadOnlyList<EveNativeQueryValue> Results,
    IReadOnlyList<int> CompletedRootIndices, int FirstFaultIndex, int UnsupportedQueryIndex)
{
    public EveNativeQualificationHistory? Qualification { get; internal init; }
}

internal sealed record EveNativeQueryPreparation(StaticAttributeQuery Query, EveAttributeMetadata? Definition,
    EveFitInstance? Item, string? Origin, IReadOnlyList<EveNativeEdgeSource> Modifiers,
    StaticQueryStatus? Status, string Location);
