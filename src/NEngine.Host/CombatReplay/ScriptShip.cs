using System.Collections;

namespace NEngine.Host.CombatReplay;

// One immutable owner-filtered row serves Observe and the script transport. No generic entity map is built.
// Dictionary compatibility is only the read-only publication/serialization view; field values live in the row.
internal sealed record ScriptShip(string Id, string Name, string Owner, int TypeId, string Kind, int Index,
    string State, object Pos, object Vel, object Relative, IReadOnlyList<double>? Hp, object? HpPercent,
    double? Cap, double? SignatureRadius, object? Attributes, object? Maneuver, object? Locks, object? Locking,
    int? MaxLockedTargets, int? LockSlotsUsed, object? Modules, object? Heat, object? WeaponGroups,
    object? DroneGroups, object Drones, object Availability) : IReadOnlyDictionary<string, object?>
{
    // Preserve the original public dictionary enumeration order, independently of canonical transport order.
    private static readonly string[] Fields = ["id", "name", "owner", "typeId", "kind", "index", "state",
        "pos", "vel", "relative", "hp", "hpPercent", "cap", "signatureRadius", "attributes", "maneuver",
        "locks", "locking", "maxLockedTargets", "lockSlotsUsed", "modules", "heat", "weaponGroups",
        "droneGroups", "drones", "availability"];
    internal static readonly IReadOnlyList<string> CanonicalFields =
        Array.AsReadOnly(Fields.Order(StringComparer.Ordinal).ToArray());

    public int Count => Fields.Length;
    public IEnumerable<string> Keys => Array.AsReadOnly(Fields);
    public IEnumerable<object?> Values => Fields.Select(name => this[name]);
    public object? this[string key] => key switch
    {
        "id" => Id, "name" => Name, "owner" => Owner, "typeId" => TypeId, "kind" => Kind,
        "index" => Index, "state" => State, "pos" => Pos, "vel" => Vel, "relative" => Relative,
        "hp" => Hp, "hpPercent" => HpPercent, "cap" => Cap, "signatureRadius" => SignatureRadius,
        "attributes" => Attributes, "maneuver" => Maneuver, "locks" => Locks, "locking" => Locking,
        "maxLockedTargets" => MaxLockedTargets, "lockSlotsUsed" => LockSlotsUsed, "modules" => Modules,
        "heat" => Heat, "weaponGroups" => WeaponGroups, "droneGroups" => DroneGroups,
        "drones" => Drones, "availability" => Availability,
        _ => throw new KeyNotFoundException(key),
    };
    public bool ContainsKey(string key) => Array.IndexOf(Fields, key) >= 0;
    public bool TryGetValue(string key, out object? value)
    {
        if (!ContainsKey(key)) { value = null; return false; }
        value = this[key];
        return true;
    }
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
    {
        foreach (var name in Fields) yield return new(name, this[name]);
    }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
