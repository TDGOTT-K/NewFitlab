using System;
using System.Collections.Generic;
using System.Linq;
using NEngine.Kernel.Runtime;

namespace NEngine.Kernel.Admission;

public sealed record PhaseSpec(string Name, PhasePolicy Policy, IReadOnlyList<string> After, int Priority = 0);
public enum PhasePlanError : byte { None, DuplicateName, InvalidPolicy, MissingDependency, Cycle, Empty }
public sealed record PhasePlanResult(CompiledPhasePlan? Value, PhasePlanError Error, string Location);

public sealed class CompiledPhasePlan
{
    private readonly Dictionary<string, PhaseId> ids;
    internal CompiledPhasePlan(PhaseSpec[] ordered)
    {
        ids = new(StringComparer.Ordinal);
        var names = new string[ordered.Length];
        var policies = new PhasePolicy[ordered.Length];
        for (var i = 0; i < ordered.Length; i++)
        {
            ids.Add(ordered[i].Name, new(i));
            names[i] = ordered[i].Name;
            policies[i] = ordered[i].Policy;
        }
        Names = Array.AsReadOnly(names);
        Policies = Array.AsReadOnly(policies);
    }

    public IReadOnlyList<string> Names { get; }
    public IReadOnlyList<PhasePolicy> Policies { get; }
    public bool TryResolve(string name, out PhaseId phase) => ids.TryGetValue(name, out phase);
}

/// <summary>Cold registration: dependencies precede priority/name; caller enumeration is irrelevant.</summary>
public static class PhasePlanCompiler
{
    public static PhasePlanResult Compile(IReadOnlyList<PhaseSpec> phases)
    {
        if (phases.Count == 0) return new(null, PhasePlanError.Empty, "phases");
        var definitions = new Dictionary<string, PhaseSpec>(StringComparer.Ordinal);
        foreach (var phase in phases)
        {
            if (string.IsNullOrWhiteSpace(phase.Name) || !definitions.TryAdd(phase.Name, phase))
                return new(null, PhasePlanError.DuplicateName, phase.Name);
            if (!Enum.IsDefined(phase.Policy.Commit) || !Enum.IsDefined(phase.Policy.Commands))
                return new(null, PhasePlanError.InvalidPolicy, phase.Name);
        }
        var indegree = new Dictionary<string, int>(StringComparer.Ordinal);
        var children = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var phase in phases) { indegree.Add(phase.Name, 0); children.Add(phase.Name, []); }
        foreach (var phase in phases)
            foreach (var prior in phase.After.Distinct(StringComparer.Ordinal))
            {
                if (!definitions.ContainsKey(prior)) return new(null, PhasePlanError.MissingDependency, prior);
                children[prior].Add(phase.Name);
                indegree[phase.Name]++;
            }
        var ready = new SortedSet<string>(Comparer<string>.Create((a, b) =>
        {
            var priority = definitions[a].Priority.CompareTo(definitions[b].Priority);
            return priority != 0 ? priority : string.CompareOrdinal(a, b);
        }));
        foreach (var phase in phases) if (indegree[phase.Name] == 0) ready.Add(phase.Name);
        var ordered = new List<PhaseSpec>();
        while (ready.Count > 0)
        {
            var name = ready.Min!;
            ready.Remove(name);
            ordered.Add(definitions[name]);
            foreach (var child in children[name]) if (--indegree[child] == 0) ready.Add(child);
        }
        if (ordered.Count != phases.Count)
            return new(null, PhasePlanError.Cycle, string.Join(",", indegree.Where(p => p.Value > 0)
                .Select(p => p.Key).Order(StringComparer.Ordinal)));
        return new(new CompiledPhasePlan(ordered.ToArray()), PhasePlanError.None, "");
    }
}
