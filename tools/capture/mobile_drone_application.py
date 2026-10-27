"""New-only native mobile-drone graph controls; readonly gamedata, in-memory saveddata.

Reuse the verified bootstrap and unchanged AST function call graph from the sentry collector.
Graph modes, explicit speeds and angles are inputs, not simulated drone pursuit or orbit.
Only this new fixture is written (exclusive creation); earlier answers are never recaptured.
"""
import argparse
import hashlib
import json
from pathlib import Path
from types import SimpleNamespace
import zipfile

from pyfa_source_audit import PYFA_SHA
from sentry_application import FUNCTIONS, channels, fitted, native, scale
from turret_application import REVISION, ROOT, bootstrap

FIXTURE = ROOT / "tests/fixtures/mobile-drone-application-v1/pyfa.json"
TYPES = (1201, 2173, 2175, 2183, 2185, 2193, 2195, 2203, 2205, 2436, 2444, 2446,
         2454, 2456, 2464, 2466, 2476, 2478, 2486, 2488, 15508, 15510, 21638, 21640)


def declarations(sde):
    with zipfile.ZipFile(sde) as archive:
        types = {row["_key"]: row for row in map(json.loads, archive.open("types.jsonl"))
                 if row["_key"] in TYPES}
        dogma = {row["_key"]: row for row in map(json.loads, archive.open("typeDogma.jsonl"))
                 if row["_key"] in TYPES}
        attack = next(row for row in map(json.loads, archive.open("dogmaEffects.jsonl")) if row["_key"] == 10)
    rows = []
    for type_id in TYPES:
        own = types[type_id]
        definition = dogma[type_id]
        attrs = {a["attributeID"]: a["value"] for a in definition["dogmaAttributes"]}
        defaults = [e["effectID"] for e in definition["dogmaEffects"] if e.get("isDefault")]
        skills = [int(attrs[a]) for a in (182, 183, 184, 1285, 1289, 1290) if a in attrs]
        if not own["published"] or own["groupID"] != 100 or defaults != [10] or attrs[37] <= 1:
            raise ValueError("Unexpected mobile drone declaration")
        if not set(skills).intersection((24241, 33699, 3441)):
            raise ValueError("Missing conventional size skill")
        rows.append(dict(typeId=type_id, name=own["name"]["en"], groupId=100, published=True,
            requiredSkills=skills, dogma=definition))
    return dict(types=rows, attackEffect=attack)


def project(api, fit, drone, target, motion, mode, attrs):
    from service.const import GraphDpsDroneMode
    api.GraphSettings.getInstance()["mobileDroneMode"] = getattr(GraphDpsDroneMode, mode)
    src = SimpleNamespace(item=fit, getRadius=lambda: attrs["carrierRadiusMeters"])
    tgt = SimpleNamespace(getRadius=lambda: target["radiusMeters"])
    speed = attrs["maxVelocityMetersPerSecond"]
    catch = mode == "followTarget" or mode == "auto" and speed >= target["speedMetersPerSecond"]
    geometry = None
    range_factor = tracking_factor = None
    chance = 1
    if not catch:
        surface = target["rangeMeters"] + src.getRadius() - attrs["droneRadiusMeters"]
        effective = min(motion["speedMetersPerSecond"], speed)
        angular = api._calcAngularSpeed(effective, motion["angleDegrees"], attrs["droneRadiusMeters"],
            surface, target["speedMetersPerSecond"], target["angleDegrees"], tgt.getRadius())
        chance = api._calcTurretChanceToHit(effective, motion["angleDegrees"], attrs["droneRadiusMeters"],
            attrs["optimalMeters"], attrs["falloffMeters"], attrs["trackingRadPerSecond"],
            attrs["signatureResolutionMeters"], surface, target["speedMetersPerSecond"],
            target["angleDegrees"], tgt.getRadius(), target["signatureRadiusMeters"])
        geometry = dict(droneSurfaceRangeMeters=surface, centreDistanceMeters=attrs["droneRadiusMeters"]
            + surface + tgt.getRadius(), effectiveDroneSpeedMetersPerSecond=effective,
            angularSpeedRadPerSecond=angular)
        range_factor = api.calculateRangeFactor(attrs["optimalMeters"], attrs["falloffMeters"],
            surface, restrictedRange=False)
        tracking_factor = api._calcTrackingFactor(attrs["trackingRadPerSecond"],
            attrs["signatureResolutionMeters"], angular, target["signatureRadiusMeters"])
    mean = api.getDroneMult(drone, src, tgt, motion["speedMetersPerSecond"], motion["angleDegrees"],
        target["rangeMeters"], target["speedMetersPerSecond"], target["angleDegrees"], target["signatureRadiusMeters"])
    shot = channels([getattr(drone.getVolley(), key) for key in ("em", "thermal", "kinetic", "explosive")])
    rate = channels([getattr(drone.getDps(), key) for key in ("em", "thermal", "kinetic", "explosive")])
    stack = dict(unconditionedShot=shot, unconditionedHpPerSecond=rate,
        expectedShot=scale(shot, mean), expectedHpPerSecond=scale(rate, mean))
    return dict(branch="catchUpAssumption" if catch else "carrierCentreTracking", geometry=geometry,
        rangeFactor=range_factor, trackingFactor=tracking_factor, hitProbability=chance, meanDamageMultiplier=mean,
        selectedStack=stack, perUnit={key: scale(value, 1 / drone.amountActive) for key, value in stack.items()})


