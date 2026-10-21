using System.Globalization;
using System.Text.Json;
using NEngine.Core;

// Reads actual native consumers and settled traces; never computes a capability or transition.
internal static class SourceHeatObservations
{
    internal static void Observe(WorldState world, long time, IDictionary<string, double> stats, JsonElement setup)
    {
        var prefix = time.ToString(CultureInfo.InvariantCulture) + "/";
        foreach (var ship in world.Ships)
        {
            var path = prefix + "ships/" + ship.Id + "/";
            stats[path + "shield"] = ship.ShieldRecharge!.At(time);
            stats[path + "armor"] = ship.Defense!.Layers[1].Hitpoints;
            stats[path + "hull"] = ship.Defense.Layers[2].Hitpoints;
            stats[path + "capacitor"] = ship.CapacitorRecharge!.At(time);
            stats[path + "shieldCapacity"] = ship.ShieldRecharge.Capacity;
            stats[path + "shieldSeconds"] = ship.ShieldRecharge.RechargeSeconds;
            stats[path + "capacitorCapacity"] = ship.CapacitorRecharge.Capacity;
            stats[path + "capacitorSeconds"] = ship.CapacitorRecharge.RechargeSeconds;
            foreach (var layer in ship.Defense.Layers)
            {
                var resonance = ship.Capabilities!.DefenseResonances[layer.Name];
                stats[path + layer.Name + "/capacity"] = layer.Capacity;
                stats[path + layer.Name + "/em"] = resonance.Em;
                stats[path + layer.Name + "/ex"] = resonance.Explosive;
                stats[path + layer.Name + "/ki"] = resonance.Kinetic;
                stats[path + layer.Name + "/th"] = resonance.Thermal;
            }
            foreach (var rack in ship.RackHeat) stats[path + "heat/" + rack.Key] = rack.Value.At(time);
            foreach (var (id, thermal) in ship.ModuleThermal)
            {
                var module = prefix + "members/" + ship.Id + "/" + id + "/";
                stats[module + "hitpoints"] = thermal.Hitpoints;
                stats[module + "burnedAtUs"] = thermal.BurnedAtUs ?? -1;
            }
            foreach (var ability in ship.Abilities)
            {
                var module = prefix + "modules/" + ship.Id + "/" + ability.Id + "/";
                stats[module + "active"] = ability.Active ? 1 : 0;
                stats[module + "activations"] = ability.Activations;
                stats[module + "readyAtUs"] = ability.ReadyAtUs;
                stats[module + "ammo"] = ability.Ammo;
                if (ship.WeaponOverload.TryGetValue(ability.Id, out var overload))
                {
                    stats[module + "requested"] = overload.Requested ? 1 : 0;
                    stats[module + "applied"] = overload.Applied ? 1 : 0;
                }
            }
            if (!setup.TryGetProperty(ship.Id, out var attributes)) continue;
            foreach (var attribute in attributes.EnumerateArray())
            {
                var key = attribute.GetString()!;
                if (ship.Capabilities!.NativeGraphTraces!.TryGetValue(key, out var trace))
                    stats[path + "attributes/" + key] = trace.Value;
            }
        }
    }
}
