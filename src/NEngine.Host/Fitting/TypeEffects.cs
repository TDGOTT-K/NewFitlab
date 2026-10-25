using NEngine.Data;

namespace NEngine.Host.Fitting;

public sealed record TypeEffectsRequest(string SchemaVersion, int TypeId);
public sealed record TypeEffectsResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, int TypeId, string Source, string Semantics,
    IReadOnlyList<CatalogEffectDeclaration> Effects);
public sealed record CatalogEffectDeclaration(int EffectId, bool IsDefault, string Name, int Category,
    bool IsOffensive, bool IsAssistance, CatalogAttributeReference? DurationAttribute,
    CatalogAttributeReference? DischargeAttribute, CatalogAttributeReference? RangeAttribute,
    CatalogAttributeReference? FalloffAttribute, CatalogAttributeReference? TrackingSpeedAttribute,
    CatalogAttributeReference? ResistanceAttribute, IReadOnlyList<CatalogModifierDeclaration> Modifiers);
public sealed record CatalogAttributeReference(int AttributeId, CatalogAttributeInfo? Info);
public sealed record CatalogModifierDeclaration(int DeclarationIndex, string Func, string Domain, int? Operation,
    CatalogAttributeReference? ModifiedAttribute, CatalogAttributeReference? ModifyingAttribute,
    CatalogModifierFilter? Filter);
public sealed record CatalogModifierFilter(string Kind, int Id);

/// <summary>Imported static declarations, not executed effects or fitting/combat support classifications.</summary>
public sealed class TypeEffects(StaticData data)
{
    public const string Version = "type-effects-v1";
    public const string Source = "official-sde:typeDogma.dogmaEffects+dogmaEffects";
    private readonly CatalogNames names = new(data);

    public TypeEffectsResponse Describe(TypeEffectsRequest request)
    {
        if (request.SchemaVersion != Version)
            throw RpcFault.InvalidParams($"Expected schemaVersion '{Version}'.");
        if (request.TypeId < 0 || !data.TryGetType(request.TypeId, out var type))
            throw RpcFault.InvalidParams($"Unknown typeId {request.TypeId}.");
        var declarations = data.TypeEffects(type);
        var effects = new CatalogEffectDeclaration[declarations.Length];
        for (var i = 0; i < effects.Length; i++)
        {
            var declaration = declarations[i];
            var effect = data.Effect(declaration.EffectId);
            var imported = data.Modifiers(effect);
            var modifiers = new CatalogModifierDeclaration[imported.Length];
            for (var j = 0; j < modifiers.Length; j++) modifiers[j] = Modifier(imported[j], j);
            effects[i] = new(effect.EffectId, declaration.IsDefault, data.Name(effect), (int)effect.Category,
                effect.IsOffensive, effect.IsAssistance, Attribute(effect.DurationAttributeId),
                Attribute(effect.DischargeAttributeId), Attribute(effect.RangeAttributeId),
                Attribute(effect.FalloffAttributeId), Attribute(effect.TrackingSpeedAttributeId),
                Attribute(effect.ResistanceAttributeId), modifiers);
        }
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256, request.TypeId,
            Source, "static-declarations", effects);
    }

    private CatalogAttributeReference? Attribute(int id)
    {
        if (id < 0) return null;
        // Preserve an unresolved positive reference, rather than inventing a name or silently dropping its ID.
        if (!data.TryGetAttribute(id, out var definition)) return new(id, null);
        var unitId = definition.UnitId >= 0 ? (int?)definition.UnitId : null;
        var unit = unitId is { } value ? new CatalogUnitInfo(names.Get(SdeNameKind.Unit, value)) : null;
        return new(id, new(data.Name(definition), names.Get(SdeNameKind.Attribute, id), unitId, unit));
    }

    private CatalogModifierDeclaration Modifier(Modifier modifier, int index)
    {
        var func = modifier.Func switch
        {
            ModifierFunc.ItemModifier => "ItemModifier",
            ModifierFunc.LocationModifier => "LocationModifier",
            ModifierFunc.LocationGroupModifier => "LocationGroupModifier",
            ModifierFunc.LocationRequiredSkillModifier => "LocationRequiredSkillModifier",
            ModifierFunc.OwnerRequiredSkillModifier => "OwnerRequiredSkillModifier",
            ModifierFunc.EffectStopper => "EffectStopper",
            _ => throw new InvalidOperationException("Unknown imported modifier function."),
        };
        var domain = modifier.Domain switch
        {
            ModifierDomain.Ship => "shipID",
            ModifierDomain.Char => "charID",
            ModifierDomain.Item => "itemID",
            ModifierDomain.Other => "otherID",
            ModifierDomain.Target => "targetID",
            ModifierDomain.Structure => "structureID",
            _ => throw new InvalidOperationException("Unknown imported modifier domain."),
        };
        var filterKind = modifier.Func switch
        {
            ModifierFunc.LocationGroupModifier => "groupId",
            ModifierFunc.LocationRequiredSkillModifier or ModifierFunc.OwnerRequiredSkillModifier => "skillTypeId",
            ModifierFunc.EffectStopper => "effectId",
            _ => null,
        };
        // Import uses -1 both for missing fields and for a valid assignment operation. Only EffectStopper
        // has no attribute operation in the pinned source; normal modifiers retain their signed integer.
        return new(index, func, domain, modifier.Func == ModifierFunc.EffectStopper ? null : modifier.Operation,
            Attribute(modifier.ModifiedAttributeId), Attribute(modifier.ModifyingAttributeId),
            filterKind is null || modifier.Filter < 0 ? null : new(filterKind, modifier.Filter));
    }
}
