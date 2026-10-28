"""Capture only new Quake/Tremor fits via unchanged pinned Pyfa turret graph APIs.

Reuses read-only gamedata/in-memory saveddata; no cache mutation, deletion or teardown.
Earlier autocannon, hybrid and energy answers are neither recaptured nor overwritten.
"""
import argparse
import hashlib
import json
from pathlib import Path

from turret_application import PYFA_SHA, REVISION, ROOT, bootstrap, fitted, projection

FIXTURE = ROOT / "tests/fixtures/turret-application-v1/artillery-pyfa.json"


def capture(args):
    lock, turret = bootstrap(args.pyfa, args.db, args.sde)
    sources = {path: hashlib.sha256((args.pyfa / path).read_bytes()).hexdigest() for path in
               ("eos/calc.py", "graphs/data/fitApplicationProfile/calc/turret.py", "eos/saveddata/module.py")}
    result = {"generator": "unchanged-pyfa-native-artillery-turret-application", "revision": REVISION,
              "sourceArchiveSha256": PYFA_SHA, "sources": sources, "dataBuild": lock["buildNumber"],
              "dataSourceSha256": lock["sha256"], "samples": []}
    configurations = ((0, "active", "Quake S", False), (5, "active", "Quake S", True),
                      (5, "active", "Tremor S", True), (5, "overload", "Tremor S", True))
    conditions = (("near", 500, 0.001, 40), ("far", 20000, 0.001, 40),
                  ("high-angular", 500, 0.5, 40), ("small-signature", 500, 0.02, 5),
                  ("zero-angular", 0, 0, 40), ("beyond-three-falloff", 100000, 0, 40))
    for level, state, charge, enhanced in configurations:
        name = f"artillery-{level}-{state}-{charge}-{enhanced}"
        fit, module = fitted(name, level, state, charge, enhanced, weapon="250mm Light Artillery Cannon II")
        groups = [module.item.getAttribute("chargeGroup" + str(i)) for i in range(1, 6)]
        groups = [int(group) for group in groups if group]
        declarations = dict(moduleGroupId=module.item.groupID, chargeGroupId=module.charge.groupID,
                            moduleChargeGroups=groups, moduleChargeSize=module.item.getAttribute("chargeSize"),
                            chargeSize=module.charge.getAttribute("chargeSize"))
        if (declarations["moduleGroupId"] != 55 or declarations["chargeGroupId"] != 376
                or 376 not in groups or 373 in groups
                or declarations["moduleChargeSize"] != declarations["chargeSize"]):
            raise ValueError("Unexpected native artillery declarations")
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
                "schemaVersion": "turret-application-v1", "fit": fit, "modulePath": "high:0", "target": target},
                "declarations": declarations, "attributes": attributes, **projection(turret, attributes, target)})
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    result = capture(args)
    with FIXTURE.open("x", encoding="utf-8") as output:
        output.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")
    print(f"{len(result['samples'])} new genuine artillery controls; earlier answers unchanged")


if __name__ == "__main__":
    main()
