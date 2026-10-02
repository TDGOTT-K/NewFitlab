using System.Globalization;

namespace NEngine.Testing;

public readonly record struct Scalar
{
    private Scalar(ScalarKind kind, long bits, string? text)
    {
        Kind = kind; Bits = bits; Text = text;
    }
    public ScalarKind Kind { get; }
    public long Bits { get; }
    public string? Text { get; }
    public static Scalar Integer(long value) => new(ScalarKind.Int64, value, null);
    public static Scalar Number(double value) =>
        new(ScalarKind.DoubleBits, BitConverter.DoubleToInt64Bits(value), null);
    public static Scalar String(string value) => new(ScalarKind.Text, 0, value ?? throw new ArgumentNullException());
    public static Scalar Boolean(bool value) => new(ScalarKind.Boolean, value ? 1 : 0, null);
    public override string ToString() => Kind switch
    {
        ScalarKind.DoubleBits => "0x" + unchecked((ulong)Bits).ToString("X16", CultureInfo.InvariantCulture),
        ScalarKind.Text => Text!, ScalarKind.Boolean => Bits != 0 ? "true" : "false",
        _ => Bits.ToString(CultureInfo.InvariantCulture)
    };
}

public sealed class RecordProjection
{
    internal SortedDictionary<string, Scalar> Values { get; } = new(StringComparer.Ordinal);
    public RecordProjection(params (string Name, Scalar Value)[] fields)
    {
        foreach (var field in fields)
            if (!Values.TryAdd(field.Name, field.Value))
                throw new ProjectionContractException(field.Name, "duplicate field");
    }
}

public sealed record ProjectedRecord(string Identity, RecordProjection Value);
public sealed record ProjectedCollection(string Name, IReadOnlyList<ProjectedRecord> Records);

/// <summary>Immutable output; identities distinguish entities, sequence position distinguishes events.</summary>
public sealed class BoundaryProjection
{
    public long TimeUs { get; }
    public ProjectionSchema Schema { get; }
    internal RecordProjection State { get; }
    internal SortedDictionary<string, ProjectedRecord[]> Collections { get; } = new(StringComparer.Ordinal);

    public BoundaryProjection(long timeUs, ProjectionSchema schema, RecordProjection state,
        params ProjectedCollection[] collections)
    {
        TimeUs = timeUs;
        Schema = schema;
        State = state;
        schema.State.Validate(state, "state");
        foreach (var collection in collections)
        {
            if (!schema.Collections.TryGetValue(collection.Name, out var definition))
                throw new ProjectionContractException(collection.Name, "undeclared collection");
            var records = collection.Records.ToArray();
            if (!Collections.TryAdd(collection.Name, records))
                throw new ProjectionContractException(collection.Name, "duplicate collection");
            var identities = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < records.Length; i++)
            {
                ArgumentException.ThrowIfNullOrEmpty(records[i].Identity);
                if (definition.Order == CollectionOrder.ByIdentity && !identities.Add(records[i].Identity))
                    throw new ProjectionContractException(collection.Name, "duplicate record identity");
                definition.Record.Validate(records[i].Value, collection.Name + "[" + i + "]");
            }
            if (definition.Order == CollectionOrder.ByIdentity)
                Array.Sort(records, (a, b) => string.CompareOrdinal(a.Identity, b.Identity));
        }
        foreach (var required in schema.Collections.Keys)
            if (!Collections.ContainsKey(required))
                throw new ProjectionContractException(required, "missing required collection, even if empty");
    }
}
