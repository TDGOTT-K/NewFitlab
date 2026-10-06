namespace NEngine.Core.Fitting;

public sealed record MutationRange(double Minimum, double Maximum);

public sealed record FittingType
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Kind { get; init; }
    public string? SlotKind { get; init; }
    public List<string> Tags { get; init; } = [];
    public Dictionary<string, int> Slots { get; init; } = [];
    public Dictionary<string, int> QuantityLimits { get; init; } = [];
    public Dictionary<string, AttributeDefinition> Attributes { get; init; } = [];
    public List<AttributeModifier> Modifiers { get; init; } = [];
    public Dictionary<string, MutationRange> MutableAttributes { get; init; } = [];
    public List<AbilityDefinition> Abilities { get; init; } = [];
    public List<EffectChannel> EffectImmunities { get; init; } = [];
    public Dictionary<EffectChannel, string> EffectResistanceRefs { get; init; } = [];
    public List<ModeDefinition> Modes { get; init; } = [];
    public string? InitialModeId { get; init; }
    public string? ModeSwitchCooldownRef { get; init; }
}

public sealed record FittingSkill
{
    public required string Id { get; init; }
    public List<AttributeModifier> Modifiers { get; init; } = [];
}

public sealed record FittingCatalog
{
    public int SchemaVersion { get; init; } = 1;
    public required string Id { get; init; }
    public required string Version { get; init; }
    public string Verification { get; init; } = "synthetic";
    public List<FittingType> Types { get; init; } = [];
    public List<FittingSkill> Skills { get; init; } = [];
}

public sealed record FittedInstance
{
    public required string Id { get; init; }
    public required string TypeId { get; init; }
    public required string SlotKind { get; init; }
    public int SlotIndex { get; init; }
    public bool Online { get; init; } = true;
    public Dictionary<string, double> Mutations { get; init; } = [];
}

public sealed record FitBlueprint
{
    public int SchemaVersion { get; init; } = 1;
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string ShipTypeId { get; init; }
    public string? ModeId { get; init; }
    public List<string> Tags { get; init; } = [];
    public Dictionary<string, int> Skills { get; init; } = [];
    public List<FittedInstance> Items { get; init; } = [];
}

public sealed record FitIssue(string Code, string Message, string? InstanceId = null)
{
    public DiagnosticContext? Details { get; init; }
}
public sealed record ResourceUsage(string Id, string Unit, double Used, double Capacity)
{
    public double Remaining => Capacity - Used;
    public bool WithinCapacity => Used <= Capacity;
}
public sealed record FittingAnalysis
{
    public required string BlueprintHash { get; init; }
    public required string CatalogHash { get; init; }
    public required string Verification { get; init; }
    public List<FitIssue> Errors { get; init; } = [];
    public List<FitIssue> Warnings { get; init; } = [];
    public List<ResourceUsage> Resources { get; init; } = [];
    public Dictionary<string, AttributeTrace> Attributes { get; init; } = [];
    public string? ModeId { get; init; }
    public CapabilitySnapshot? CombatCapabilities { get; init; }
    public Dictionary<string, WeaponMetrics> Weapons { get; init; } = [];
    public bool InstallationValid => Errors.Count == 0;
    public bool ResourcesValid => InstallationValid && Resources.All(r => r.WithinCapacity);
}
public sealed record ResourceDelta(string Id, string Unit, double UsedBefore, double UsedAfter,
    double CapacityBefore, double CapacityAfter);

public sealed record EditCommand
{
    public required string Kind { get; init; }
    public FittedInstance? Item { get; init; }
    public string? InstanceId { get; init; }
    public string? ShipTypeId { get; init; }
    public string? ModeId { get; init; }
    public string? Name { get; init; }
    public List<string>? Tags { get; init; }
    public bool? Online { get; init; }
    public Dictionary<string, double>? Mutations { get; init; }
    public Dictionary<string, int>? Skills { get; init; }
}
public sealed record EditReceipt(string OperationHash, long AppliedRevision, string AppliedBlueprintHash);
public sealed record EditSession : IRevisionState<FitBlueprint>
{
    public int SchemaVersion { get; init; } = 1;
    public required FittingCatalog Catalog { get; init; }
    public required string CatalogHash { get; init; }
    public required FitBlueprint Initial { get; init; }
    public required FitBlueprint Working { get; set; }
    public FitBlueprint? Saved { get; set; }
    public long Revision { get; set; }
    public string Status { get; set; } = "open";
    public List<FitBlueprint> Undo { get; init; } = [];
    public List<FitBlueprint> Redo { get; init; } = [];
    public Dictionary<string, EditReceipt> Receipts { get; init; } = [];
    public bool Dirty => Status == "open" && (Saved is null || Wire.Hash(Working) != Wire.Hash(Saved));
}
public sealed record EditPreview(long BaseRevision, string CandidateHash, FitBlueprint Candidate,
    FittingAnalysis Analysis, IReadOnlyList<ResourceDelta> ResourceDeltas);
public sealed record EditResult(long Revision, long AppliedRevision, string AppliedBlueprintHash,
    bool Replayed, bool Dirty, string Status, FitBlueprint Working, FittingAnalysis Analysis);
public sealed record SessionTransition(EditSession Session, EditResult Result);

public sealed record FittingParticipant(string Id, string Team, Vec3 Position, Vec3 Velocity,
    FittingCatalog Catalog, FitBlueprint Blueprint);
