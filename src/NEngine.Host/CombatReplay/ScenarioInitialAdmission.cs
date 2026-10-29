using NEngine.Data;
using NEngine.Rules.Eve.Combat.Admission;

namespace NEngine.Host.CombatReplay;

internal static class ScenarioInitialAdmission
{
    internal static void Prepare(StaticData data, ScenarioInput input, ReplayInitialState initial)
    {
        var ships = ScenarioFitProjection.Read(data, input, initial);
        var result = CombatAdmission.PrepareFittedInitial(data, ships);
        if (!result.Accepted) throw ScenarioFitProjection.Fault(result.Failure!);
    }
}
