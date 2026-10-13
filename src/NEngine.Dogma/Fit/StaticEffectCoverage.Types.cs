using System.Collections.Generic;
using NEngine.Data;
using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    public static IReadOnlyList<EffectCoverageType> Types(StaticData data)
    {
        var types = new List<EffectCoverageType>();
        foreach (var type in data.Types)
            if (EffectCoverage.Includes(type)) types.Add(new(type.TypeId, type.CategoryId));
        types.Sort((a, b) => a.TypeId.CompareTo(b.TypeId));
        return types;
    }
}
