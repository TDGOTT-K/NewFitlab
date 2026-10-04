using NEngine.Core.Dogma;
using NEngine.Integration.Tests.NativeFitting.Effects.Declarative;

namespace NEngine.Integration.Tests.NativeFitting.GroupReference;

// Source-backed rule call order; public Traces() is sorted and is NOT an execution event stream.
internal static class GroupProjection
{
    internal static object Sources(EffectFixture fixture, EveFitRequest request, EveFitAnalysis analysis)
    {
        var modules = request.Items.Select(input => new
        {
            Input = input, Node = fixture.Plan.Instances.Single(i => i.Id == "module." + input.Id),
            Effects = fixture.Data.TypeDogma.Single(d => d.Record.Id == input.TypeId).Effects,
        }).ToArray();
        var groups = modules.GroupBy(m => m.Node.GroupId).Select(group => new
        {
            GroupId = group.Key, InputIds = group.Select(m => m.Input.Id).ToArray(),
            Quantity = group.Select(m => m.Node.Id + "/1544").ToArray(),
            Online = group.Where(m => m.Input.Online).Select(m => m.Node.Id + "/978").ToArray(),
            Active = group.Where(m => m.Input.Active).Select(m => m.Node.Id + "/763").ToArray(),
        }).ToArray();
        var keys = new[] { "ship/101", "ship/102" }.Concat(groups.SelectMany(g =>
            g.Quantity.Concat(g.Online).Concat(g.Active))).ToArray();
        return new
        {
            Hardpoints = new[] { (Marker: 40, Attribute: 101), (Marker: 42, Attribute: 102) }.Select(p => new
            {
                p.Marker, Root = "ship/" + p.Attribute,
                FittedInputOrder = modules.Where(m => m.Effects.Any(e => e.EffectId == p.Marker))
                    .Select(m => m.Input.Id).ToArray(),
                FittedDisplayOrder = modules.Where(m => m.Effects.Any(e => e.EffectId == p.Marker))
                    .Select(m => m.Input.Id).Order(StringComparer.Ordinal).ToArray(),
            }).ToArray(),
            Groups = groups, RuleReadOrder = keys,
            TracesInRuleOrder = keys.Select(key => analysis.Attributes[key]).ToArray(),
        };
    }
}
