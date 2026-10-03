using NEngine.Testing;

namespace NEngine.Integration.Tests.Combat;

/// <summary>
/// Required fields of the combat slice. Shared by both adapters and independent of either: a field
/// dropped on both sides still fails, because the schema demands it. Extend it only together with the
/// capture tool and a re-captured corpus.
/// </summary>
internal static class CombatProjection
{
    private static FieldDefinition I(string name) => new(name, ScalarKind.Int64);
    private static FieldDefinition N(string name) => new(name, ScalarKind.DoubleBits);
    private static FieldDefinition T(string name) => new(name, ScalarKind.Text);
    private static FieldDefinition B(string name) => new(name, ScalarKind.Boolean);

    internal static readonly ProjectionSchema Schema = new("combat-slice-v1",
        new(I("events")),
        new("ships", new(N("shield"), N("armor"), N("hull"), N("capacitor")), CollectionOrder.ByIdentity),
        new("modules", new(B("active"), I("readyAtUs"), B("retryPresent"), I("retryAtUs"), I("activations"),
            I("ammo"), B("reloadPresent"), I("reloadDueUs"), I("reloadReserved"), I("reserve")),
            CollectionOrder.ByIdentity),
        new("repairs", new(I("dueAtUs")), CollectionOrder.ByIdentity),
        new("events", new(I("sequence"), I("timeUs"), T("kind"), T("source"), T("target"), T("entity"),
            N("amount"), B("amountPresent"), T("reason"), T("cause")), CollectionOrder.Sequence));

    internal static RecordProjection Ship(double shield, double armor, double hull, double capacitor) =>
        new(("shield", Scalar.Number(shield)), ("armor", Scalar.Number(armor)), ("hull", Scalar.Number(hull)),
            ("capacitor", Scalar.Number(capacitor)));

    internal static RecordProjection Module(bool active, long readyAtUs, long? retryAtUs, long activations,
        int ammo, long? reloadDueUs, int reloadReserved, int reserve) =>
        new(("active", Scalar.Boolean(active)), ("readyAtUs", Scalar.Integer(readyAtUs)),
            ("retryPresent", Scalar.Boolean(retryAtUs is not null)), ("retryAtUs", Scalar.Integer(retryAtUs ?? -1)),
            ("activations", Scalar.Integer(activations)), ("ammo", Scalar.Integer(ammo)),
            ("reloadPresent", Scalar.Boolean(reloadDueUs is not null)),
            ("reloadDueUs", Scalar.Integer(reloadDueUs ?? -1)), ("reloadReserved", Scalar.Integer(reloadReserved)),
            ("reserve", Scalar.Integer(reserve)));

    internal static RecordProjection Event(long sequence, long timeUs, string kind, string? source,
        string? target, string? entity, double? amount, string? reason, string? cause) =>
        new(("sequence", Scalar.Integer(sequence)), ("timeUs", Scalar.Integer(timeUs)), ("kind", Scalar.String(kind)),
            ("source", Scalar.String(source ?? "")), ("target", Scalar.String(target ?? "")),
            ("entity", Scalar.String(entity ?? "")), ("amount", Scalar.Number(amount ?? 0)),
            ("amountPresent", Scalar.Boolean(amount is not null)), ("reason", Scalar.String(reason ?? "")),
            ("cause", Scalar.String(cause ?? "")));

    internal static RecordProjection Due(long dueAtUs) => new(("dueAtUs", Scalar.Integer(dueAtUs)));
}
