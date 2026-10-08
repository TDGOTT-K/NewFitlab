"""Initial-cycle damage through upstream eos APIs; never substitute partial sums for fit totals."""

TURRETS = (53, 55, 74)
LAUNCHERS = (506, 507, 508, 509, 510, 511, 524, 771, 1245, 1327, 1562, 1673, 1674)


def damage_stats(fit):
    result = {}
    for module in fit.modules:
        module.forceReload = False
    for kind, groups in (("turret", TURRETS), ("missile", LAUNCHERS)):
        modules = [m for m in fit.modules if m.item.group.ID in groups and m.charge is not None]
        result[f"dps.{kind}"] = sum(m.getDps().total for m in modules)
        result[f"volley.{kind}"] = sum(m.getVolley().total for m in modules)
    result["dps.drone"] = fit.getDroneDps().total
    result["volley.drone"] = fit.getDroneVolley().total
    result["dps.total"] = fit.getTotalDps().total
    result["volley.total"] = fit.getTotalVolley().total
    return result


def total_exclusions(fit, input_types):
    # Conservative even for inactive unsupported weapons: totals are comparable only for supported fits.
    reasons = [f"unsupported damage component: {m.item.name} (group {m.item.group.ID})"
               for m in fit.modules if m.item.group.ID not in TURRETS + LAUNCHERS
               and m.isDealingDamage(ignoreState=True)]
    reasons.extend(f"fighters are out of scope: {item.name}" for item in input_types.values()
                   if item.category.ID == 87)
    if not reasons:
        return {}
    reason = "; ".join(dict.fromkeys(reasons))
    return {"dps.total": reason, "volley.total": reason}
