using System.Text.Json;

namespace NEngine.Admission.EveStaticData;

public enum EveStaticTable
{
    Types, TypeDogma, DogmaAttributes, DogmaEffects, DogmaUnits, Groups, Categories,
    TypeBonus, MetaGroups, FighterAbilities, FighterAbilitiesByType, DynamicItemAttributes,
}

public enum EveStaticMetadataStatus { ReferencesAdmitted, RawOnly }
public enum EveEffectStatus { Unverified }
public enum EveStaticDataFailure
{
    Identity, FileSet, FileIntegrity, Provenance, Json, DuplicateField, NonFinite,
    Schema, RecordConflict, MissingReference, DuplicateAssignment,
}
public enum EveAttributeValueStatus { Available, TypeMissing, AttributeMissing, ValueMissing }
public enum EveAttributeValueOrigin { None, Explicit, DeclaredDefault }

public sealed record EveStaticDataBinding(
    string Format, string SourceCommit, int BuildNumber, string OfficialArchiveSha256, string ManifestSha256);
public sealed record EveStaticDataFile(string Path, ReadOnlyMemory<byte> Bytes);
public sealed record EveStaticFileIdentity(string Path, int Bytes, string Sha256, string GitBlob);
public sealed record EveStaticRecordSource(EveStaticFileIdentity File, int Line, string RawLine, JsonElement Raw);
public sealed record EveStaticDataError(
    EveStaticDataFailure Category, string Path, int Line, string Field, int? Id,
    string Detail, EveStaticRecordSource? OtherSource = null);
public sealed record EveStaticDataResult(AdmittedEveStaticData? Data, EveStaticDataError? Error)
{
    public bool Succeeded => Data is not null;
}

public sealed class EveStaticRecord
{
    internal EveStaticRecord(EveStaticTable table, int id, IReadOnlyList<EveStaticRecordSource> sources)
    { Table = table; Id = id; Sources = sources; }
    public EveStaticTable Table { get; }
    public int Id { get; }
    public JsonElement Raw => Sources[0].Raw;
    public IReadOnlyList<EveStaticRecordSource> Sources { get; }
    public EveStaticMetadataStatus Status => Table <= EveStaticTable.Categories
        ? EveStaticMetadataStatus.ReferencesAdmitted : EveStaticMetadataStatus.RawOnly;
}

public sealed record EveTypeMetadata(EveStaticRecord Record, JsonElement Name, int GroupId, bool Published,
    double? Mass, double? Volume, double? Capacity);
public sealed record EveGroupMetadata(EveStaticRecord Record, JsonElement Name, int CategoryId, bool Published);
public sealed record EveCategoryMetadata(EveStaticRecord Record, JsonElement Name, bool Published);
public sealed record EveUnitMetadata(EveStaticRecord Record, string Name);
public sealed record EveAttributeMetadata(EveStaticRecord Record, string Name, int? UnitId, double? DefaultValue,
    bool Stackable, int? MinAttributeId, int? MaxAttributeId);
public sealed record EveTypeAttribute(int AttributeId, double Value);
public sealed record EveTypeEffect(int EffectId, bool IsDefault);
public sealed record EveTypeDogmaMetadata(EveStaticRecord Record,
    IReadOnlyList<EveTypeAttribute> Attributes, IReadOnlyList<EveTypeEffect> Effects);
public sealed record EveModifierMetadata(JsonElement Raw, string Function, string Domain, int? Operation,
    int? ModifiedAttributeId, int? ModifyingAttributeId, int? SkillTypeId, int? GroupId, int? EffectId);
public sealed record EveEffectMetadata(EveStaticRecord Record, string Name, int CategoryId,
    int? DischargeAttributeId, int? DurationAttributeId, int? RangeAttributeId, int? FalloffAttributeId,
    int? TrackingSpeedAttributeId, IReadOnlyList<EveModifierMetadata> Modifiers)
{
    public EveEffectStatus Status => EveEffectStatus.Unverified;
}
public sealed record EveAttributeValue(EveAttributeValueStatus Status, double? Value, int? UnitId,
    EveAttributeValueOrigin Origin, EveStaticRecord? Source);

