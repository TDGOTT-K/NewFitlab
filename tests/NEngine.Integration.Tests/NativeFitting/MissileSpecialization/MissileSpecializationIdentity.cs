using System.Security.Cryptography;
using System.Text;
using NEngine.Admission.NativeFitting;
using NEngine.Core.Dogma;
using NEngine.Kernel.Attributes;
using Xunit;

namespace NEngine.Integration.Tests.NativeFitting.MissileSpecialization;

// Identity contract encoder: original admitted fields were compared to public frozen instances/definitions;
// every edge, bit and formula below comes from the independent public frozen snapshot, never native edges.
internal static class MissileSpecializationIdentity
{
    internal static string Selection(AdmittedEveNativeQuery query)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        Text(writer, "native-selection"); Text(writer, "native-explicit-graph-v1");
        writer.Write(query.Selections.Count);
        foreach (var selection in query.Selections)
        { Text(writer, selection.SourceId); writer.Write(selection.EffectId); }
        return Hash(stream);
    }

    internal static string Graph(AdmittedEveNativeQuery query, EveFittingGraphSnapshot snapshot)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        Text(writer, "native-graph"); Text(writer, "native-explicit-graph-v1");
        var binding = query.Binding;
        Text(writer, binding.Format); Text(writer, binding.SourceCommit); writer.Write(binding.BuildNumber);
        Text(writer, binding.OfficialArchiveSha256); Text(writer, binding.ManifestSha256);
        Text(writer, query.SubsetSha256); Text(writer, query.SourceManifestSha256);
        Text(writer, query.InputSha256); Text(writer, Selection(query));
        writer.Write(query.InstancePlan.Definitions.Count);
        foreach (var definition in query.InstancePlan.Definitions)
        {
            writer.Write(definition.Record.Id); Number(writer, definition.DefaultValue);
            writer.Write(definition.Stackable); Integer(writer, definition.MinAttributeId);
            Integer(writer, definition.MaxAttributeId);
        }
        writer.Write(snapshot.Graph.Items.Count);
        foreach (var item in snapshot.Graph.Items)
        {
            Text(writer, item.Id); writer.Write(item.Attributes.Count);
            // The byte contract uses original admitted declaration order, not dictionary sorting.
            var original = query.InstancePlan.Instances.Single(i => i.Id == item.Id);
            foreach (var attribute in original.Attributes.Keys)
            { writer.Write(attribute); writer.Write(BitConverter.DoubleToInt64Bits(item.Attributes[attribute].Value)); }
        }
        writer.Write(snapshot.Graph.Modifiers.Count);
        foreach (var edge in snapshot.Graph.Modifiers)
        {
            Text(writer, edge.Id); Text(writer, edge.SourceId); writer.Write(edge.SourceAttribute);
            Text(writer, edge.TargetId); writer.Write(edge.TargetAttribute); writer.Write(edge.Operation);
            writer.Write(edge.PenaltyEligible); writer.Write(edge.EffectId); Text(writer, edge.PenaltyGroup);
            Formula(writer, edge.Formula);
        }
        return Hash(stream);
    }

    private static void Formula(BinaryWriter writer, DogmaFormula? formula)
    {
        writer.Write(formula is not null);
        if (formula is null) return;
        Assert.Equal("reference", formula.Operation);
        writer.Write((int)FormulaOp.Slot); Number(writer, formula.Constant);
        writer.Write(formula.ItemId is not null && formula.AttributeId is not null);
        if (formula.ItemId is { } item && formula.AttributeId is { } id)
        { Text(writer, item); writer.Write(id); }
        writer.Write(formula.RequirePositive); writer.Write(formula.Arguments.Count);
        foreach (var child in formula.Arguments) Formula(writer, child);
    }

    private static void Text(BinaryWriter writer, string text)
    { var bytes = Encoding.UTF8.GetBytes(text); writer.Write(bytes.Length); writer.Write(bytes); }
    private static void Number(BinaryWriter writer, double? value)
    { writer.Write(value.HasValue); if (value.HasValue) writer.Write(BitConverter.DoubleToInt64Bits(value.Value)); }
    private static void Integer(BinaryWriter writer, int? value)
    { writer.Write(value.HasValue); if (value.HasValue) writer.Write(value.Value); }
    private static string Hash(MemoryStream stream) => Convert.ToHexStringLower(SHA256.HashData(stream.ToArray()));
}
