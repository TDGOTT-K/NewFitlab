"""Capture actual pinned Pyfa turret graph calls and final fitted attributes, without cleanup.

Reuses the capture workflow's archive/SDE verification. Existing gamedata is read-only, saveddata
is in-memory; no setup, deletion, general collector teardown or reference overwriting occurs.
Synthetic mathematical limits are explicitly separated from real fitted controls.
"""
import argparse
import builtins
from contextlib import closing
import hashlib
import importlib.util
import json
from pathlib import Path
import sqlite3
import sys
import types

from pyfa_source_audit import PYFA_SHA, verify

ROOT = Path(__file__).resolve().parents[2]
REVISION = "075d5c4585b48de6401cb52f74c679c6f994cf19"
FIXTURE = ROOT / "tests/fixtures/turret-application-v1/pyfa.json"


def bootstrap(source, db, sde):
    verify(source)
    sys.path.insert(0, str(Path(__file__).parent / "pyfa"))
    from sde_data import LOCK, verify_sde
    verify_sde(sde)
    uri = db.resolve().as_uri() + "?mode=ro"
    with closing(sqlite3.connect(uri, uri=True)) as connection:
        metadata = dict(connection.execute("SELECT field_name, field_value FROM metadata"))
    if int(metadata["client_build"]) != LOCK["buildNumber"] or metadata["sde_sha256"] != LOCK["sha256"]:
        raise ValueError("Existing Pyfa database is not built from the pinned SDE")
    sys.path.insert(0, str(source))
    sys.modules["config"] = types.ModuleType("config")
    builtins._t = lambda text: text
    import eos.config
    eos.config.gamedata_connectionstring = lambda: sqlite3.connect(uri, uri=True, check_same_thread=False)
    eos.config.saveddata_connectionstring = "sqlite:///:memory:"
    import eos.db
    spec = importlib.util.spec_from_file_location("native_turret", source /
        "graphs/data/fitApplicationProfile/calc/turret.py")
    turret = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(turret)
    return LOCK, turret


def fitted(name, level, state, charge, enhanced, hull="Rifter", weapon="200mm AutoCannon II",
           stabilizer="Gyrostabilizer II", rig="Small Projectile Burst Aerator I"):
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
        lines += [("low", stabilizer, "online", None),
                  ("low", "Tracking Enhancer II", "online", None),
                  ("med", "Tracking Computer II", "active", "Tracking Speed Script"),
                  ("rig", rig, "online", None)]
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


def projection(turret, attributes, target):
    from eos.calc import calculateRangeFactor
    tracking = turret.calcTrackingFactor(attributes["trackingRadPerSecond"],
        attributes["signatureResolutionMeters"], target["angularSpeedRadPerSecond"], target["signatureRadiusMeters"])
    range_factor = calculateRangeFactor(attributes["optimalMeters"], attributes["falloffMeters"],
        target["rangeMeters"], restrictedRange=False)
    chance = tracking * range_factor
    mean = turret.calcTurretDamageMult(chance)
    raw = {channel: value * attributes["damageMultiplier"]
           for channel, value in attributes["chargeDamage"].items()}
    # At zero angular speed the unchanged combined API is an independent direct control.
    range_only = {channel: turret.calculateAppliedVolley({"effective_optimal": attributes["optimalMeters"],
        "effective_falloff": attributes["falloffMeters"], "raw_volley": value}, target["rangeMeters"],
        {"optimalSigRadius": attributes["signatureResolutionMeters"]}, None) for channel, value in raw.items()}
    shot = {channel: value * mean for channel, value in raw.items()}
    return {"hitProbability": chance, "meanDamageMultiplier": mean, "expectedShot": shot,
            "expectedHpPerSecond": {key: value / attributes["cycleSeconds"] for key, value in shot.items()},
            "rangeOnlyAppliedVolley": range_only}


def capture(args):
    lock, turret = bootstrap(args.pyfa, args.db, args.sde)
    sources = {path: hashlib.sha256((args.pyfa / path).read_bytes()).hexdigest() for path in
               ("eos/calc.py", "graphs/data/fitApplicationProfile/calc/turret.py", "eos/saveddata/module.py")}
    result = {"generator": "unchanged-pyfa-native-turret-application", "revision": REVISION,
              "sourceArchiveSha256": PYFA_SHA, "sources": sources, "dataBuild": lock["buildNumber"],
              "dataSourceSha256": lock["sha256"], "samples": [], "synthetic": []}
    conditions = [("near", 500, 0.001, 40), ("far", 20000, 0.001, 40),
                  ("high-angular", 500, 0.5, 40), ("small-signature", 500, 0.02, 5),
                  ("zero-angular", 0, 0, 40), ("beyond-three-falloff", 100000, 0, 40)]
    for level, state, charge, enhanced in ((0, "active", "EMP S", False), (5, "active", "EMP S", False),
                                         (5, "active", "Hail S", True), (5, "overload", "EMP S", True)):
        name = f"projectile-{level}-{state}-{charge}-{enhanced}"
        fit, module = fitted(name, level, state, charge, enhanced)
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
                "attributes": attributes, **projection(turret, attributes, target)})
    # Synthetic inputs, not claimed to be fitted SDE attributes or game captures.
    attributes = dict(trackingRadPerSecond=1, signatureResolutionMeters=40, optimalMeters=1000,
                      falloffMeters=0, cycleSeconds=2, damageMultiplier=1,
                      chargeDamage=dict(em=1, thermal=2, kinetic=3, explosive=4, total=10))
    for distance, angular in ((1000, 0), (1001, 0), (500, 2), (500, 3), (500, 1e6)):
        target = dict(signatureRadiusMeters=40, rangeMeters=distance, angularSpeedRadPerSecond=angular)
        result["synthetic"].append({"label": "synthetic-zero-falloff-tracking-limit", "attributes": attributes,
                                    "target": target, **projection(turret, attributes, target)})
    result["syntheticMeanControls"] = [{"label": "synthetic-probability", "probability": probability,
        "meanDamageMultiplier": turret.calcTurretDamageMult(probability)}
        for probability in (0, 0.009999999, 0.01, 0.010000001, 0.5, 1)]
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    result = capture(args)
    if args.validate:
        if json.loads(FIXTURE.read_text(encoding="utf-8")) != result:
            raise ValueError("Retained pinned turret capture differs")
    else:
        FIXTURE.parent.mkdir(parents=True, exist_ok=True)
        with FIXTURE.open("x", encoding="utf-8") as output:
            output.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")
    print(f"{len(result['samples'])} genuine fitted Pyfa controls plus labeled synthetic limits")


if __name__ == "__main__":
    main()
