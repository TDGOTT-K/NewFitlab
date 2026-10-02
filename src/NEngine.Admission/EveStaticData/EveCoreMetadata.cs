namespace NEngine.Admission.EveStaticData;

internal sealed class EveCoreMetadata
{
    internal List<EveTypeMetadata> Types { get; } = [];
    internal List<EveGroupMetadata> Groups { get; } = [];
    internal List<EveCategoryMetadata> Categories { get; } = [];
    internal List<EveUnitMetadata> Units { get; } = [];
    internal List<EveAttributeMetadata> Attributes { get; } = [];
    internal List<EveTypeDogmaMetadata> TypeDogma { get; } = [];
    internal List<EveEffectMetadata> Effects { get; } = [];

    internal static EveCoreMetadata Compile(List<EveStaticRecord> records)
    {
        var index = records.ToDictionary(r => (r.Table, r.Id));
        var core = new EveCoreMetadata();
        foreach (var record in records)
        {
            core.Read(record, index, true);
            // Equal JSON numbers can have different schema kinds or bits. Validate every actual source.
            for (var i = 1; i < record.Sources.Count; i++)
                core.Read(new(record.Table, record.Id, new[] { record.Sources[i] }), index, false);
        }
        return core;
    }

    private void Read(EveStaticRecord record, Dictionary<(EveStaticTable, int), EveStaticRecord> index, bool project)
    {
        var source = record.Sources[0];
        var r = new EveDataJson(source.Raw, source.File.Path, source.Line, record.Id);
        void Ref(EveDataJson context, EveStaticTable table, int id, string field)
        {
            if (!index.ContainsKey((table, id)))
                context.Fail(EveStaticDataFailure.MissingReference, field,
                    "Missing " + EveDataManifest.TableNames[(int)table] + "/" + id);
        }
        int Id(EveDataJson context, string field, EveStaticTable table)
        {
            var id = context.Integer(field); Ref(context, table, id, field); return id;
        }
        int? Optional(EveDataJson context, string field, EveStaticTable table)
            => context.Has(field) ? Id(context, field, table) : null;
        switch (record.Table)
        {
            case EveStaticTable.Types:
                var type = new EveTypeMetadata(record, r.Localized("name"), Id(r, "groupID", EveStaticTable.Groups),
                    r.Boolean("published"), r.OptionalNumber("mass"), r.OptionalNumber("volume"),
                    r.OptionalNumber("capacity"));
                if (project) Types.Add(type);
                break;
            case EveStaticTable.Groups:
                var group = new EveGroupMetadata(record, r.Localized("name"),
                    Id(r, "categoryID", EveStaticTable.Categories), r.Boolean("published"));
                if (project) Groups.Add(group);
                break;
            case EveStaticTable.Categories:
                var category = new EveCategoryMetadata(record, r.Localized("name"), r.Boolean("published"));
                if (project) Categories.Add(category);
                break;
            case EveStaticTable.DogmaUnits:
                var unit = new EveUnitMetadata(record, r.Text("name"));
                if (project) Units.Add(unit);
                break;
            case EveStaticTable.DogmaAttributes:
                var attribute = new EveAttributeMetadata(record, r.Text("name"),
                    Optional(r, "unitID", EveStaticTable.DogmaUnits), r.OptionalNumber("defaultValue"),
                    r.Boolean("stackable"), Optional(r, "minAttributeID", EveStaticTable.DogmaAttributes),
                    Optional(r, "maxAttributeID", EveStaticTable.DogmaAttributes));
                if (project) Attributes.Add(attribute);
                break;
            case EveStaticTable.TypeDogma:
                Ref(r, EveStaticTable.Types, record.Id, "_key");
                var attributes = new List<EveTypeAttribute>();
                var effects = new List<EveTypeEffect>();
                var seenAttributes = new HashSet<int>();
                var seenEffects = new HashSet<int>();
                foreach (var a in r.Array("dogmaAttributes"))
                {
                    var id = Id(a, "attributeID", EveStaticTable.DogmaAttributes);
                    if (!seenAttributes.Add(id))
                        a.Fail(EveStaticDataFailure.DuplicateAssignment, "attributeID",
                            "Repeated attribute assignment.");
                    attributes.Add(new(id, a.Number("value")));
                }
                foreach (var e in r.Array("dogmaEffects"))
                {
                    var id = Id(e, "effectID", EveStaticTable.DogmaEffects);
                    if (!seenEffects.Add(id))
                        e.Fail(EveStaticDataFailure.DuplicateAssignment, "effectID", "Repeated effect assignment.");
                    effects.Add(new(id, e.Boolean("isDefault")));
                }
                var dogma = new EveTypeDogmaMetadata(record, attributes.AsReadOnly(), effects.AsReadOnly());
                if (project) TypeDogma.Add(dogma);
                break;
            case EveStaticTable.DogmaEffects:
                var name = r.Text("name");
                var effectCategory = r.Integer("effectCategoryID");
                var discharge = Optional(r, "dischargeAttributeID", EveStaticTable.DogmaAttributes);
                var duration = Optional(r, "durationAttributeID", EveStaticTable.DogmaAttributes);
                var range = Optional(r, "rangeAttributeID", EveStaticTable.DogmaAttributes);
                var falloff = Optional(r, "falloffAttributeID", EveStaticTable.DogmaAttributes);
                var tracking = Optional(r, "trackingSpeedAttributeID", EveStaticTable.DogmaAttributes);
                var modifiers = new List<EveModifierMetadata>();
                foreach (var m in r.Array("modifierInfo"))
                    modifiers.Add(new(m.Value, m.Text("func"), m.Text("domain"),
                        m.Has("operation") ? m.Integer("operation", true) : null,
                        Optional(m, "modifiedAttributeID", EveStaticTable.DogmaAttributes),
                        Optional(m, "modifyingAttributeID", EveStaticTable.DogmaAttributes),
                        Optional(m, "skillTypeID", EveStaticTable.Types), Optional(m, "groupID", EveStaticTable.Groups),
                        Optional(m, "effectID", EveStaticTable.DogmaEffects)));
                var effect = new EveEffectMetadata(record, name, effectCategory, discharge, duration, range, falloff,
                    tracking, modifiers.AsReadOnly());
                if (project) Effects.Add(effect);
                break;
            case EveStaticTable.TypeBonus:
            case EveStaticTable.FighterAbilitiesByType:
            case EveStaticTable.DynamicItemAttributes:
                Ref(r, EveStaticTable.Types, record.Id, "_key");
                break;
        }
    }
}
