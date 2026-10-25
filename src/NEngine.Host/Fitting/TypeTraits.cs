using NEngine.Data;

namespace NEngine.Host.Fitting;

public sealed record TypeTraitsRequest(string SchemaVersion, int TypeId);
public sealed record TypeTraitsResponse(string SchemaVersion, string EngineVersion, int DataBuild,
    string DataSourceSha256, int TypeId, string Source, string Semantics, string TextFormat, CatalogTraits? Traits);
public sealed record CatalogTraits(int? IconId, IReadOnlyList<CatalogTraitBonus>? RoleBonuses,
    IReadOnlyList<CatalogTraitSkill>? Types, IReadOnlyList<CatalogTraitBonus>? MiscBonuses);
public sealed record CatalogTraitSkill(int DeclarationIndex, int SkillTypeId, IReadOnlyList<CatalogTraitBonus> Bonuses);
public sealed record CatalogTraitBonus(int DeclarationIndex, int? Importance, double? Bonus, int? UnitId,
    CatalogUnitInfo? Unit, bool? IsPositive, IReadOnlyDictionary<string, string>? BonusText);

/// <summary>Verbatim official display declarations, not formulas, active bonuses or trusted HTML.</summary>
public sealed class TypeTraits(StaticData data)
{
    public const string Version = "type-traits-v1";
    public const string Source = "official-sde:typeBonus";
    private readonly CatalogNames names = new(data);

    public TypeTraitsResponse Describe(TypeTraitsRequest request)
    {
        if (request.SchemaVersion != Version)
            throw RpcFault.InvalidParams($"Expected schemaVersion '{Version}'.");
        if (request.TypeId < 0 || !data.TryGetType(request.TypeId, out _))
            throw RpcFault.InvalidParams($"Unknown typeId {request.TypeId}.");
        CatalogTraits? traits = null;
        if (data.TryGetTypeTraits(request.TypeId, out var row))
        {
            CatalogTraitSkill[]? skills = null;
            if (row.SkillCount >= 0)
            {
                var groups = data.TraitSkills(row);
                skills = new CatalogTraitSkill[groups.Length];
                for (var i = 0; i < groups.Length; i++)
                    skills[i] = new(i, groups[i].SkillTypeId, Bonuses(groups[i].BonusStart, groups[i].BonusCount)!);
            }
            traits = new(row.HasIcon ? row.IconId : null, Bonuses(row.RoleStart, row.RoleCount),
                skills, Bonuses(row.MiscStart, row.MiscCount));
        }
        return new(Version, FitEvalContract.EngineVersion, data.Build, data.SourceSha256, request.TypeId,
            Source, "display-declarations", "eve-markup", traits);
    }

    private CatalogTraitBonus[]? Bonuses(int start, int count)
    {
        if (count < 0) return null;
        var rows = data.TraitBonuses(start, count);
        var result = new CatalogTraitBonus[rows.Length];
        for (var i = 0; i < result.Length; i++)
        {
            var row = rows[i];
            Dictionary<string, string>? texts = null;
            if (row.TranslationCount >= 0)
            {
                texts = new(StringComparer.Ordinal);
                foreach (var t in data.TraitTranslations(row)) texts.Add(data.TraitLanguage(t), data.TraitText(t));
            }
            var fields = row.Fields;
            var unitId = (fields & TraitBonusFields.Unit) != 0 ? (int?)row.UnitId : null;
            result[i] = new(i, (fields & TraitBonusFields.Importance) != 0 ? row.Importance : null,
                (fields & TraitBonusFields.Bonus) != 0 ? row.Bonus : null, unitId,
                unitId is { } id ? new(names.Get(SdeNameKind.Unit, id)) : null,
                (fields & TraitBonusFields.IsPositive) != 0 ? row.IsPositive : null, texts);
        }
        return result;
    }
}