public sealed class AdmittedEveStaticData
{
    private readonly Dictionary<(EveStaticTable, int), EveStaticRecord> index;
    private readonly Dictionary<int, EveAttributeMetadata> attributeIndex;
    private readonly Dictionary<int, EveTypeDogmaMetadata> dogmaIndex;

    internal AdmittedEveStaticData(EveStaticDataBinding binding, string subsetSha256, string sourceManifestSha256,
        IReadOnlyList<EveStaticFileIdentity> files, IReadOnlyList<EveStaticRecord> records, int duplicates,
        EveCoreMetadata core)
    {
        Binding = binding; SubsetSha256 = subsetSha256; SourceManifestSha256 = sourceManifestSha256;
        Files = files; Records = records; DuplicateRecords = duplicates;
        Types = core.Types.AsReadOnly(); Groups = core.Groups.AsReadOnly(); Categories = core.Categories.AsReadOnly();
        Units = core.Units.AsReadOnly(); Attributes = core.Attributes.AsReadOnly();
        TypeDogma = core.TypeDogma.AsReadOnly(); Effects = core.Effects.AsReadOnly();
        index = records.ToDictionary(r => (r.Table, r.Id));
        attributeIndex = Attributes.ToDictionary(r => r.Record.Id);
        dogmaIndex = TypeDogma.ToDictionary(r => r.Record.Id);
    }

    public EveStaticDataBinding Binding { get; }
    public string SubsetSha256 { get; }
    public string SourceManifestSha256 { get; }
    public int DuplicateRecords { get; }
    public IReadOnlyList<EveStaticFileIdentity> Files { get; }
    public IReadOnlyList<EveStaticRecord> Records { get; }
    public IReadOnlyList<EveTypeMetadata> Types { get; }
    public IReadOnlyList<EveGroupMetadata> Groups { get; }
    public IReadOnlyList<EveCategoryMetadata> Categories { get; }
    public IReadOnlyList<EveUnitMetadata> Units { get; }
    public IReadOnlyList<EveAttributeMetadata> Attributes { get; }
    public IReadOnlyList<EveTypeDogmaMetadata> TypeDogma { get; }
    public IReadOnlyList<EveEffectMetadata> Effects { get; }
    public bool TryGetRecord(EveStaticTable table, int id, out EveStaticRecord? record)
        => index.TryGetValue((table, id), out record);
    public IEnumerable<EveStaticRecord> Enumerate(EveStaticTable table) => Records.Where(r => r.Table == table);

    public EveAttributeValue Attribute(int typeId, int attributeId, bool allowDeclaredDefault = false)
    {
        if (!index.ContainsKey((EveStaticTable.Types, typeId)))
            return new(EveAttributeValueStatus.TypeMissing, null, null, EveAttributeValueOrigin.None, null);
        if (!attributeIndex.TryGetValue(attributeId, out var definition))
            return new(EveAttributeValueStatus.AttributeMissing, null, null, EveAttributeValueOrigin.None, null);
        if (dogmaIndex.TryGetValue(typeId, out var dogma))
            foreach (var value in dogma.Attributes)
                if (value.AttributeId == attributeId)
                    return new(EveAttributeValueStatus.Available, value.Value, definition.UnitId,
                        EveAttributeValueOrigin.Explicit, dogma.Record);
        if (allowDeclaredDefault && definition.DefaultValue is { } fallback)
            return new(EveAttributeValueStatus.Available, fallback, definition.UnitId,
                EveAttributeValueOrigin.DeclaredDefault, definition.Record);
        return new(EveAttributeValueStatus.ValueMissing, null, definition.UnitId, EveAttributeValueOrigin.None, null);
    }
}
