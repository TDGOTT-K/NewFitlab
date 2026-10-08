"""Read eos's actual initial-cycle local repair output; omit layers contaminated by unsupported families."""


def repair_stats(fit):
    from eos.const import FittingModuleState

    result, excluded = {}, {}
    for layer, groups, conventional, skill, amount in (
            ("armor", (62, 1199), 62, "Repair Systems", "armorDamageAmount"),
            ("shield", (40, 1156), 40, "Shield Operation", "shieldBonus")):
        name = f"repair.{layer}_hp_s"
        unsupported = [m.item.name for m in fit.modules
                       if m.state >= FittingModuleState.ACTIVE and m.item.group.ID in groups
                       and (m.item.group.ID != conventional or not m.item.requiresSkill(skill)
                            or m.charge is not None or amount not in m.item.attributes
                            or "duration" not in m.item.attributes)]
        if unsupported:
            excluded[name] = "unsupported local repair components: " + ", ".join(unsupported)
        else:
            # Effect4/Effect27 fill these values in the late active pass, after all fitted modifiers.
            # This excludes passive recharge and applied remote repair, unlike effective/sustainable tank.
            result[name] = float(fit.extraAttributes[f"{layer}Repair"])
    return result, excluded
