using NEngine.Host.Fitting;
using NEngine.Dogma.Fit;
using NEngine.Rules.Eve.Combat;
using NEngine.Rules.Eve.Combat.Space;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NEngine.Host.CombatReplay;

public sealed record ScenarioInput(ulong Seed, int DurationSeconds, IReadOnlyList<ScenarioTeam> Teams,
    IReadOnlyList<ScenarioShip> Ships, IReadOnlyList<ScenarioCommand>? Commands = null,
    string? RuleSetId = null, bool AllowOfflineUnsupported = false,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? Scripts = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Setup = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<ScenarioGrid>? Grids = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<ScenarioStation>? Stations = null);
/// <summary>Scenario-authored topology, not a universal EVE grid size. Bounds are half-open, in metres.</summary>
public sealed record ScenarioGrid(string Id, Vec3 Min, Vec3 Max);
public sealed record ScenarioTeam(string Id, string Name, string Color);
public sealed record ScenarioShip(string Id, string Team, string Name, FitEvalRequest Fit);
public sealed record ScenarioStation(string Id, long ServiceDurationUs, int ChargeTypeId = 0,
    long InitialQuantity = 0);
public sealed record InitialFractions(double Shield = 1, double Armor = 1, double Hull = 1, double Capacitor = 1);
public sealed record InitialModule(string Path, ModuleState State, string? TargetId = null);
public sealed record InitialDrone(string Path, int State, string? TargetId = null);
public sealed record InitialShipState(string Id, Vec3 Position, Vec3 Velocity, InitialFractions Fractions,
    IReadOnlyDictionary<string, ScenarioSupply> Supplies, IReadOnlyList<string> Locks,
    IReadOnlyList<InitialModule> Modules, IReadOnlyList<InitialDrone> Drones);
