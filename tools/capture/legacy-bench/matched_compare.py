"""Reject matched timings unless actual per-boundary states and per-gun combat work agree."""
import hashlib
import json
import math


def work(result):
    return {key: result[key] for key in ("ships", "observations", "shots", "damageBatches", "acquiredLocks",
                                        "appliedDamage", "capacitorRecovery", "shieldRecovery")}


def fingerprint(result):
    payload = json.dumps(work(result), sort_keys=True, separators=(",", ":"), allow_nan=False).encode()
    return hashlib.sha256(payload).hexdigest()


def validate(result):
    count = result["ships"]
    if len(result["shots"]) != 9 * count or result["damageBatches"] != 3 * count or result["acquiredLocks"] != 0:
        raise ValueError("Wrong actual shot/damage/acquisition work")
    if any(result[key] <= 0 for key in ("appliedDamage", "capacitorRecovery", "shieldRecovery")):
        raise ValueError("Damage and both resource recoveries must be positive")
    observations = result["observations"]
    if len(observations) != 9 * count:
        raise ValueError("Wrong observation count")
    keys = {(o["timeUs"], o["ship"]) for o in observations}
    expected = {(tick * 1_000_000, f"ship{i}") for tick in range(9) for i in range(count)}
    if keys != expected or any(not o["locked"] for o in observations):
        raise ValueError("Missing boundary/ship or completed lock")
    if any(o["activations"] != 9 or o["ammo"] != 0 for o in observations if o["timeUs"] == 8_000_000):
        raise ValueError("Guns did not consume their three rounds")
    shot_keys = {(s["timeUs"], s["ship"], s["module"]) for s in result["shots"]}
    expected = {(time, f"ship{i}", f"gun{gun}") for time in (1_000_000, 2_242_000, 3_484_000)
                for i in range(count) for gun in (1, 2, 3)}
    if shot_keys != expected:
        raise ValueError("Wrong per-gun firing schedule")


def compare(legacy, new):
    for result in (legacy, new):
        validate(result)
    for key in ("ships", "damageBatches", "acquiredLocks"):
        if legacy[key] != new[key]:
            raise ValueError(f"Different {key}")
    for key in ("appliedDamage", "capacitorRecovery", "shieldRecovery"):
        if not math.isclose(legacy[key], new[key], rel_tol=1e-9, abs_tol=1e-9):
            raise ValueError(f"Different actual {key}")
    for table, keys in (("observations", ("timeUs", "ship")), ("shots", ("timeUs", "ship", "module"))):
        def order(row):
            return tuple(row[key] for key in keys)
        for old, fresh in zip(sorted(legacy[table], key=order), sorted(new[table], key=order)):
            if old.keys() != fresh.keys():
                raise ValueError(f"Different {table} fields")
            for key, value in old.items():
                equal = (math.isclose(value, fresh[key], rel_tol=1e-9, abs_tol=1e-9)
                         if isinstance(value, float) else value == fresh[key])
                if not equal:
                    raise ValueError(f"Different {table}/{order(old)}/{key}: {value} vs {fresh[key]}")
