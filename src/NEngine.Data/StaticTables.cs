namespace NEngine.Data;

/// <summary>The raw tables, in file order. Produced by the importer, consumed by <see cref="StaticData"/>.</summary>
internal sealed class StaticTables
{
    public int Build;
    public string SourceSha256 = "";
    public TypeRow[] Types = [];
    public TypeAttribute[] TypeAttributes = [];
    public TypeEffect[] TypeEffects = [];
    public SkillRequirement[] Skills = [];
    public GroupRow[] Groups = [];
    public AttributeDef[] Attributes = [];
    public EffectDef[] Effects = [];
    public Modifier[] Modifiers = [];
    public MutaplasmidRow[] Mutaplasmids = [];
    public MutaRange[] MutaRanges = [];
    public MutaMapping[] MutaMappings = [];
    public MutaPreferenceRow[] MutaPreferences = [];
    public LocalizedNameRow[] LocalizedNames = [];
    public MarketGroupRow[] MarketGroups = [];
    public TypeMarketRow[] TypeMarkets = [];
    public TypeDescriptionRow[] TypeDescriptions = [];
    public DescriptionTranslationRow[] DescriptionTranslations = [];
    public byte[] DescriptionBytes = [];
    public TypeTraitsRow[] TypeTraits = [];
    public TypeVariationRow[] TypeVariations = [];
    public BoosterEffectDeclaration[] BoosterEffects = [];
    public TraitSkillRow[] TraitSkills = [];
    public TraitBonusRow[] TraitBonuses = [];
    public TraitTranslationRow[] TraitTranslations = [];
    public byte[] TraitBytes = [];
    /// <summary>UTF-8 names and localized display text referenced by table rows.</summary>
    public byte[] Names = [];
}
