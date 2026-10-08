using System;
using System.Collections.Generic;
using NEngine.Kernel.Runtime;

namespace NEngine.Kernel.Admission;

public sealed record SimulationInput(
    int EntityCapacity, int InitialEntities, int PhaseCount, int MaxEvents, int BoundaryBudget,
    IReadOnlyList<IModuleFactory> Modules, IReadOnlyList<EventSeed> Seeds,
    IReadOnlyList<PhasePolicy>? Phases = null, int MaxBufferedEvents = 4096);

public enum AdmissionError : byte { None, Capacity, ModuleIdentity, EventTime, EventTarget, EventValue, PhasePolicy }

public sealed record AdmissionResult(AdmittedSimulation? Value, AdmissionError Error, string Location)
{
    public bool Accepted => Error == AdmissionError.None;
}

/// <summary>The external input boundary. Hot paths consume the admitted result without repeating these
/// checks.</summary>
public static class SimulationAdmission
{
    public static AdmissionResult Compile(SimulationInput input)
    {
        if (input.EntityCapacity <= 0 || input.InitialEntities < 0 || input.InitialEntities > input.EntityCapacity
            || input.PhaseCount <= 0 || input.MaxEvents < input.Seeds.Count || input.MaxEvents <= 0
            || input.BoundaryBudget <= 0 || input.MaxBufferedEvents <= 0)
            return new(null, AdmissionError.Capacity, "limits");
        var modules = new IModuleFactory[input.Modules.Count];
        for (var i = 0; i < modules.Length; i++) modules[i] = input.Modules[i];
        Array.Sort(modules, (a, b) => a.Id.Value.CompareTo(b.Id.Value));
        for (var i = 0; i < modules.Length; i++)
            if (modules[i].Id.Value != i) return new(null, AdmissionError.ModuleIdentity, $"modules[{i}]");
        var seeds = new EventSeed[input.Seeds.Count];
        var phases = new PhasePolicy[input.PhaseCount];
        if (input.Phases is not null)
        {
            if (input.Phases.Count != phases.Length) return new(null, AdmissionError.PhasePolicy, "phases");
            for (var i = 0; i < phases.Length; i++)
            {
                phases[i] = input.Phases[i];
                if (!Enum.IsDefined(phases[i].Commit) || !Enum.IsDefined(phases[i].Commands))
                    return new(null, AdmissionError.PhasePolicy, $"phases[{i}]");
            }
        }
        for (var i = 0; i < seeds.Length; i++)
        {
            var seed = input.Seeds[i];
            var path = $"seeds[{i}]";
            if (seed.TimeUs < 0 || seed.Phase.Value < 0 || seed.Phase.Value >= input.PhaseCount)
                return new(null, AdmissionError.EventTime, path);
            if (seed.Module.Value < 0 || seed.Module.Value >= modules.Length
                || (seed.Entity != EntityId.None && (seed.Entity.Index < 0
                    || seed.Entity.Index >= input.InitialEntities || seed.Entity.Generation != 0)))
                return new(null, AdmissionError.EventTarget, path);
            if (!double.IsFinite(seed.Value)) return new(null, AdmissionError.EventValue, path);
            seeds[i] = seed;
        }
        return new(new AdmittedSimulation(input.EntityCapacity, input.InitialEntities, input.PhaseCount,
            input.MaxEvents, input.BoundaryBudget, modules, seeds, phases, input.MaxBufferedEvents),
            AdmissionError.None, "");
    }
}
