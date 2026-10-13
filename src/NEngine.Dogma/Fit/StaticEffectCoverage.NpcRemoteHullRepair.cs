using NEngine.Data.Export;

namespace NEngine.Dogma.Fit;

public static partial class StaticEffectCoverage
{
    // #556 / 6155267206: unchanged reference agreement, source fitting only.
    // Pyfa: 075d5c4585b48de6401cb52f74c679c6f994cf19, eos/effects.py Effect6689.
    // Legacy: 53ac75391ce1673a2fb591e676a351d10ef51c26, EveUtilityDrones/EveFitting/NativeRepairDrone.
    private static EffectCoverageStatus NpcRemoteHullRepairStaticCoverage(out string reason)
    {
        reason = "SDE 3503375 npcEntityRemoteHullRepairer has no modifierInfo or expressions; "
            + "assistance Target effect binds discharge6/duration73/range54/resistance2116, not source writes; "
            + "complete typeDogma audit finds exactly six published category18/group640 Hull Maintenance Bots "
            + "33671/33704/33706/33708/33710/33712, each with sole/default6689; no unpublished bearers or "
            + "applicable dynamic mappings; all explicitly declare cost6=0, cycle73=5000, amount83 and range54; "
            + "shared GUID effects.RemoteArmorRepairDrone does not substitute armor amount84 for hull amount83; "
            + "unchanged Pyfa v2.68.0 Effect6689 returns outside projected context; its projected branch "
            + "checks recipient assistance and source range, reads structureDamageAmount/duration and appends "
            + "recipient _hullRr without source writes; frozen legacy EveUtilityDrones binds group640/6689 "
            + "to hull_repair and reads final source attributes, while EveFitting records outside_static_projection "
            + "without source edges; auto-decision #556 / 6155267206 under ARCHITECTURE 12.1(2) classifies "
            + "source-only no-static at medium confidence, not numerical captures or recipient coverage; "
            + "independent generic skill/hull modifiers and existing reference authority remain unchanged; "
            + "legacy NativeRepairDrone maps hull to amount83 in a separate opt-in shared-remote-timing/no-owner "
            + "runtime experiment, not ordinary fitting or new combat support here; recipient hull restoration, "
            + "assistance and impedance, range application, payment, cycle timing, ownership restrictions and "
            + "drone lifecycle remain unimplemented here; no fitting or runtime admission is added";
        return EffectCoverageStatus.NoStaticAttributeEffect;
    }
}
