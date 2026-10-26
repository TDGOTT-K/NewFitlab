"""Capture new fitted beam/pulse controls through the unchanged pinned Pyfa turret graph APIs.

Uses the existing read-only gamedata and in-memory saveddata bootstrap, with no setup, cache
mutation, deletion or teardown. Existing projectile/hybrid captures are reused, never recaptured.
Crystal degradation/lifetime and activation payment are outside this initial-cycle projection.
"""
import argparse
import hashlib
import json
from pathlib import Path

from turret_application import PYFA_SHA, REVISION, ROOT, bootstrap, fitted, projection

FIXTURE = ROOT / "tests/fixtures/turret-application-v3/energy-pyfa.json"


def capture(args):
    lock, turret = bootstrap(args.pyfa, args.db, args.sde)
    sources = {path: hashlib.sha256((args.pyfa / path).read_bytes()).hexdigest() for path in
               ("eos/calc.py", "graphs/data/fitApplicationProfile/calc/turret.py", "eos/saveddata/module.py")}
    result = {"generator": "unchanged-pyfa-native-energy-turret-application", "revision": REVISION,
              "sourceArchiveSha256": PYFA_SHA, "sources": sources, "dataBuild": lock["buildNumber"],
              "dataSourceSha256": lock["sha256"], "samples": []}
    # Names select native capture inputs only; production eligibility uses pinned SDE declarations.
    configurations = (
        ("Small Focused Beam Laser II", 0, "active", "Multifrequency S", False),
        ("Small Focused Beam Laser II", 5, "active", "Multifrequency S", True),
        ("Small Focused Beam Laser II", 5, "active", "Aurora S", True),
        ("Small Focused Beam Laser II", 5, "overload", "Gleam S", True),
        ("Small Focused Pulse Laser II", 0, "active", "Multifrequency S", False),
        ("Small Focused Pulse Laser II", 5, "active", "Scorch S", True),
        ("Small Focused Pulse Laser II", 5, "overload", "Conflagration S", True))
    conditions = (("near", 500, 0.001, 40), ("far", 20000, 0.001, 40),
                  ("high-angular", 500, 0.5, 40), ("small-signature", 500, 0.02, 5),
                  ("zero-angular", 0, 0, 40))
    for weapon, level, state, charge, enhanced in configurations:
        name = f"energy-Tormentor-{weapon}-{level}-{state}-{charge}-{enhanced}"
        fit, module = fitted(name, level, state, charge, enhanced, hull="Tormentor", weapon=weapon,
                             stabilizer="Heat Sink II", rig="Small Energy Burst Aerator I")
        attributes = {key: module.getModifiedItemAttr(attr) for key, attr in
                      (("trackingRadPerSecond", "trackingSpeed"), ("signatureResolutionMeters", "optimalSigRadius"),
                       ("optimalMeters", "maxRange"), ("falloffMeters", "falloff"),
                       ("damageMultiplier", "damageMultiplier"))}
        attributes["cycleSeconds"] = module.rawCycleTime / 1000
        damage = {key: module.getModifiedChargeAttr(key + "Damage") or 0
                  for key in ("em", "thermal", "kinetic", "explosive")}
        damage["total"] = sum(damage.values())
        attributes["chargeDamage"] = damage
        for label, distance, angular, signature in conditions:
            target = dict(signatureRadiusMeters=signature, rangeMeters=distance, angularSpeedRadPerSecond=angular)
            result["samples"].append({"id": name + "-" + label, "request": {
                "schemaVersion": "turret-application-v3", "fit": fit, "modulePath": "high:0", "target": target},
                "attributes": attributes, **projection(turret, attributes, target)})
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    result = capture(args)
    FIXTURE.parent.mkdir(parents=True, exist_ok=True)
    with FIXTURE.open("x", encoding="utf-8") as output:
        output.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")
    print(f"{len(result['samples'])} genuine fitted energy controls; no existing controls recaptured")


if __name__ == "__main__":
    main()
