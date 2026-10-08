using System;
using System.Collections.Generic;
using NEngine.Kernel.Runtime;

namespace NEngine.Kernel.Admission;

public sealed record EventBatchResult(AdmittedEventBatch? Value, AdmissionError Error, string Location);

/// <summary>Envelope validation only; product latency, control permissions and game rules remain separate.</summary>
public static class FutureInputAdmission
{
    public static EventBatchResult Compile(AdmittedSimulation definition, long nowUs, IReadOnlyList<EventSeed> events)
    {
        if (events.Count == 0 || events.Count > definition.MaxEvents)
            return new(null, AdmissionError.Capacity, "events");
        var copy = new EventSeed[events.Count];
        for (var i = 0; i < events.Count; i++)
        {
            var item = events[i];
            var location = $"events[{i}]";
            if (item.TimeUs <= nowUs || item.Phase.Value < 0 || item.Phase.Value >= definition.PhaseCount)
                return new(null, AdmissionError.EventTime, location);
            if (item.Module.Value < 0 || item.Module.Value >= definition.Modules.Length
                || (item.Entity != EntityId.None && (item.Entity.Index < 0
                    || item.Entity.Index >= definition.EntityCapacity || item.Entity.Generation < 0)))
                return new(null, AdmissionError.EventTarget, location);
            if (!double.IsFinite(item.Value)) return new(null, AdmissionError.EventValue, location);
            copy[i] = item;
        }
        return new(new AdmittedEventBatch(definition, nowUs, copy), AdmissionError.None, "");
    }
}
