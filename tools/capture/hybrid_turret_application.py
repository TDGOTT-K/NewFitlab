"""Capture only new fitted hybrid controls via the unchanged pinned Pyfa turret graph APIs.

Reuses the deletion-free, read-only gamedata/in-memory saveddata bootstrap and reference math
from turret_application; never recaptures projectile controls, mutates caches or overwrites answers.
"""
import argparse
import hashlib
import json
from pathlib import Path

from turret_application import PYFA_SHA, REVISION, ROOT, bootstrap, projection

FIXTURE = ROOT / "tests/fixtures/turret-application-v2/hybrid-pyfa.json"


def fitted(name, hull, weapon, level, state, charge, enhanced):
    import eos.db
    from eos.const import FittingModuleState
    from eos.saveddata.character import Character
    from eos.saveddata.fit import Fit
    from eos.saveddata.module import Module
    from eos.saveddata.ship import Ship
    fit = Fit(Ship(eos.db.getItem(hull)), name)
    fit.character = Character(name, level)
    states = {"active": FittingModuleState.ACTIVE, "overload": FittingModuleState.OVERHEATED,
              "online": FittingModuleState.ONLINE}
    lines = [("high", weapon, state, charge)]
    if enhanced:
        lines += [("low", "Magnetic Field Stabilizer II", "online", None),
                  ("low", "Tracking Enhancer II", "online", None),
                  ("med", "Tracking Computer II", "active", "Tracking Speed Script"),
                  ("rig", "Small Hybrid Burst Aerator I", "online", None)]
    request = {"schemaVersion": "fit-eval-v1", "hullTypeId": fit.ship.item.ID, "modules": [],
               "drones": [], "implants": [], "boosters": [], "skills": {"defaultLevel": level, "levels": {}}}
    counters = {}
    for rack, item, module_state, ammo in lines:
        module = Module(eos.db.getItem(item))
        module.state = states[module_state]
        if ammo:
            module.charge = eos.db.getItem(ammo)
            if not module.isValidCharge(module.charge):
                raise ValueError("Invalid native charge")
        if not module.isValidState(module.state):
            raise ValueError("Invalid native state")
        fit.modules.append(module)
        if module not in fit.modules:
            raise ValueError("Native module admission failed")
        row = {"rack": rack, "index": counters.get(rack, 0), "typeId": module.item.ID, "state": module_state}
        if ammo:
            row["chargeTypeId"] = module.charge.ID
        request["modules"].append(row)
        counters[rack] = row["index"] + 1
    fit.factorReload = False
    fit.calculateModifiedAttributes()
    for module in fit.modules:
        module.forceReload = False
    return request, fit.modules[0]


def capture(args):
    lock, turret = bootstrap(args.pyfa, args.db, args.sde)
    sources = {path: hashlib.sha256((args.pyfa / path).read_bytes()).hexdigest() for path in
               ("eos/calc.py", "graphs/data/fitApplicationProfile/calc/turret.py", "eos/saveddata/module.py")}
    result = {"generator": "unchanged-pyfa-native-hybrid-turret-application", "revision": REVISION,
              "sourceArchiveSha256": PYFA_SHA, "sources": sources, "dataBuild": lock["buildNumber"],
              "dataSourceSha256": lock["sha256"], "samples": []}
    # Native names select capture inputs only; production eligibility uses pinned SDE declarations.
    configurations = (
        ("Merlin", "125mm Railgun II", 0, "active", "Antimatter Charge S", False),
        ("Merlin", "125mm Railgun II", 5, "active", "Antimatter Charge S", True),
        ("Merlin", "125mm Railgun II", 5, "active", "Spike S", True),
        ("Merlin", "125mm Railgun II", 5, "active", "Javelin S", True),
        ("Incursus", "Light Neutron Blaster II", 0, "active", "Antimatter Charge S", False),
        ("Incursus", "Light Neutron Blaster II", 5, "active", "Void S", True),
        ("Incursus", "Light Neutron Blaster II", 5, "overload", "Null S", True))
    conditions = (("near", 500, 0.001, 40), ("far", 20000, 0.001, 40),
                  ("high-angular", 500, 0.5, 40), ("small-signature", 500, 0.02, 5),
                  ("zero-angular", 0, 0, 40))
    for hull, weapon, level, state, charge, enhanced in configurations:
        name = f"hybrid-{hull}-{weapon}-{level}-{state}-{charge}-{enhanced}"
        fit, module = fitted(name, hull, weapon, level, state, charge, enhanced)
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
                "schemaVersion": "turret-application-v2", "fit": fit, "modulePath": "high:0", "target": target},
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
    print(f"{len(result['samples'])} genuine fitted hybrid controls; existing projectile controls reused unchanged")


if __name__ == "__main__":
    main()
