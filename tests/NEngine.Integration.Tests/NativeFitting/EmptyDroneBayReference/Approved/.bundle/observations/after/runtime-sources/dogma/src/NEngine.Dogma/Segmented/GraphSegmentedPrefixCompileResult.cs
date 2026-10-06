using System;
using System.Collections.Generic;

namespace NEngine.Dogma;

public enum GraphRootSegment : byte
{
    None, Qualification, User,
}

/// <summary>Independent qualification slots and user prefix; compilation does not establish qualification.</summary>
public sealed class GraphSegmentedPrefixCompileResult
{
    internal GraphSegmentedPrefixCompileResult(CompiledAttributeGraph? value, int[] qualificationRootSlots,
        GraphRootSegment stoppedSegment, int stoppedRootIndex, GraphError error, string location)
    {
        Value = value;
        QualificationRootSlots = Array.AsReadOnly(qualificationRootSlots);
        StoppedSegment = stoppedSegment;
        StoppedRootIndex = stoppedRootIndex;
        Error = error;
        Location = location;
    }

    public CompiledAttributeGraph? Value { get; }
    public IReadOnlyList<int> QualificationRootSlots { get; }
    public GraphRootSegment StoppedSegment { get; }
    public int StoppedRootIndex { get; }
    public GraphError Error { get; }
    public string Location { get; }
}
