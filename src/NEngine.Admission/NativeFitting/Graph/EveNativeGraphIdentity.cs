using System.Security.Cryptography;
using System.Text;
using NEngine.Dogma;

namespace NEngine.Admission.NativeFitting;

internal static class EveNativeGraphIdentity
{
    internal static string Selections(IReadOnlyList<EveNativeEffectSelection> selections)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        Text(writer, "native-selection"); Text(writer, "native-explicit-graph-v1");
        writer.Write(selections.Count);
        foreach (var selection in selections) { Text(writer, selection.SourceId); writer.Write(selection.EffectId); }
        return Hash(stream);
    }

    internal static string Graph(AdmittedEveNativeQuery query, AttributeGraph graph,
        IReadOnlyList<EveNativeEdgeSource> edges)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        Text(writer, "native-graph"); Text(writer, query.RuleVersion);
        var binding = query.Binding;
        Text(writer, binding.Format); Text(writer, binding.SourceCommit); writer.Write(binding.BuildNumber);
        Text(writer, binding.OfficialArchiveSha256); Text(writer, binding.ManifestSha256);
        Text(writer, query.SubsetSha256); Text(writer, query.SourceManifestSha256);
        Text(writer, query.InputSha256); Text(writer, query.SelectionSha256);
        writer.Write(graph.Definitions.Count);
        foreach (var d in graph.Definitions)
        {
            writer.Write(d.Id); Number(writer, d.DefaultValue); writer.Write(d.Stackable);
            Integer(writer, d.LowerBound); Integer(writer, d.UpperBound);
        }
        writer.Write(graph.Items.Count);
        foreach (var item in graph.Items)
        {
            Text(writer, item.Id); writer.Write(item.Values.Count);
            foreach (var value in item.Values)
            { writer.Write(value.Key); writer.Write(BitConverter.DoubleToInt64Bits(value.Value)); }
        }
        writer.Write(edges.Count);
        foreach (var source in edges)
        {
            var e = source.Edge;
            Text(writer, e.Id); Text(writer, e.SourceId); writer.Write(e.SourceAttribute);
            Text(writer, e.TargetId); writer.Write(e.TargetAttribute); writer.Write(e.Operation);
            writer.Write(e.PenaltyEligible); writer.Write(e.EffectId); Text(writer, e.PenaltyGroup);
            Formula(writer, e.BoundFormula);
        }
        return Hash(stream);
    }

    private static void Formula(BinaryWriter writer, AttributeFormula? formula)
    {
        writer.Write(formula is not null);
        if (formula is null) return;
        writer.Write((int)formula.Operation); Number(writer, formula.Constant);
        writer.Write(formula.Reference.HasValue);
        if (formula.Reference is { } reference)
        { Text(writer, reference.Item); writer.Write(reference.Attribute); }
        writer.Write(formula.RequirePositive);
        writer.Write(formula.Arguments?.Count ?? 0);
        if (formula.Arguments is { } arguments)
            foreach (var argument in arguments) Formula(writer, argument);
    }

    private static void Text(BinaryWriter writer, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text); writer.Write(bytes.Length); writer.Write(bytes);
    }
    private static void Number(BinaryWriter writer, double? value)
    { writer.Write(value.HasValue); if (value.HasValue) writer.Write(BitConverter.DoubleToInt64Bits(value.Value)); }
    private static void Integer(BinaryWriter writer, int? value)
    { writer.Write(value.HasValue); if (value.HasValue) writer.Write(value.Value); }
    private static string Hash(MemoryStream stream) => Convert.ToHexStringLower(SHA256.HashData(stream.ToArray()));
}
