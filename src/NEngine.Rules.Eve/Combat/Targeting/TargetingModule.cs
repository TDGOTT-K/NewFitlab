using System.Collections.Immutable;
using NEngine.Kernel.Runtime;
using NEngine.Rules.Eve.Combat.Defense;
using NEngine.Rules.Eve.Combat.Space;

namespace NEngine.Rules.Eve.Combat.Targeting;

/// <summary>
/// Completed locks of one ship, fixed slots (-1 empty). Placeholder representation for the vertical slice:
/// locks are scenario-given and never start, progress or break here. T203 replaces this module's internals
/// (lock progress, slot limits, loss) without changing <see cref="TargetingApi"/>.
/// </summary>
public readonly record struct LockRow(int T0, int T1, int T2, int T3)
{
    public const int Slots = 4;
    public static LockRow Empty => new(-1, -1, -1, -1);

    public bool Contains(int target) => T0 == target || T1 == target || T2 == target || T3 == target;

    public static LockRow From(ImmutableArray<int> targets) =>
        new(At(targets, 0), At(targets, 1), At(targets, 2), At(targets, 3));

    private static int At(ImmutableArray<int> targets, int i) => i < targets.Length ? targets[i] : -1;
}

internal sealed class LockCodec : IRowCodec<LockRow>
{
    public void Write(StateWriter writer, in LockRow row)
    {
        writer.Int32(row.T0);
        writer.Int32(row.T1);
        writer.Int32(row.T2);
        writer.Int32(row.T3);
    }
}

public sealed class TargetingApi
{
    private readonly CombatDefinition definition;
    private readonly ITableView<LockRow> rows;
    private DefenseApi defense = null!;
    private SpaceApi space = null!;

    internal TargetingApi(CombatDefinition definition, ITableView<LockRow> rows)
    {
        this.definition = definition;
        this.rows = rows;
    }

    internal void Bind(DefenseApi defenseApi, SpaceApi spaceApi)
    {
        defense = defenseApi;
        space = spaceApi;
    }

    /// <summary>
    /// Frozen <c>EffectSystem.LockFailure</c> then the TARGET_NOT_LOCKED check, in that order. Branches for
    /// cloaks, ECM and sensor visibility are outside this slice and rejected at admission.
    /// </summary>
    public EveReason Failure(EntityId ship, EntityId target)
    {
        if (!defense.InSpace(target)) return EveReason.TargetDestroyed;
        if (!defense.InSpace(ship)) return EveReason.EntityNotInSpace;
        if (space.Distance(ship, target) > definition.ShipOf(ship).LockRange) return EveReason.OutOfRange;
        return rows.Read(ship).Contains(target.Index) ? EveReason.None : EveReason.TargetNotLocked;
    }
}

public sealed class TargetingFactory(CombatDefinition definition) : IModuleFactory
{
    public ModuleId Id => EveModules.Id(EveModule.Targeting);
    public ISimulationModule Create() => new TargetingModule(definition);
}

internal sealed class TargetingModule(CombatDefinition definition) : ISimulationModule
{
    private TargetingApi api = null!;

    public void Initialize(ModuleContext context)
    {
        var rows = context.CreateTable(new LockCodec());
        for (var i = 0; i < definition.ShipCount; i++)
        {
            var ship = definition.Ship(i);
            rows.Write(ship, LockRow.From(definition.ShipOf(ship).LockedTargets));
        }
        api = new TargetingApi(definition, context.ReadTable<LockRow>(context.Id, 0));
        context.Publish(api);
    }

    public void Bind(ModuleContext context) =>
        api.Bind(context.Api<DefenseApi>(EveModules.Id(EveModule.Defense)),
            context.Api<SpaceApi>(EveModules.Id(EveModule.Space)));

    public void Handle(in ScheduledEvent item, ModuleContext context) { }
    public void Apply(in DeferredCommand command, ModuleContext context) { }
    public void Settle(ModuleContext context) { }
}
