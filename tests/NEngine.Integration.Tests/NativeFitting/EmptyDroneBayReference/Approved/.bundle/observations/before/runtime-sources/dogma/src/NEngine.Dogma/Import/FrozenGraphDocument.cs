namespace NEngine.Dogma.Import;

// Cold wire DTOs mirror the frozen graph. Metadata remains in the source JSON, outside the numeric program.
internal sealed record FrozenGraphDocument
{
    public Dictionary<int, FrozenDefinition?>? Definitions { get; init; } = [];
    public List<FrozenItem?>? Items { get; init; } = [];
    public List<FrozenModifier?>? Modifiers { get; init; } = [];
}

internal sealed record FrozenDefinition
{
    public int Id { get; init; }
    public string? Name { get; init; }
    public int? UnitId { get; init; }
    public double? DefaultValue { get; init; }
    public bool Stackable { get; init; }
    public int? MinAttributeId { get; init; }
    public int? MaxAttributeId { get; init; }
}

internal sealed record FrozenValue(double Value, string? Origin);

internal sealed record FrozenItem
{
    public required string Id { get; init; }
    public int TypeId { get; init; }
    public int GroupId { get; init; }
    public int CategoryId { get; init; }
    public required string OwnerId { get; init; }
    public required string ShipId { get; init; }
    public string? LocationId { get; init; }
    public string? OtherId { get; init; }
    public bool Online { get; init; } = true;
    public bool Overheated { get; init; }
    public Dictionary<int, int>? RequiredSkills { get; init; } = [];
    public Dictionary<int, FrozenValue?>? Attributes { get; init; } = [];
}

internal sealed record FrozenModifier
{
    public string? Id { get; init; }
    public string? SourceId { get; init; }
    public int SourceAttribute { get; init; }
    public string? TargetId { get; init; }
    public int TargetAttribute { get; init; }
    public int Operation { get; init; }
    public bool PenaltyEligible { get; init; }
    public int EffectId { get; init; }
    public string? PenaltyGroup { get; init; } = "default";
    public FrozenFormula? Formula { get; init; }
}

internal sealed record FrozenFormula
{
    public required string Operation { get; init; }
    public double? Constant { get; init; }
    public string? ItemId { get; init; }
    public int? AttributeId { get; init; }
    public bool RequirePositive { get; init; }
    public List<FrozenFormula?>? Arguments { get; init; } = [];
}
