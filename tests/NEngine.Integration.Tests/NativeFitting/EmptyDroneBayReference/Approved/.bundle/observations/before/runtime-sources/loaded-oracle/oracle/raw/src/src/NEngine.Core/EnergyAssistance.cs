using NEngine.Core.Dogma;
using System.Text.Json.Serialization;

namespace NEngine.Core;

public sealed record EnergyAssistanceApplication([property:JsonRequired] bool Allowed,[property:JsonRequired] double Multiplier,
    [property:JsonRequired] AttributeTrace Trace,DogmaTrace? NativeTrace,[property:JsonRequired] IReadOnlyList<string> EffectIds,
    [property:JsonRequired] string RuleVersion=EnergySystem.RuleVersion)
{
    public RemoteAssistanceSettings Settings=>new(Allowed,Multiplier);
}
