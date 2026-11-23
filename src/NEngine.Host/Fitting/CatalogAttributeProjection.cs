using NEngine.Data;

namespace NEngine.Host.Fitting;

/// <summary>Projects the official metadata and raw definition of an already resolved attribute.</summary>
internal static class CatalogAttributeProjection
{
    internal static CatalogAttributeInfo Info(StaticData data, CatalogNames names, in AttributeDef attribute)
    {
        var unitId = Reference(attribute.UnitId);
        var unit = unitId is { } id ? new CatalogUnitInfo(names.Get(SdeNameKind.Unit, id)) : null;
        return new(data.Name(attribute), names.Get(SdeNameKind.Attribute, attribute.AttributeId), unitId, unit);
    }

    internal static CatalogAttributeDefinition Definition(in AttributeDef attribute) =>
        new(attribute.DefaultValue, attribute.Stackable, attribute.HighIsGood,
            Reference(attribute.MinAttributeId), Reference(attribute.MaxAttributeId));

    // Negative sentinels mean no declaration. Zero and unresolved nonnegative IDs remain raw references.
    private static int? Reference(int id) => id < 0 ? null : id;
}
