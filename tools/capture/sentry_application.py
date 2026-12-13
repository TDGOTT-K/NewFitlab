"""New-only genuine fitted sentry controls from pinned native Pyfa, without disk teardown.

Bootstrap verifies the archive/extracted source/SDE/database. Gamedata stays read-only and
saveddata is in-memory. Original AST function definitions avoid GUI/settings persistence;
the only settings adapter explicitly assumes lock/control-range availability, mobile mode auto.
No prior answers are overwritten and no reference equation is reimplemented here.
"""
import argparse
import ast
from functools import lru_cache
import hashlib
import json
import math
from pathlib import Path
from types import SimpleNamespace

from pyfa_source_audit import PYFA_SHA
from turret_application import REVISION, ROOT, bootstrap

FIXTURE = ROOT / "tests/fixtures/sentry-application-v1/pyfa.json"
FUNCTIONS = ("getDroneMult", "_calcTurretChanceToHit", "_calcAngularSpeed",
             "_calcTrackingFactor", "_calcTurretMult")
SETTINGS = dict(ignoreDCR=True, ignoreLockRange=True, mobileDroneMode="auto")


def native(source):
    from eos.calc import calculateRangeFactor
    from service.const import GraphDpsDroneMode
    path = source / "graphs/data/fitDamageStats/calc/application.py"
    tree = ast.parse(path.read_text(encoding="utf-8"), filename=str(path))
    definitions = [node for node in tree.body if isinstance(node, ast.FunctionDef) and node.name in FUNCTIONS]
    if {node.name for node in definitions} != set(FUNCTIONS):
        raise ValueError("Missing pinned drone application functions")
    settings = {**SETTINGS, "mobileDroneMode": GraphDpsDroneMode.auto}
    namespace = dict(math=math, lru_cache=lru_cache, calculateRangeFactor=calculateRangeFactor,
        GraphDpsDroneMode=GraphDpsDroneMode,
        GraphSettings=SimpleNamespace(getInstance=lambda: settings))
    # Compile unchanged native definitions, including their original decorators and call graph.
    exec(compile(ast.Module(body=definitions, type_ignores=[]), str(path), "exec"), namespace)
    return SimpleNamespace(**namespace)


def fitted(type_id, level, enhanced, count):
    import eos.db
    from eos.const import FittingModuleState
    from eos.saveddata.character import Character
    from eos.saveddata.drone import Drone
    from eos.saveddata.fit import Fit
    from eos.saveddata.module import Module
    from eos.saveddata.ship import Ship
    name = f"sentry-{type_id}-{level}-{enhanced}-{count}"
    fit = Fit(Ship(eos.db.getItem("Dominix")), name)
    fit.character = Character(name, level)
    fit.character.getSkill(3436).setLevel(5)
    drone = Drone(eos.db.getItem(type_id))
    drone.amount = count
    drone.amountActive = count
    fit.drones.append(drone)
    if drone not in fit.drones:
        raise ValueError("Native drone admission failed")
    request = dict(schemaVersion="fit-eval-v1", hullTypeId=fit.ship.item.ID, modules=[],
        drones=[dict(index=0, typeId=type_id, count=count, active=count)], implants=[], boosters=[],
        skills=dict(defaultLevel=level, levels={"3436": 5}))
    if enhanced:
        for rack, index, item, state, charge in (
            ("low", 0, "Drone Damage Amplifier II", "online", None),
            ("low", 1, "Drone Damage Amplifier II", "online", None),
            ("med", 0, "Omnidirectional Tracking Link II", "active", "Tracking Speed Script"),
            ("med", 1, "Omnidirectional Tracking Link II", "active", "Optimal Range Script")):
            module = Module(eos.db.getItem(item))
            module.state = FittingModuleState.ACTIVE if state == "active" else FittingModuleState.ONLINE
            if charge:
                module.charge = eos.db.getItem(charge)
                if not module.isValidCharge(module.charge):
                    raise ValueError("Invalid native scripted charge")
            if not module.isValidState(module.state):
                raise ValueError("Invalid native module state")
            fit.modules.append(module)
            if module not in fit.modules:
                raise ValueError("Native module admission failed")
            row = dict(rack=rack, index=index, typeId=module.item.ID, state=state)
            if charge:
                row["chargeTypeId"] = module.charge.ID
            request["modules"].append(row)
    fit.factorReload = False
    fit.calculateModifiedAttributes()
    return name, request, fit, drone


def channels(values):
    result = dict(zip(("em", "thermal", "kinetic", "explosive"), values))
    result["total"] = sum(result.values())
    return result


def scale(damage, factor):
    return {key: value * factor for key, value in damage.items()}


