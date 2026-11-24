using System.Text.Json;
using NEngine.Host.Fitting;
using NEngine.Rules.Eve.Combat.Admission;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Host.CombatReplay;

internal static class ScenarioAuthoredCommands
{
    internal const string Displace = "displaceAfter";
    internal const string Pulse = "radialPulse";
    internal const string DelayedPulse = "radialPulseAfter";

    internal static bool AuthoredOnly(string action) => action is Displace or Pulse or DelayedPulse;

    internal static ScenarioInput OwnInput(ScenarioInput input)
    {
        // Validate before canonical JSON serialization, which cannot write non-finite components.
        var count = 0;
        var delayedPulses = 0;
        var index = 0;
        foreach (var authored in input.Commands ?? [])
        {
            var command = authored.Command;
            var path = "commands/" + index++;
            var extra = command is { Module: not null } or { Target: not null } or { Range: not null }
                or { Quantity: not null } or { Enabled: not null } or { ChargeTypeId: not null };
            if (command.Action == Displace)
            {
                if (command.Displacement is not { } request || !request.ToRequest().IsValid() || extra)
                    throw new ScenarioFault("INVALID_INPUT", path + "/command/displacement");
                if (++count > CombatAdmission.ScenarioDisplacementLimit)
                    throw new ScenarioFault("INVALID_INPUT", "commands/displacement");
            }
            else if (command.Displacement is not null)
                throw new ScenarioFault("INVALID_INPUT", path + "/command/displacement");
            if (command.Action == Pulse
                ? command.RadialPulse is not { } pulse || !pulse.IsValid() || extra
                : command.RadialPulse is not null)
                throw new ScenarioFault("INVALID_INPUT", path + "/command/radialPulse");
            if (command.Action == DelayedPulse)
            {
                if (++delayedPulses > CombatAdmission.ScenarioDelayedPulseLimit
                    || command.RadialPulseAfter is not { } delayed || !delayed.IsValid() || extra)
                    throw new ScenarioFault("INVALID_INPUT", path + "/command/radialPulseAfter");
            }
            else if (command.RadialPulseAfter is not null)
                throw new ScenarioFault("INVALID_INPUT", path + "/command/radialPulseAfter");
        }
        return JsonSerializer.Deserialize<ScenarioInput>(ReplayJson.Bytes(input), FitEvalContract.Json)!;
    }
}
