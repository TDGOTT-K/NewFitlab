"""Approved common domain; answers come only from the pinned Fit.calculateLockTime API."""
import math


def lock_times(fit):
    scan = fit.ship.getModifiedItemAttr("scanResolution")
    if fit.ship.item.category.ID != 6 or scan is None or not 0 < scan <= 1e9:
        return {}
    # Pyfa caps at 1800: check the raw 40m upper boundary before calling its actual API.
    # This inequality selects the domain; it never supplies a reference duration.
    if scan < 40000 / 1800 / math.asinh(40) ** 2:
        return {}
    values = {f"lock.time_{radius}m_s": float(fit.calculateLockTime(radius)) for radius in (40, 400)}
    return values if all(0.001 <= value <= 1800 for value in values.values()) else {}
