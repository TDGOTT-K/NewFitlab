using System.Collections.ObjectModel;

namespace NEngine.Host.CombatReplay;

internal sealed partial class ScriptObservation
{
    // Only stable fitted identity/type/slot data is indexed. Dynamic state comes from the published frame.
    private readonly Dictionary<string, Dictionary<string, ModuleMetadata>> moduleMetadata =
        ModuleMetadataFor(projection, world);
    private readonly Dictionary<Unavailable, IReadOnlyDictionary<string, string>> availabilityShapes = [];

    private readonly record struct ModuleMetadata(string Slot, int TypeId, bool CanReload);
    private static Dictionary<string, Dictionary<string, ModuleMetadata>> ModuleMetadataFor(
        ReplayProjection projection, ReplayWorld world)
    {
        // Index admitted identity once, not once per observed slot or tick. Charges alone do not
        // establish reload capability: an injector may have ammunition but no admitted reload owner.
        var weapons = new HashSet<(string Ship, string Path)>();
        foreach (var module in world.Definition.Modules)
            if (ReplayWorld.CanReload(module))
                weapons.Add((world.Definition.Ships[module.Ship].Id, module.Id));
        return projection.Manifest.Entities.ToDictionary(e => e.Id, e => e.Modules
            .Where(m => !m.Path.StartsWith("sub:", StringComparison.Ordinal))
            .ToDictionary(m => m.Path, m => new ModuleMetadata(Slot(m.Path), m.TypeId,
                weapons.Contains((e.Id, m.Path))), StringComparer.Ordinal), StringComparer.Ordinal);
    }
    [Flags]
    private enum Unavailable
    {
        None = 0, NotOwned = 1, Hp = 2, Heat = 4, Maneuver = 8, Cap = 16, Signature = 32, Percent = 64,
    }

    private object Modules(ReplayEntity entity, HashSet<string> visible)
    {
        var result = new Dictionary<string, object>(entity.Modules.Count, StringComparer.Ordinal);
        foreach (var m in entity.Modules)
        {
            if (m.Path.StartsWith("sub:", StringComparison.Ordinal)) continue;
            var metadata = moduleMetadata[entity.Id][m.Path];
            result.Add(metadata.Slot, new
            {
                slot = metadata.Slot, typeId = metadata.TypeId, m.State,
                active = m.State is "active" or "overload",
                target = m.TargetId is not null && visible.Contains(m.TargetId) ? m.TargetId : null,
                m.Overload, m.OverloadApplied, m.BurnedOut, m.Hitpoints, m.Capacity, m.CanOverload,
                charge = m.ChargeTypeId, m.Charges, metadata.CanReload,
                m.CycleStartUs, m.CycleUs, m.Reload, m.Heat, m.Damaged, m.Blocked,
                m.DesiredActive, m.AutoRepeat, m.Cycling, m.Deactivating,
            });
        }
        return Frozen(result);
    }

    private IReadOnlyDictionary<string, string> Availability(ReplayEntity entity, bool mine, bool locked,
        double? signature)
    {
        var shape = mine ? Unavailable.None : Unavailable.NotOwned;
        if (!mine)
        {
            if (!locked || entity.Hp is null) shape |= Unavailable.Percent;
        }
        else
        {
            if (entity.Heat.High is null) shape |= Unavailable.Heat;
            if (entity.Hp is null) shape |= Unavailable.Hp;
            if (entity.Nav is null) shape |= Unavailable.Maneuver;
            if (entity.Cap is null) shape |= Unavailable.Cap;
            if (signature is null) shape |= Unavailable.Signature;
        }
        if (availabilityShapes.TryGetValue(shape, out var cached)) return cached;

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        bool Missing(Unavailable field) => (shape & field) != 0;
        if (!mine)
        {
            foreach (var field in new[] { "hp", "cap", "signatureRadius", "maneuver", "locks", "locking",
                "maxLockedTargets", "lockSlotsUsed", "modules", "heat", "weaponGroups", "attributes", "droneGroups" })
                values.Add(field, "notObserved");
            if (Missing(Unavailable.Percent)) values.Add("hpPercent", "notObserved");
        }
        else
        {
            if (Missing(Unavailable.Heat))
            {
                values.Add("heat", "unsupported");
                values.Add("modules.damaged", "unsupported");
            }
            values.Add("weaponGroups", "unsupported");
            values.Add("modules.heat", "unsupported");
            if (Missing(Unavailable.Hp))
            { values.Add("hp", "unsupported"); values.Add("hpPercent", "unsupported"); }
            if (Missing(Unavailable.Maneuver)) values.Add("maneuver", "unsupported");
            if (Missing(Unavailable.Cap)) values.Add("cap", "unsupported");
            if (Missing(Unavailable.Signature)) values.Add("signatureRadius", "unsupported");
        }
        var frozen = new ReadOnlyDictionary<string, string>(values);
        availabilityShapes.Add(shape, frozen);
        return frozen;
    }
}
