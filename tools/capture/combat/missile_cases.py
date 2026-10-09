"""#147's cited analytic C3 cases; genuine Pyfa range tuples are captured, never recomputed as references.

Run with the Pyfa venv after setup.ps1. --validate reproduces all inputs, answers and range API captures.
No NEngine executable is called. Synthetic boundary fixtures are explicitly labelled separately.
"""
import argparse
import hashlib
import importlib.util
import json
import math
from pathlib import Path
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[3]
PYFA = ROOT / "tools/capture/pyfa"
sys.path.insert(0, str(PYFA))
spec = importlib.util.spec_from_file_location("c3_pyfa", PYFA / "capture.py")
capture = importlib.util.module_from_spec(spec)
spec.loader.exec_module(capture)
COMMIT = "075d5c4585b48de6401cb52f74c679c6f994cf19"
SOURCES = [
    "https://github.com/TDGOTT-K/NewFitlab/issues/147#issuecomment-6073938996",
    "https://github.com/TDGOTT-K/NewFitlab/issues/147#issuecomment-6078180121",
    f"https://github.com/pyfa-org/Pyfa/blob/{COMMIT}/eos/saveddata/module.py#L327-L371",
    f"https://github.com/pyfa-org/Pyfa/blob/{COMMIT}/graphs/data/fitApplicationProfile/calc/launcher.py#L32-L62",
    "https://wiki.eveuniversity.org/index.php?title=Missile_mechanics&oldid=224314",
]
EVENTS = ["Activated", "ActivationFailed", "AmmunitionConsumed", "WeaponSampled", "TurretResolved",
          "ReloadStarted", "ReloadCompleted", "RepairScheduled", "RepairApplied", "RepairCancelled",
          "DamageRequested", "DamageAdjusted", "LayeredDamageResolved", "MissileLaunched", "MissileAdvanced",
          "MissileImpacted", "MissileExpired", "MissileApplicationResolved"]


def verify_source(source):
    archive = ROOT / ".tools/pyfa-v2.68.0.zip"
    expected = "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
    if hashlib.sha256(archive.read_bytes()).hexdigest() != expected:
        raise ValueError("Pinned Pyfa source archive differs")
    with zipfile.ZipFile(archive) as zipped:
        for name in zipped.namelist():
            if name.endswith(".py"):
                path = source / name.removeprefix("Pyfa-2.68.0/")
                if path.read_bytes() != zipped.read(name):
                    raise ValueError(f"Modified Pyfa source: {path}")
    return expected


def canonical(value):
    return json.dumps(value, sort_keys=True, separators=(",", ":")).encode()


def digest(value):
    return hashlib.sha256(canonical(value)).hexdigest()


def sample(seed):
    identity = {"domain": "missile-lifetime-v1", "seed": seed, "source": "alpha",
                "ability": "launcher", "target": "zeta", "ordinal": 1}
    word = int.from_bytes(hashlib.sha256(canonical(identity)).digest()[:8], "big")
    return (word >> 11) / 2**53


def fitted(eft):
    fit, paths, _ = capture.parse_fit({"eft": eft, "skills": "all5", "states": {"high:0": "active"}})
    m = paths["high:0"]
    # In-memory captures do not flush saveddata; bind the same owner relationship used by GUI persistence.
    m.owner = fit
    names = {"maxVelocity": "maxVelocity", "flightSeconds": "explosionDelay", "mass": "mass",
             "agility": "agility", "explosionRadius": "aoeCloudSize", "explosionVelocity": "aoeVelocity",
             "reductionFactor": "aoeDamageReductionFactor"}
    p = {key: float(m.getModifiedChargeAttr(attr)) for key, attr in names.items()}
    p["flightSeconds"] /= 1000
    p["launchRadius"] = float(fit.ship.getModifiedItemAttr("radius"))
    # The answer is the upstream API's actual tuple, not our hand formula.
    ranges = list(m.missileMaxRangeData)
    raw = {"version": COMMIT, "api": "Module.missileMaxRangeData", "eft": eft,
           "skills": "all5", "parameters": p, "tuple": ranges,
           "sourceSha256": capture.LOCK["sha256"],
           "sourceArchiveSha256": "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"}
    return p, ranges, raw


