using NEngine.Core.Data;

namespace NEngine.Core.Dogma;

/// <summary>One pinned defensive charge pair; bomb interception has no static ship-damage formula.</summary>
public static class EveDefenderStock
{
    public const int LauncherTypeId = 44102;
    public const int ChargeTypeId = 32782;
    public const string InterceptionScope = "DEFENDER_BOMB_INTERCEPTION_RUNTIME_UNVERIFIED";
    public const string ShipDamageReason = "DEFENDER_NOT_SHIP_TARGET_DAMAGE";

    public static bool Candidate(DogmaItem module, DogmaItem charge) => module.GroupId == 512 || charge.GroupId == 88;
    public static bool Pair(int moduleTypeId, int chargeTypeId) => moduleTypeId == LauncherTypeId && chargeTypeId == ChargeTypeId;

    public static void ValidatePair(SdeStore store, DogmaItem module, DogmaItem charge)
    {
        if (!Pair(module.TypeId, charge.TypeId) || module.CategoryId != 7 || module.GroupId != 512
            || charge.CategoryId != 8 || charge.GroupId != 88 || module.OtherId != charge.Id || charge.OtherId != module.Id
            || !module.Attributes.TryGetValue(604, out var group) || group.Value != 88
            || !module.Attributes.TryGetValue(1298, out var hullGroup) || hullGroup.Value != 420
            || !charge.Attributes.TryGetValue(137, out var launcherGroup) || launcherGroup.Value != 512
            || !module.Attributes.TryGetValue(38, out var capacity) || capacity.Value != .15
            || !charge.Attributes.TryGetValue(161, out var volume) || volume.Value != .015)
            throw new EngineException("EVE_DEFENDER_CHARGE", "Only the pinned Defender Launcher I and Defender Missile I static stock pair is admitted.");
        foreach (var (item, id, name) in new[] { (module, 101, "useMissiles"), (charge, 103, "defenderMissileLaunching") })
        {
            var defaults = SdeCompiler.Array(store.Read("typeDogma", item.TypeId), "dogmaEffects")
                .Where(e => e.GetProperty("isDefault").GetBoolean()).Select(e => SdeCompiler.Integer(e, "effectID")).ToArray();
            var effect = store.Read("dogmaEffects", id);
            if (defaults.Length != 1 || defaults[0] != id || effect.GetProperty("name").GetString() != name
                || SdeCompiler.Integer(effect, "effectCategoryID") != 1 || effect.TryGetProperty("modifierInfo", out _))
                throw new EngineException("EVE_DEFENDER_SOURCE", "The pinned defensive activation and payload effects are required.");
        }
        if (EveReload.MagazineCharges(capacity.Value, volume.Value) != 10)
            throw new EngineException("EVE_DEFENDER_CHARGE", "Pinned ten-round magazine capacity required.");
    }
}