def capture(args):
    lock, _ = bootstrap(args.pyfa, args.db, args.sde)
    api = native(args.pyfa)
    sources = {path: hashlib.sha256((args.pyfa / path).read_bytes()).hexdigest() for path in (
        "graphs/data/fitDamageStats/calc/application.py", "eos/saveddata/drone.py", "eos/calc.py", "service/const.py")}
    result = dict(generator="unchanged-pyfa-native-mobile-drone-application", revision=REVISION,
        sourceArchiveSha256=PYFA_SHA, dataBuild=lock["buildNumber"], dataSourceSha256=lock["sha256"],
        sources=sources, nativeFunctions=FUNCTIONS, declarations=declarations(args.sde),
        inMemorySettingsAdapter=dict(ignoreDCR=True, ignoreLockRange=True, mobileDroneMode="request.graphMode"),
        allocationAuthority="existing-engine-fit-order-policy; native-controls-use-admitted-effective-counts",
        samples=[])
    configs = [(t, 5, False, 1, "Dominix") for t in TYPES]
    configs += [(2454, 0, False, 5, "Dominix"), (2446, 5, True, 5, "Dominix"),
                (2446, 5, False, 3, "Vexor")]
    for type_id, level, enhanced, count, hull in configs:
        name, request, fit, drone = fitted(type_id, level, enhanced, count)
        if hull != "Dominix":
            import eos.db
            from eos.saveddata.ship import Ship
            fit.ship = Ship(eos.db.getItem(hull))
            request["hullTypeId"] = fit.ship.item.ID
            fit.calculateModifiedAttributes()
        name = name.replace("sentry", "mobile") + "-" + hull.lower()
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
        speed = attrs["maxVelocityMetersPerSecond"]
        conditions = (
            ("auto-slower-far", "auto", 150000, speed / 2, 90, 0, 0, 40),
            ("auto-equal", "auto", 5000, speed, 90, speed * 2, 90, 40),
            ("auto-faster", "auto", 5000, speed * 2, 90, speed / 2, 270, 40),
            ("attacker-radial", "followAttacker", 1000, speed / 2, 0, 0, 0, 40),
            ("attacker-cancel", "followAttacker", 5000, speed, 90, speed * 2, 90, 40),
            ("attacker-small-far", "followAttacker", 30000, speed * 2, 270, speed, 90, 5),
            ("target-faster-far", "followTarget", 150000, speed * 2, 90, 0, 0, 5))
        for label, mode, distance, target_speed, target_angle, atk_speed, atk_angle, signature in conditions:
            target = dict(signatureRadiusMeters=signature, rangeMeters=distance, speedMetersPerSecond=target_speed,
                angleDegrees=target_angle, radiusMeters=35)
            motion = dict(speedMetersPerSecond=atk_speed, angleDegrees=atk_angle)
            result["samples"].append(dict(id=name + "-" + label, request=dict(
                schemaVersion="mobile-drone-application-v1", fit=request, dronePath="drone:0", graphMode=mode,
                attacker=motion, target=target), attributes=attrs,
                **project(api, fit, drone, target, motion, mode, attrs)))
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
    print(f"Captured {len(result['samples'])} new native mobile-drone controls; previous answers unchanged")


if __name__ == "__main__":
    main()