def ship(identity, x, signature, speed):
    profile = {"em": 1, "explosive": 1, "kinetic": 1, "thermal": 1}
    def layer(capacity):
        return {"capacity": capacity, "hitpoints": capacity, "resonances": profile}
    result = {"id": identity, "team": identity, "position": {"x": x, "y": 0, "z": 0},
              "velocity": {"x": speed, "y": 0, "z": 0}, "signatureRadius": signature,
              "lockRange": 1000000, "damageTakenMultiplier": 1, "capacitorCapacity": 0,
              "capacitorRechargeSeconds": 100, "capacitor": 0, "shieldRechargeSeconds": 100,
              "shield": layer(0), "armor": layer(0), "hull": layer(1000),
              "lockedTargets": ["zeta"] if identity == "alpha" else [], "modules": []}
    if speed:
        result.update(motionEft="[Rifter, C3 constant-speed target]\n", motionThrust={"x": 1, "y": 0, "z": 0})
    return result


def scenario(name, p, x, signature, speed, seed=17):
    source = ship("alpha", 0, 100, 0)
    source["modules"] = [{"id": "launcher", "kind": "missile", "active": True, "target": "zeta",
                          "damage": 100, "cycleUs": 60000000, "range": 1000000, "capacitorCost": 0,
                          "profile": {"em": 0, "explosive": 0, "kinetic": 1, "thermal": 0},
                          "ammo": 1, "ammoPerActivation": 1, "reloadCapacity": 1, "reloadDurationUs": 1000000,
                          "missile": p}]
    return {"schemaVersion": 3, "id": "combat-missile-" + name, "group": "C3 " + name,
            "ruleset": "eve-sde-3503375-combat-slice-v1", "partition": 0,
            "input": {"seed": seed, "ships": [source, ship("zeta", x, signature, speed)]},
            "observeAtUs": [i * 1000000 for i in range(math.ceil(p["flightSeconds"]) + 2)], "sources": SOURCES}


def answers(case, ranges):
    """Independent 1D analytic worksheet: full initial charge, one launch, no recharge or layer overflow.

    Constant-speed target x(t)=x0+vt. Integrate v_max*t/a until a, then coast. At each whole second subtract
    previous integral, pursue the post-motion target, and check signature contact before expiry.
    Explosion formula is min(1,S/E,(EV*S/(E*V))**DRF), sampled at the genuine flight result's impact tick.
    """
    target = case["input"]["ships"][1]
    p = case["input"]["ships"][0]["modules"][0]["missile"]
    draw = sample(case["input"]["seed"])
    lifetime = math.floor(p["flightSeconds"]) + (draw < p["flightSeconds"] % 1)
    acceleration = min(p["flightSeconds"], p["mass"] * p["agility"] / 1e6)
    def integral(t):
        return p["maxVelocity"] * (t * t / (2 * acceleration) if t < acceleration else t - acceleration / 2)
    velocity, signature = target["velocity"]["x"], target["signatureRadius"]
    x, speed, factor, damage, impacts, expiries, ticks = 0, 0, 0, 0, 0, 0, 0
    live, stats = True, {}
    for time in case["observeAtUs"]:
        t = time // 1000000
        if live and (t > 0 or lifetime == 0):
            ticks += 1
            target_x = target["position"]["x"] + velocity * t
            x = min(target_x, x + integral(t) - integral(max(0, t - 1)))
            speed = p["maxVelocity"] * min(1, t / acceleration)
            if target_x - x <= signature:
                factor = min(1, signature / p["explosionRadius"])
                if velocity:
                    factor = min(factor, (p["explosionVelocity"] * signature
                                         / (p["explosionRadius"] * velocity)) ** p["reductionFactor"])
                damage, impacts, live = 100 * factor, 1, False
            elif t >= lifetime:
                expiries, live = 1, False
        counts = {"Activated": 1, "AmmunitionConsumed": 1, "WeaponSampled": 1, "MissileLaunched": 1,
                  "MissileAdvanced": ticks, "MissileImpacted": impacts, "MissileExpired": expiries,
                  "MissileApplicationResolved": impacts, "DamageRequested": impacts,
                  "DamageAdjusted": impacts, "LayeredDamageResolved": impacts}
        for kind in EVENTS:
            stats[f"{time}/events/{kind}"] = counts.get(kind, 0)
        for identity in ("alpha", "zeta"):
            for field in ("shield", "armor", "hull", "capacitor"):
                stats[f"{time}/ships/{identity}/{field}"] = (
                    1000 - (damage if identity == "zeta" else 0) if field == "hull" else 0)
        prefix = f"{time}/modules/alpha/launcher/"
        stats.update({prefix + "activations": 1, prefix + "ammo": 0, prefix + "readyAtUs": 60000000})
        observed = {"x": x, "y": 0, "z": 0, "speed": speed, "sample": draw, "lifetimeUs": lifetime * 1000000,
                    "signature": signature if impacts else 0, "targetSpeed": velocity if impacts else 0,
                    "factor": factor, "damage": damage, "impacts": impacts, "expiries": expiries, "flying": int(live),
                    "rangeLower": ranges[0], "rangeHigher": ranges[1], "rangeHigherChance": ranges[2]}
        stats.update({prefix + "missile/" + key: value for key, value in observed.items()})
    return stats


