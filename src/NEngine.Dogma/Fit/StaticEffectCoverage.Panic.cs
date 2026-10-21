using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    private static EffectCoverageStatus PanicStaticCoverage(out string reason)
    {
        // A handler for the accepted own-hull slice must not certify the whole runtime effect.
        reason = Panic.CoverageReason;
        return EffectCoverageStatus.Unimplemented;
    }
}
