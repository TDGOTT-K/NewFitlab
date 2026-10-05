using System.Globalization;
using NEngine.Admission.EveStaticData;
using NEngine.Admission.NativeFitting;
using NEngine.Dogma;

namespace NEngine.Host.Static.Output;

internal static partial class OrdinaryProjection
{
    // Explicit ordered fields. The numeric marker also preserves a missing double's three null fields.
    private readonly record struct Numeric(double? Value);
    private static Numeric N(double? value) => new(value);
    private static object J(params (string Name, object? Value)[] fields)
    {
        var result = new Dictionary<string, object?>();
        foreach (var (name, value) in fields)
        {
            if (value is Numeric numeric)
            {
                var x = numeric.Value;
                result.Add(name, x is double v && double.IsFinite(v) ? x : null);
                result.Add(name + "Bits", x is double number
                    ? BitConverter.DoubleToInt64Bits(number).ToString("x16", CultureInfo.InvariantCulture) : null);
                result.Add(name + "Class", x is not double d ? null : double.IsFinite(d) ? "finite"
                    : double.IsPositiveInfinity(d) ? "positiveInfinity"
                    : double.IsNegativeInfinity(d) ? "negativeInfinity" : "nan");
            }
            else result.Add(name, value is Enum e ? e.ToString() : value);
        }
        return result;
    }
    private static object? Record(EveStaticRecord? r) => EveNativeStaticOutput.Record(r);
    private static object PlanRef(EveFitInstancePlan p) => J(("inputSha256", p.InputSha256),
        ("binding", EveNativeStaticOutput.Binding(p.Binding)), ("subsetSha256", p.SubsetSha256),
        ("sourceManifestSha256", p.SourceManifestSha256));
    private static object Root(EveNativeQualificationRoot r) => J(("itemId", r.ItemId),
        ("attributeId", r.AttributeId));
    private static object Key(AttributeKey r) => J(("itemId", r.Item), ("attributeId", r.Attribute));
    private static object PairRef(EveOrdinaryChargePair p) => J(("pairIndex", p.PairIndex),
        ("moduleIndex", p.ModuleIndex), ("moduleInstanceIndex", p.ModuleInstanceIndex),
        ("chargeInstanceIndex", p.ChargeInstanceIndex), ("module", p.Module.Id), ("charge", p.Charge.Id));
    private static object PairPlanRef(EveOrdinaryWeaponPairPlan p) => J(("pairIndex", p.Pair.PairIndex),
        ("moduleIndex", p.Pair.ModuleIndex), ("moduleInstanceIndex", p.Pair.ModuleInstanceIndex),
        ("chargeInstanceIndex", p.Pair.ChargeInstanceIndex), ("module", p.Pair.Module.Id),
        ("charge", p.Pair.Charge.Id), ("rootOffset", p.RootOffset), ("rootCount", p.RootCount));
    private static object? Definition(EveAttributeMetadata? d) => d is null ? null : J(
        ("record", Record(d.Record)), ("name", d.Name), ("unitId", d.UnitId), ("defaultValue", N(d.DefaultValue)),
        ("stackable", d.Stackable), ("minAttributeId", d.MinAttributeId), ("maxAttributeId", d.MaxAttributeId));
    private static object? Unit(EveUnitMetadata? u) => u is null ? null : J(
        ("record", Record(u.Record)), ("name", u.Name));
    private static object? Value(EveFitInstanceValue? v) => v is null ? null : J(
        ("value", N(v.Value)), ("origin", v.Origin), ("source", Record(v.Source)));
    private static object Raw(EveAttributeValue v) => J(("status", v.Status), ("value", N(v.Value)),
        ("unitId", v.UnitId), ("origin", v.Origin), ("source", Record(v.Source)));
    private static object? State(EveFitDeclaredState? s) => s is null ? null : J(
        ("instanceId", s.InstanceId), ("active", s.Active), ("slotIndex", s.SlotIndex));
    private static object Diagnostic(EveFitInstanceDiagnostic d) => J(("kind", d.Kind), ("path", d.Path),
        ("instanceId", d.InstanceId), ("skillTypeId", d.SkillTypeId), ("actualLevel", d.ActualLevel),
        ("requiredLevel", d.RequiredLevel));
    private static object? Details(string? path, int? type, string? instance, string? resource,
        double? used, double? limit, int? skill, IReadOnlyList<string>? dependencies) => J(
        ("fieldPath", path), ("typeId", type), ("instanceId", instance), ("resourceId", resource),
        ("used", N(used)), ("limit", N(limit)), ("skillTypeId", skill), ("dependencies", dependencies));
    private static object? Dogma(EveTypeDogmaMetadata? d) => d is null ? null : J(
        ("record", Record(d.Record)), ("attributes", d.Attributes.Select(a => J(
            ("attributeId", a.AttributeId), ("value", N(a.Value))))),
        ("effects", d.Effects.Select(EffectReference)));
    private static object EffectReference(EveTypeEffect e) => J(("effectId", e.EffectId),
        ("isDefault", e.IsDefault));
    private static object Effect(EveEffectMetadata e) => J(("record", Record(e.Record)), ("name", e.Name),
        ("categoryId", e.CategoryId), ("dischargeAttributeId", e.DischargeAttributeId),
        ("durationAttributeId", e.DurationAttributeId), ("rangeAttributeId", e.RangeAttributeId),
        ("falloffAttributeId", e.FalloffAttributeId), ("trackingSpeedAttributeId", e.TrackingSpeedAttributeId),
        ("modifiers", e.Modifiers.Select(m => J(("function", m.Function), ("domain", m.Domain),
            ("operation", m.Operation), ("modifiedAttributeId", m.ModifiedAttributeId),
            ("modifyingAttributeId", m.ModifyingAttributeId), ("skillTypeId", m.SkillTypeId),
            ("groupId", m.GroupId), ("effectId", m.EffectId)))), ("status", e.Status));
    private static object Modifier(EveNativeEdgeSource m) => J(("selectionIndex", m.SelectionIndex),
        ("selection", J(("sourceId", m.Selection.SourceId), ("effectId", m.Selection.EffectId))),
        ("effectSource", Record(m.EffectSource)), ("edge", EveNativeStaticOutput.Edge(m.Edge)));
    private static object Numbers(IEnumerable<double> values) => values.Select(v => J(("value", N(v))));
}