def project(api, fit, drone, target, attrs):
    src = SimpleNamespace(item=fit, getRadius=lambda: attrs["carrierRadiusMeters"])
    tgt = SimpleNamespace(getRadius=lambda: target["radiusMeters"])
    surface = target["rangeMeters"] + src.getRadius() - attrs["droneRadiusMeters"]
    angular = api._calcAngularSpeed(0, 0, attrs["droneRadiusMeters"], surface,
        target["transverseSpeedMetersPerSecond"], 90, tgt.getRadius())
    chance = api._calcTurretChanceToHit(0, 0, attrs["droneRadiusMeters"], attrs["optimalMeters"],
        attrs["falloffMeters"], attrs["trackingRadPerSecond"], attrs["signatureResolutionMeters"], surface,
        target["transverseSpeedMetersPerSecond"], 90, tgt.getRadius(), target["signatureRadiusMeters"])
    mean = api.getDroneMult(drone, src, tgt, 0, 0, target["rangeMeters"],
        target["transverseSpeedMetersPerSecond"], 90, target["signatureRadiusMeters"])
    raw_stack = channels([getattr(drone.getVolley(), key) for key in ("em", "thermal", "kinetic", "explosive")])
    rate_stack = channels([getattr(drone.getDps(), key) for key in ("em", "thermal", "kinetic", "explosive")])
    stack = dict(unconditionedShot=raw_stack, unconditionedHpPerSecond=rate_stack,
        expectedShot=scale(raw_stack, mean), expectedHpPerSecond=scale(rate_stack, mean))
    return dict(geometry=dict(droneSurfaceRangeMeters=surface,
        centreDistanceMeters=attrs["droneRadiusMeters"] + surface + tgt.getRadius(),
        angularSpeedRadPerSecond=angular), rangeFactor=api.calculateRangeFactor(attrs["optimalMeters"],
            attrs["falloffMeters"], surface, restrictedRange=False),
        trackingFactor=api._calcTrackingFactor(attrs["trackingRadPerSecond"], attrs["signatureResolutionMeters"],
            angular, target["signatureRadiusMeters"]), hitProbability=chance, meanDamageMultiplier=mean,
        selectedStack=stack, perUnit={key: scale(value, 1 / drone.amountActive) for key, value in stack.items()})


def capture(args):
    lock, _ = bootstrap(args.pyfa, args.db, args.sde)
    api = native(args.pyfa)
    sources = {path: hashlib.sha256((args.pyfa / path).read_bytes()).hexdigest() for path in (
        "graphs/data/fitDamageStats/calc/application.py", "eos/saveddata/drone.py", "eos/calc.py", "service/const.py")}
    result = dict(generator="unchanged-pyfa-native-sentry-application", revision=REVISION,
        sourceArchiveSha256=PYFA_SHA, dataBuild=lock["buildNumber"], dataSourceSha256=lock["sha256"],
        sources=sources, nativeFunctions=FUNCTIONS, inMemorySettingsAdapter=SETTINGS, samples=[])
    configs = [(type_id, 5, False, 1) for type_id in (23525, 23559, 23561, 23563, 28209, 28211, 28213, 28215)]
    configs += [(23561, 0, False, 5), (28211, 5, True, 5)]
    conditions = (("near-zero-transverse", 500, 0, 400, 250), ("far", 150000, 100, 400, 250),
        ("high-transverse", 5000, 1200, 40, 35), ("small-signature", 30000, 200, 5, 10),
        ("large-signature", 30000, 200, 1000, 500))
    for type_id, level, enhanced, count in configs:
        name, request, fit, drone = fitted(type_id, level, enhanced, count)
        attrs = {key: drone.getModifiedItemAttr(attr) for key, attr in (
            ("trackingRadPerSecond", "trackingSpeed"), ("signatureResolutionMeters", "optimalSigRadius"),
            ("optimalMeters", "maxRange"), ("falloffMeters", "falloff"), ("damageMultiplier", "damageMultiplier"),
            ("droneRadiusMeters", "radius"), ("maxVelocityMetersPerSecond", "maxVelocity"),
            ("bandwidthMbitPerSecond", "droneBandwidthUsed"))}
        attrs.update(cycleSeconds=drone.cycleTime / 1000, carrierRadiusMeters=fit.ship.getModifiedItemAttr("radius"),
            maxActiveDrones=fit.extraAttributes["maxActiveDrones"],
            hullBandwidthMbitPerSecond=fit.ship.getModifiedItemAttr("droneBandwidth"),
            rawDamage=channels([drone.getModifiedItemAttr(key + "Damage") or 0
                for key in ("em", "thermal", "kinetic", "explosive")]))
        if attrs["maxVelocityMetersPerSecond"] > 1:
            raise ValueError("Not the pinned stationary sentry branch")
        for label, distance, transverse, signature, radius in conditions:
            target = dict(signatureRadiusMeters=signature, rangeMeters=distance,
                transverseSpeedMetersPerSecond=transverse, radiusMeters=radius)
            result["samples"].append(dict(id=name + "-" + label, request=dict(schemaVersion="sentry-application-v1",
                fit=request, dronePath="drone:0", target=target), attributes=attrs,
                **project(api, fit, drone, target, attrs)))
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
    print(f"Captured {len(result['samples'])} genuine fitted native sentry controls; no previous answers changed")


if __name__ == "__main__":
    main()
