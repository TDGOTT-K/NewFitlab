using System.Collections.Generic;

namespace NEngine.Dogma.Fit;

public enum ModuleState : byte { Offline, Online, Active, Overload }

public enum Rack : byte { Low, Med, High, Rig, Sub }

/// <summary>One fitted module. Index is its position within the rack, counting empty slots, in input order.</summary>
public sealed record FitModule(Rack Rack, int Index, int TypeId, ModuleState State, int? ChargeTypeId = null)
{
    public FitMutation? Mutation { get; init; }
}

public sealed record FitDrone(int Index, int TypeId, int Count, int Active = 0)
{
    public FitMutation? Mutation { get; init; }
}

/// <summary>A carried stack, not a fitted entity. Input order and duplicate stacks are significant.</summary>
public sealed record FitCargo(int TypeId, int Quantity)
{
    public FitMutation? Mutation { get; init; }
}

/// <summary>Skill levels: <see cref="AllFive"/>, or explicit levels with a default for unlisted skills.</summary>
public sealed record SkillProfile(IReadOnlyDictionary<int, int> Levels, int DefaultLevel)
{
    public static readonly SkillProfile AllFive = new(new Dictionary<int, int>(), 5);
    public int Level(int skillTypeId) => Levels.TryGetValue(skillTypeId, out var level) ? level : DefaultLevel;
}

/// <summary>Everything the static fitting pipeline takes. The hull may be a ship or a structure.</summary>
public sealed record FitInput(
    int HullTypeId,
    IReadOnlyList<FitModule> Modules,
    IReadOnlyList<FitDrone> Drones,
    IReadOnlyList<int> Implants,
    IReadOnlyList<int> Boosters,
    SkillProfile Skills)
{
    public IReadOnlyList<FitCargo> Cargo { get; init; } = [];

    public static string Path(FitModule m) => $"{m.Rack.ToString().ToLowerInvariant()}:{m.Index}";
}
