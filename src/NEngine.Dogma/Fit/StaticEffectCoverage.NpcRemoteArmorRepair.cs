using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #551 / 6154041365: unchanged reference agreement, source fitting only.
    // Pyfa: 075d5c4585b48de6401cb52f74c679c6f994cf19, eos/effects.py Effect6687.
    // Legacy: 53ac75391ce1673a2fb591e676a351d10ef51c26, EveUtilityDrones/EveFitting/NativeRepairDrone.
    private static EffectCoverageStatus NpcRemoteArmorRepairStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 npcEntityRemoteArmorRepairer has no modifierInfo or expressions; "
            + "assistance Target effect binds discharge 6, duration 73, range 54 and resistance 2116; "
            + "these are source activation/recipient inputs, not source attribute transformations; "
            + "complete seven-bearer audit retains all six published category18/group640 default6687 "
            + "Armor Maintenance Bots (light/medium/heavy I/II); all explicitly declare cost6=0, "
            + "cycle73=5000, amount84 and range54; unpublished NPC52488/group4028 has secondary6687 "
            + "and remains outside S1 fitting scope, without a certified fitting/reference route; "
            + "unchanged Pyfa v2.68.0 Effect6687 returns outside projected context, otherwise reading "
            + "source armorDamageAmount/duration after assistance/range checks and appending recipient "
            + "armor repair readouts without source writes; frozen legacy EveUtilityDrones reads final "
            + "group640 source attributes and EveFitting records outside_static_projection without edges; "
            + "auto-decision #551 / 6154041365 under ARCHITECTURE 12.1(2) classifies source-only no-static "
            + "at medium confidence, not numerical captures or recipient coverage; independent generic "
            + "skill/hull modifiers and existing reference authority remain unchanged; legacy "
            + "NativeRepairDrone is a separate opt-in shared-remote-timing/no-owner runtime experiment, "
            + "not ordinary fitting or new combat support here; recipient armor restoration, assistance "
            + "and impedance, range application, payment, cycle timing, ownership restrictions and drone "
            + "lifecycle remain unimplemented here; no fitting or runtime admission is added";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
