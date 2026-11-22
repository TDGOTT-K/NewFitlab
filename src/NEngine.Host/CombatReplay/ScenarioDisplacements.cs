using System.Text.Json;
using NEngine.Host.Fitting;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Host.CombatReplay;

internal static class ScenarioDisplacements
{
    internal const string Action = "displaceAfter";

    internal static ScenarioInput OwnInput(ScenarioInput input)
    {
        // Validate before canonical JSON serialization, which cannot write non-finite components.
        var count = 0;
        var index = 0;
        foreach (var authored in input.Commands ?? [])
        {
            var command = authored.Command;
            var path = "commands/" + index++;
            if (command.Action == Action)
            {
                if (command.Displacement is not { } request || !request.IsValid()
                    || command is { Module: not null } or { Target: not null } or { Range: not null }
                        or { Quantity: not null } or { Enabled: not null } or { ChargeTypeId: not null })
                    throw new ScenarioFault("INVALID_INPUT", path + "/command/displacement");
                if (++count > CombatAdmission.ScenarioDisplacementLimit)
                    throw new ScenarioFault("INVALID_INPUT", "commands/displacement");
            }
            else if (command.Displacement is not null)
                throw new ScenarioFault("INVALID_INPUT", path + "/command/displacement");
        }
        return JsonSerializer.Deserialize<ScenarioInput>(ReplayJson.Bytes(input), FitEvalContract.Json)!;
    }
}
