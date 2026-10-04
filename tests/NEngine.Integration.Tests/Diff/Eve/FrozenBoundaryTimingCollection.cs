using Xunit;

namespace NEngine.Integration.Tests.Diff.Eve;

// Exercise the original wall-clock guard without concurrent source-heavy reference tests.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class FrozenBoundaryTimingCollection
{
    public const string Name = "Frozen public boundary timing";
}
