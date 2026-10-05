using NEngine.Admission.EveStaticData;
using NEngine.Core.Dogma;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;

namespace NEngine.Integration.Tests.NativeFitting.ChargeReference;

internal static class ChargeProjection
{
    // Raw pair inputs only, not an eligibility calculator or a graph-root execution trace.
    internal static object Sources(EffectFixture fixture, EveFitRequest request)
        => request.Items.Where(i => i.ChargeTypeId.HasValue).Select(input => new
        {
            input.Id, input.TypeId, input.ChargeTypeId, input.Online,
            Module = Pair(input.TypeId, "module." + input.Id, fixture),
            Charge = Pair(input.ChargeTypeId!.Value, "charge." + input.Id, fixture),
        }).ToArray();

    private static object Pair(int type, string id, EffectFixture fixture)
    {
        var node = fixture.Plan.Instances.Single(i => i.Id == id);
        var attributes = fixture.Store.ExplicitAttributes(type);
        return new
        {
            node.Id, node.TypeId, node.GroupId, node.CategoryId, TypeSource = Identity(node.TypeSource!),
            ExplicitPairInputs = new[] { 604, 605, 606, 609, 610, 128 }.Where(attributes.ContainsKey)
                .Select(key => new { Raw = fixture.Store.Attribute(type, key),
                    Instance = new { node.Attributes[key].Value, node.Attributes[key].Origin,
                        Source = Identity(node.Attributes[key].Source) } }).ToArray(),
        };
    }

    // File hashes + exact record line/ID bind the full original; do not duplicate entire SDE rows per value.
    private static object Identity(EveStaticRecord record) => new
    {
        record.Table, record.Id, record.Status,
        Sources = record.Sources.Select(s => new { s.File, s.Line }).ToArray(),
    };
}
