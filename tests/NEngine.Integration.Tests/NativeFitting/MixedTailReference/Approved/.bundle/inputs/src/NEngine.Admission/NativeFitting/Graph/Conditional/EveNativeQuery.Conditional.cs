using NEngine.Admission.Static;
using NEngine.Dogma;
using NEngine.Kernel.Attributes;

namespace NEngine.Admission.NativeFitting;

public sealed partial class AdmittedEveNativeQuery
{
    internal AdmittedEveNativeQuery(EveFitInstancePlan plan, IReadOnlyList<EveNativeEffectSelection> selections,
        IReadOnlyList<StaticAttributeQuery> queries, IReadOnlyList<EveDeclarativeEffectPlan> expansions,
        IReadOnlyList<EveDeclarativeSemanticBinding> bindings, EveNativeQueryPreparation[] preparations,
        ConditionalPrefixDescriptor descriptor, int[] rootIndices, string selectionSha256,
        AttributeGraph graph, List<EveNativeEdgeSource> edges, AdmittedEveNativeQualificationRootPlan rootPlan,
        EveNativeQualificationSource[] sources)
        : this(plan, selections, queries, expansions, bindings, preparations, null, descriptor,
            rootIndices, -1, selectionSha256, graph, edges)
    { QualificationRootPlan = rootPlan; qualificationSources = sources; }

    internal ConditionalPrefixDescriptor Conditional => conditional!;

    private void RejectConditionalDrain()
    {
        if (conditional is not null)
            throw new InvalidOperationException("Reload spans require ordered consumer session decisions.");
    }

    internal EveNativeQueryEvaluation ReadConditionalUsers(AttributeState state, ConditionalRootCursor cursor,
        Action<IReadOnlyList<int>> initialize, bool release, List<EveNativeExplanationRead> reads)
    {
        var results = new EveNativeQueryValue[preparations.Length];
        for (var i = 0; i < results.Length; i++)
            results[i] = Result(i, preparations[i].Status ?? StaticQueryStatus.NotEvaluated, null, AttributeFault.None);
        var completed = new List<int>();
        var firstFault = -1;
        var unsupportedIndex = -1;
        if (release)
            for (var root = 0; root < rootIndices.Length; root++)
            {
                var index = rootIndices[root];
                var attempt = cursor.TryRoot(root);
                if (!attempt.Succeeded)
                {
                    unsupportedIndex = index;
                    results[index] = Result(index, attempt.Error == GraphError.UnsupportedCycle
                        ? StaticQueryStatus.UnsupportedCycle : StaticQueryStatus.UnsupportedQueryDepth,
                        null, AttributeFault.None) with { Location = attempt.Location };
                    break;
                }
                initialize(attempt.DependencyPostOrderSlots);
                var slot = attempt.RootSlot;
                var fault = state.FaultOf(slot);
                results[index] = Result(index, fault == AttributeFault.None ? StaticQueryStatus.Success
                    : fault == AttributeFault.DefaultMissing ? StaticQueryStatus.MissingValue
                    : StaticQueryStatus.ArithmeticFault, fault == AttributeFault.None ? state.Get(slot) : null, fault);
                reads.Add(new(index, root, slot, conditional!.Key(slot), results[index]));
                if (fault != AttributeFault.None) { firstFault = index; break; }
                completed.Add(index);
            }
        return new(Array.AsReadOnly(results), completed.AsReadOnly(), firstFault, unsupportedIndex);
    }
}
