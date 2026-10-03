using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public static class EveDeclarativeEffectExpansion
{
    public static EveDeclarativeEffectResult Compile(EveFitInstancePlan instances, AdmittedEveStaticData data,
        string sourceId, int effectId)
    {
        var bindings = new List<EveDeclarativeSemanticBinding>();
        if (instances.Binding != data.Binding || instances.SubsetSha256 != data.SubsetSha256
            || instances.SourceManifestSha256 != data.SourceManifestSha256)
            return new(null, new(EveDeclarativeFailure.DataBinding, "DATA_BINDING", "data", null,
                "Instance plan and static data identities differ."), bindings);
        var source = instances.Instances.FirstOrDefault(i => i.Id == sourceId);
        if (source is null)
            return new(null, new(EveDeclarativeFailure.Source, "SOURCE_NOT_FOUND", "sourceId", null,
                sourceId), bindings);
        var effect = data.Effects.FirstOrDefault(e => e.Record.Id == effectId);
        if (effect is null)
            return new(null, new(EveDeclarativeFailure.Effect, "EFFECT_NOT_FOUND", "effectId", null,
                effectId.ToString(System.Globalization.CultureInfo.InvariantCulture)), bindings);
        var edges = new List<EveDeclarativeEdge>();
        try
        {
            for (var ordinal = 0; ordinal < effect.Modifiers.Count; ordinal++)
            {
                var m = effect.Modifiers[ordinal];
                var declaration = new EveDeclarativeDeclaration(effect.Record, ordinal);
                if (m.Operation is null)
                    declaration.Fail(EveDeclarativeFailure.Operation, "DOGMA_OPERATION", "operation",
                        "Modifier lacks a numeric operator.");
                var operation = m.Operation!.Value;
                if (operation is < -1 or > 7)
                    declaration.Fail(EveDeclarativeFailure.Operation, "DOGMA_OPERATION", "operation",
                        operation.ToString(System.Globalization.CultureInfo.InvariantCulture));
                // Resolve's required field reads precede domain/function validation in the frozen call chain.
                var targetAttribute = declaration.Required(m.ModifiedAttributeId, "modifiedAttributeID");
                var sourceAttribute = declaration.Required(m.ModifyingAttributeId, "modifyingAttributeID");
                var targets = EveDeclarativeSelector.Resolve(instances, data, source, effectId, ordinal, m,
                    sourceAttribute, targetAttribute, operation, declaration, bindings);
                foreach (var target in targets)
                    edges.Add(new($"{source.Id}.{effectId}.{ordinal}.{target.Id}", source.Id, sourceAttribute,
                        target.Id, targetAttribute, operation,
                        source.CategoryId == 7 && source.Id != "mode" && effect.CategoryId != 5,
                        effectId, effectId == 2302 ? "damage_control" : "default"));
            }
            return new(new(instances, data, source, effect, edges, bindings), null, bindings);
        }
        catch (EveDeclarativeException ex) { return new(null, ex.Error, bindings); }
    }
}

internal sealed class EveDeclarativeDeclaration(EveStaticRecord source, int ordinal)
{
    internal int Required(int? value, string field)
    {
        if (value is null)
            Fail(EveDeclarativeFailure.Declaration, "DOGMA_DECLARATION", field, "Required member is missing.");
        return value!.Value;
    }

    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    internal void Fail(EveDeclarativeFailure category, string code, string field, string detail)
        => throw new EveDeclarativeException(new(category, code,
            $"{source.Sources[0].File.Path}:{source.Sources[0].Line}/modifierInfo/{ordinal}/{field}",
            ordinal, detail, source));
}
