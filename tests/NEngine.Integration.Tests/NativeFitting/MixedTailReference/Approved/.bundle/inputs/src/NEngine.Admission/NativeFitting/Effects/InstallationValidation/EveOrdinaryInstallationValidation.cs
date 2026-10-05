using NEngine.Admission.EveStaticData;

namespace NEngine.Admission.NativeFitting;

public enum EveInstallationSlot { High, Mid, Low, Rig }
public enum EveInstallationDiagnosticKind { SlotUnsupported, SlotOccupied, RigOffline, DataMissing }

public sealed record EveInstallationIssueDetails(string FieldPath, int TypeId, string InstanceId,
    string ResourceId)
{
    public double? Used => null;
    public double? Limit => null;
    public int? SkillTypeId => null;
    public IReadOnlyList<string>? Dependencies => null;
}

public sealed record EveInstallationModule(EveFitInstance Module, EveFitDeclaredState DeclaredState,
    int ModuleIndex, int InstanceIndex, string InstanceId, EveTypeDogmaMetadata? TypeDogma)
{
    public EveStaticRecord? TypeSource => Module.TypeSource;
    public EveStaticRecord? DogmaSource => TypeDogma?.Record;
}

public sealed record EveInstallationSlotDescription(EveInstallationModule Origin, EveInstallationSlot Slot,
    int SlotIndex, int CapacityAttributeId, EveTypeEffect MarkerReference, EveEffectMetadata MarkerSource);

public sealed record EveInstallationDiagnostic(EveInstallationDiagnosticKind Kind, string Code, string Message,
    string InstanceId, EveInstallationIssueDetails? Details, EveInstallationModule Origin);

// Descriptions are inspection data, including on failure; this result is never an executable plan.
public sealed class EveInstallationValidationResult
{
    internal EveInstallationValidationResult(EveFitInstancePlan instances,
        List<EveInstallationSlotDescription> slots, List<EveInstallationDiagnostic> diagnostics)
    { Instances = instances; Slots = slots.AsReadOnly(); Diagnostics = diagnostics.AsReadOnly(); }

    public EveFitInstancePlan Instances { get; }
    public IReadOnlyList<EveInstallationSlotDescription> Slots { get; }
    public IReadOnlyList<EveInstallationDiagnostic> Diagnostics { get; }
    public bool Succeeded => Diagnostics.Count == 0;
}

public static class EveOrdinaryInstallationValidation
{
    public static EveInstallationValidationResult Validate(EveFitInstancePlan instances)
    {
        var dogma = instances.Data.TypeDogma.ToDictionary(d => d.Record.Id);
        var effects = instances.Data.Effects.ToDictionary(e => e.Record.Id);
        var states = instances.DeclaredStates.ToDictionary(s => s.InstanceId, StringComparer.Ordinal);
        var occupied = new HashSet<(EveInstallationSlot, int)>();
        var slots = new List<EveInstallationSlotDescription>();
        var diagnostics = new List<EveInstallationDiagnostic>();
        var moduleIndex = -1;
        for (var index = 0; index < instances.Instances.Count; index++)
        {
            var module = instances.Instances[index];
            if (!module.Id.StartsWith("module.", StringComparison.Ordinal)) continue;
            moduleIndex++;
            var state = states[module.Id];
            dogma.TryGetValue(module.TypeId, out var metadata);
            var origin = new EveInstallationModule(module, state, moduleIndex, index,
                module.Id["module.".Length..], metadata);
            if (metadata is null)
            {
                Add(EveInstallationDiagnosticKind.DataMissing, "SDE_RECORD_MISSING", $"typeDogma:{module.TypeId}");
                continue;
            }
            EveTypeEffect? marker = null;
            var count = 0;
            foreach (var reference in metadata.Effects)
                if (reference.EffectId is 12 or 13 or 11 or 2663) { count++; marker = reference; }
            if (count != 1)
            {
                Add(EveInstallationDiagnosticKind.SlotUnsupported, "SLOT_UNSUPPORTED",
                    "Module needs exactly one supported slot marker.");
                continue;
            }
            var (slot, name, capacity) = marker!.EffectId switch
            {
                12 => (EveInstallationSlot.High, "high", 14),
                13 => (EveInstallationSlot.Mid, "mid", 13),
                11 => (EveInstallationSlot.Low, "low", 12),
                _ => (EveInstallationSlot.Rig, "rig", 1137),
            };
            // Module admission always supplies the original index (omitted input defaults to zero).
            var slotIndex = state.SlotIndex!.Value;
            slots.Add(new(origin, slot, slotIndex, capacity, marker, effects[marker.EffectId]));
            if (!occupied.Add((slot, slotIndex)))
                Add(EveInstallationDiagnosticKind.SlotOccupied, "SLOT_OCCUPIED", name,
                    new($"/items/{moduleIndex}/slotIndex", module.TypeId, origin.InstanceId, name));
            if (slot == EveInstallationSlot.Rig && !module.Online)
                Add(EveInstallationDiagnosticKind.RigOffline, "RIG_OFFLINE", "Rigs cannot be offlined.");

            void Add(EveInstallationDiagnosticKind kind, string code, string message,
                EveInstallationIssueDetails? details = null)
                => diagnostics.Add(new(kind, code, message, origin.InstanceId, details, origin));
        }
        return new(instances, slots, diagnostics);
    }
}
