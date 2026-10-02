using System.Text.Json;
using NEngine.Testing;

namespace NEngine.Integration.Tests.Boundary;

internal sealed record SnapshotCell(ScalarKind Kind, long Bits, string? Text = null)
{
    internal static SnapshotCell Integer(long value) => new(ScalarKind.Int64, value);
    internal static SnapshotCell Number(double value) => new(ScalarKind.DoubleBits,
        BitConverter.DoubleToInt64Bits(value));
    internal static SnapshotCell String(string? value) => new(ScalarKind.Text, 0, value ?? "");
    internal static SnapshotCell Boolean(bool value) => new(ScalarKind.Boolean, value ? 1 : 0);

    internal Scalar Scalar() => Kind switch
    {
        ScalarKind.Int64 => NEngine.Testing.Scalar.Integer(Bits),
        ScalarKind.DoubleBits => NEngine.Testing.Scalar.Number(BitConverter.Int64BitsToDouble(Bits)),
        ScalarKind.Text => NEngine.Testing.Scalar.String(Text!),
        ScalarKind.Boolean => NEngine.Testing.Scalar.Boolean(Bits != 0),
        _ => throw new InvalidDataException("Unknown snapshot scalar kind.")
    };
}

internal sealed record SnapshotRow(string Identity, Dictionary<string, SnapshotCell> Fields)
{
    internal RecordProjection Project() => new(Fields.Select(p => (p.Key, p.Value.Scalar())).ToArray());
}

internal sealed record BoundarySnapshot(long TimeUs, Dictionary<string, SnapshotCell> State,
    Dictionary<string, List<SnapshotRow>> Collections)
{
    internal BoundaryProjection Project() => new(TimeUs, BoundaryShape.Schema,
        new(State.Select(p => (p.Key, p.Value.Scalar())).ToArray()),
        Collections.Select(p => new ProjectedCollection(p.Key,
            p.Value.Select(r => new ProjectedRecord(r.Identity, r.Project())).ToArray())).ToArray());
}

internal static class BoundaryShape
{
    private static FieldDefinition I(string name) => new(name, ScalarKind.Int64);
    private static FieldDefinition N(string name) => new(name, ScalarKind.DoubleBits);
    private static FieldDefinition T(string name) => new(name, ScalarKind.Text);
    private static FieldDefinition B(string name) => new(name, ScalarKind.Boolean);
    private static CollectionDefinition Set(string name, params FieldDefinition[] fields) =>
        new(name, new(fields), CollectionOrder.ByIdentity);
    private static CollectionDefinition Sequence(string name, params FieldDefinition[] fields) =>
        new(name, new(fields), CollectionOrder.Sequence);

    // This required field set is independent of either adapter and the saved expected values.
    internal static readonly ProjectionSchema Schema = new("t102-frozen-boundary-v1",
        new(I("revision"), I("nextDecisionUs"), I("eventSequence"), I("processedBoundaries"), B("budgetExhausted")),
        Set("ships", T("team"), N("hitpoints"), N("capacitor"), N("maxSpeed"), B("destroyed"), T("presence"),
            N("positionX"), N("positionY"), N("positionZ"), N("velocityX"), N("velocityY"), N("velocityZ"),
            N("commandX"), N("commandY"), N("commandZ")),
        Set("abilities", T("ship"), T("mechanism"), T("target"), B("active"), I("readyAtUs"), I("activations"),
            I("ammo"), N("cost"), N("damage"), I("cycleUs"), T("retryJson"),
            B("retryPresent"), I("reloadDueUs"), B("reloadPresent"), I("reloadReserved")),
        Set("effects", T("source"), T("ability"), T("target"), T("rule"), T("channel"), T("status"),
            N("percent"), I("startedAtUs"), I("expiresAtUs"), I("ordinal"), T("endReason"),
            I("endedAtUs"), B("endedPresent"), I("startSequence"), I("endSequence"), T("cause")),
        Set("missiles", T("source"), T("target"), T("status"), N("hitpoints"), B("readyToImpact"),
            I("expiresAtUs"), N("damage"), N("positionX"), N("positionY"), N("positionZ")),
        Set("bombs", T("source"), T("status"), N("hitpoints"), I("detonateAtUs"), I("endedAtUs"),
            B("endedPresent"), N("damage"), N("radius"), N("positionX"), N("positionY"), N("positionZ")),
        Set("locks", T("ship"), T("target"), I("readyAtUs"), N("progress"), B("completed")),
        Set("commands", T("hash")),
        Set("warpRequests", T("ship"), T("status"), T("reason"), I("endSequence"),
            T("entryJson"), T("paymentJson")),
        Set("spatialTrips", T("ship"), T("status"), T("json")),
        Set("repairs", T("source"), T("target"), T("status"), I("dueAtUs")),
        Sequence("observations", T("team"), I("timeUs"), I("revision"), T("json")),
        Sequence("decisions", T("team"), I("timeUs"), T("json")),
        Sequence("events", I("sequence"), I("timeUs"), T("kind"), T("source"), T("target"), T("entity"),
            N("amount"), B("amountPresent"), T("reason"), T("cause"), T("payloadJson")));
}

internal sealed class SavedBoundaryAdapter(IReadOnlyList<BoundarySnapshot> snapshots) : IBoundaryAdapter
{
    public BoundaryProjection AdvanceAndProject(long timeUs) =>
        snapshots.Single(s => s.TimeUs == timeUs).Project();
}

internal static class BoundaryFiles
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    internal static string Root()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "docs", "contracts", "phase-contract.json")))
                return current.FullName;
            current = current.Parent;
        }
        throw new DirectoryNotFoundException("The T102 repository root was not found.");
    }

    internal static T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json)!;
}