def formula_range(p):
    time = p["flightSeconds"] + p["launchRadius"] / p["maxVelocity"]
    def distance(t):
        return max(0, p["maxVelocity"] * (t - min(t, p["mass"] * p["agility"] / 1e6) / 2)
                   - p["launchRadius"])
    return [distance(math.floor(time)), distance(math.ceil(time)), time % 1]


def write(path, value, validate):
    if validate:
        if json.loads(path.read_text(encoding="utf-8")) != value:
            raise ValueError(f"C3 capture changed: {path}")
    else:
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--sde", type=Path, default=capture.DEFAULT_SDE)
    parser.add_argument("--validate", action="store_true")
    args = parser.parse_args()
    verify_source(args.pyfa)
    capture.bootstrap(args.pyfa, False, args.sde)
    target_fit, _, _ = capture.parse_fit({"eft": "[Rifter, target]\n", "skills": "all5"})
    fast = float(target_fit.maxSpeed)
    torpedo, torpedo_range, torpedo_raw = fitted("[Raven, C3]\nTorpedo Launcher I, Scourge Torpedo\n")
    light, light_range, light_raw = fitted("[Kestrel, C3]\nLight Missile Launcher I, Scourge Light Missile\n")
    batch = []
    for size, signature in (("small", 25), ("large", 1000)):
        for label, speed in (("slow", 0), ("fast", fast)):
            batch.append((scenario(size + "-" + label, torpedo, 6000, signature, speed), torpedo_range, torpedo_raw))
    batch.append((scenario("light-expiry", light, 300000, 25, 0), light_range, light_raw))
    boundary = {"maxVelocity": 1000, "flightSeconds": 2, "mass": 1000000, "agility": 1,
                "explosionRadius": 100, "explosionVelocity": 100, "reductionFactor": 1, "launchRadius": 0}
    for label, x, p, seed in (("contact-at-expiry", 1600, boundary, 17),
                              ("expiry-before-contact", 1601, boundary, 17),
                              ("acceleration", 5000, dict(boundary, flightSeconds=4, agility=3), 17)):
        batch.append((scenario(label, p, x, 100, 0, seed), formula_range(p), None))
    fractional = dict(boundary, flightSeconds=2.25, agility=3)
    for label, upper in (("quantized-down", False), ("quantized-up", True)):
        seed = next(i for i in range(100) if (sample(i) < 0.25) == upper)
        batch.append((scenario(label, fractional, 5000, 100, 0, seed), formula_range(fractional), None))
    for case, ranges, raw in batch:
        stats = answers(case, ranges)
        evidence = {"kind": "fitted-charge" if raw else "synthetic-boundary", "rangeCapture": raw,
                    "input": case["input"], "observeAtUs": case["observeAtUs"],
                    "worksheet": "1D linear acceleration integral; x_target=x0+v*t; one charge; hull-only damage",
                    "sources": SOURCES, "stats": stats}
        reference = {"case": case["id"], "generator": {"tool": "formula", "version": "user-decision-147-v1",
                     "data": "3503375", "adapter": "tools/capture/combat/missile_cases.py",
                     "scenarioSha256": digest(case), "evidenceSha256": digest(evidence)}, "items": {}, "stats": stats}
        write(ROOT / f"cases/combat/{case['id']}.json", case, args.validate)
        write(ROOT / f"cases/ref/formula/{case['id']}.json", reference, args.validate)
        write(ROOT / f"cases/ref/formula/missile-raw/{case['id']}.json", evidence, args.validate)
        print(f"{case['id']}: {len(stats)} independent observations; {evidence['kind']}")


if __name__ == "__main__":
    main()
