using NEngine.Core.Dogma;
using NEngine.Integration.Tests.EveStaticData;
using NEngine.Integration.Tests.NativeFitting.WeaponSourceReference;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileFlightReference;

internal static class MissileFlightSources
{
    // Inventory is not an execution trace. Rejected entry points expose no final graph or trace.
    internal static object Read(WeaponFixture fixture, EveFitAnalysis? analysis, EveFittingGraphSnapshot? snapshot)
    {
        var request = NEngine.Core.Wire.Parse<EveFitRequest>(System.Text.Encoding.UTF8.GetString(
            MissileFlightCases.Input()));
        return new
        {
            WeaponInventory = WeaponSources.Read(fixture, request),
            FlightInventory = request.Items.Where(item => item.ChargeTypeId.HasValue).Select(item => new
            {
                item.Id, item.TypeId, item.ChargeTypeId,
                Values = new[] { 37, 281, 9, 552 }.Select(attribute =>
                {
                    var id = "charge." + item.Id;
                    var instance = fixture.Plan.Instances.Single(i => i.Id == id);
                    var raw = fixture.Store.Attribute(instance.TypeId, attribute, allowDeclaredDefault: true);
                    var admitted = fixture.Data.Attribute(instance.TypeId, attribute, allowDeclaredDefault: true);
                    StaticDataFixture.Bits(raw.Value, admitted.Value);
                    instance.Attributes.TryGetValue(attribute, out var explicitValue);
                    if (explicitValue is not null) StaticDataFixture.Bits(raw.Value, explicitValue.Value);
                    DogmaTrace? final = null;
                    analysis?.Attributes.TryGetValue(id + "/" + attribute, out final);
                    var modifiers = snapshot?.Graph.Modifiers.Where(m => m.TargetId == id
                        && m.TargetAttribute == attribute).ToArray();
                    return new
                    {
                        AttributeId = attribute, Raw = raw, Admitted = admitted, ExplicitInstance = explicitValue,
                        Definition = fixture.Plan.Definitions.Single(d => d.Record.Id == attribute),
                        FinalTrace = final, Modifiers = modifiers,
                        Bindings = modifiers?.Select(m => new
                        {
                            Modifier = m, Source = snapshot!.Graph.Items.Single(i => i.Id == m.SourceId),
                            SourceInstance = fixture.Plan.Instances.Single(i => i.Id == m.SourceId),
                            Effect = m.EffectId == 0 ? null
                                : fixture.Data.Effects.Single(e => e.Record.Id == m.EffectId),
                        }).ToArray(),
                    };
                }).ToArray(),
            }).ToArray(),
        };
    }
}