public sealed record ReplayInitialState(IReadOnlyList<InitialShipState> Ships);
public sealed record SetupLocation(string File, int Line, int Column);
public sealed record ScenarioSupply(int Loaded, int Reserve);
public sealed record ReplayCommand(string Ship, string Action, string? Module = null, string? Target = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? TimeUs = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Range = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Quantity = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Enabled = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? ChargeTypeId = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull), JsonConverter(typeof(DisplacementRequestJson))]
    public DisplacementRequest? Displacement { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RadialPulseRequest? RadialPulse { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DelayedRadialPulseRequest? RadialPulseAfter { get; init; }
}

// The engine request keeps its typed API and the Host controls the replay wire shape.
internal sealed class DisplacementRequestJson : JsonConverter<DisplacementRequest>
{
    private readonly record struct Payload(Vec3 Offset, long DelayUs,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool ReportCompletion = false);

    public override DisplacementRequest Read(ref Utf8JsonReader reader, Type typeToConvert,
        JsonSerializerOptions options)
    {
        var payload = JsonSerializer.Deserialize<Payload>(ref reader, options);
        return new(payload.Offset, payload.DelayUs) { ReportCompletion = payload.ReportCompletion };
    }

    public override void Write(Utf8JsonWriter writer, DisplacementRequest value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, new Payload(value.Offset, value.DelayUs, value.ReportCompletion), options);
}

public sealed record ScenarioCommand(int Tick, string Owner, ReplayCommand Command);
public sealed record MissingField(string Field, string Scope, string Reason);
public sealed record MechanismDiagnostic(string Path, int TypeId, int EffectId, string Reason);
public sealed record ReplayModuleInfo(string Path, int TypeId, string Rack);
public sealed record EntityInfo(string Id, string Kind, string Team, string? OwnerId, string? ParentId,
    int TypeId, int GroupId, string Name, double? Radius, IReadOnlyDictionary<string, double?> Base,
    IReadOnlyList<ReplayModuleInfo> Modules);
public sealed record ReplayManifest(string SchemaVersion, string EngineVersion, int DataBuild, string RuleSetId,
    ulong Seed, long TickUs, IReadOnlyList<ScenarioTeam> Teams, IReadOnlyList<EntityInfo> Entities,
    IReadOnlyList<MissingField> MissingFields, IReadOnlyList<MechanismDiagnostic> Degraded,
    string? SetupSourceHash = null);
public sealed record ReplayNav(string Mode, string? TargetId, double? Distance, double? SpeedFraction);
public sealed record ReplayLock(string TargetId, string State, long? StartUs = null, long? CompleteUs = null);
public sealed record ReplayReload(long StartUs, long EndUs, int ChargeTypeId);
public sealed record ReplayModule(string Path, string State, string? TargetId, long? CycleStartUs, long? CycleUs,
    int? ChargeTypeId, int? Charges, ReplayReload? Reload, double? Heat, double? Damaged, string? Blocked,
    bool DesiredActive = false, bool AutoRepeat = true, bool Cycling = false, bool Deactivating = false,
    bool? Overload = null, bool? OverloadApplied = null, bool? BurnedOut = null,
    double? Hitpoints = null, double? Capacity = null, bool CanOverload = false);
public sealed record ReplayHeat(double? High, double? Mid, double? Low);
public sealed record ReplayEntity(string Id, IReadOnlyList<double> Pos, IReadOnlyList<double> Vel,
    IReadOnlyList<double> Heading, IReadOnlyList<double>? Hp,
    double? Cap, string State, ReplayNav? Nav, IReadOnlyList<ReplayLock> Locks, IReadOnlyList<ReplayModule> Modules,
    ReplayHeat Heat, IReadOnlyDictionary<string, double?> Cur,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<ReplayDroneGroup>? DroneGroups = null);
public sealed record ReplayDroneMember(string Id, string Status, string? TargetId);
public sealed record ReplayDroneGroup(string Path, string Status, string? Order, string? TargetId,
    IReadOnlyList<ReplayDroneMember> Members, int OccupiedActive, double OccupiedBandwidth,
    int ActiveLimit, double BandwidthLimit);
public sealed record ActiveEffect(string EffectId, string Channel, string SourceId, string Module, string TargetId,
    long StartUs, long CycleStartUs, long CycleUs, long? EndUs, IReadOnlyDictionary<string, double> Magnitude);
public sealed record ReplayEvent(long Seq, long TimeUs, string Kind, string? SourceId, string? TargetId,
    string? Module)
{
    [JsonExtensionData]
    public IDictionary<string, object?> Details { get; init; } = new Dictionary<string, object?>();
}
public sealed record ReplayFrame(int Tick, long TimeUs, string Hash, IReadOnlyList<ReplayEntity> Entities,
    IReadOnlyList<ActiveEffect> ActiveEffects, IReadOnlyList<ReplayEvent> Events,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<ReplayStation>? Stations = null);
public sealed record ReplayStation(string Id, IReadOnlyDictionary<string, string> Ships);
public sealed record RecordedCommand(long CommandSeq, string Owner, string Source, int Order, ReplayCommand Command);
public sealed record ScriptReplacement(string Owner, string BundleHash);
public sealed record TickRecord(int Tick, IReadOnlyList<RecordedCommand> Commands,
    IReadOnlyList<object> Scripts, IReadOnlyList<ScriptReplacement> ScriptReplaced);
public sealed record FrameRange(IReadOnlyList<ReplayFrame> Frames, IReadOnlyList<TickRecord?> Records);
public sealed record StepResult(string OpId, long Revision, int Tick, bool Completed,
    IReadOnlyList<ReplayFrame> Frames, IReadOnlyList<TickRecord> Records, long RecordBytes,
    long RecordBudgetBytes, string? StopReason);
public sealed record ApplyResult(string OpId, long Revision, bool Accepted, int EffectiveTick,
    IReadOnlyList<MechanismDiagnostic> Diagnostics);

/// <summary>Host failure, independent of the R1b transport error mapping.</summary>
public sealed class ScenarioFault : Exception
{
    public ScenarioFault(string code, string path, object? details = null) : this(code, path, details, null) { }

    // Keep the public fault fields stable while retaining the cause in ordinary exception/test diagnostics.
    internal ScenarioFault(string code, string path, object? details, Exception? cause)
        : base(code + ": " + path, cause)
    {
        Code = code;
        Path = path;
        Details = details;
    }

    public string Code { get; }
    public string Path { get; }
    public object? Details { get; }
    public SetupLocation? SetupLocation { get; internal set; }
}
