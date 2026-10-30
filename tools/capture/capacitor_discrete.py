"""Capture genuine pinned Pyfa discrete results, reusing the own-usage request corpus.

Uses unchanged native Fit/Module APIs, shared source/SDE verification, a read-only existing
gamedata database and in-memory saveddata. No setup, general capture cleanup or deletion runs.
The exclusive output is a new fixture; --validate compares without changing existing captures.
"""
import argparse
import builtins
from contextlib import closing
from copy import deepcopy
import hashlib
import json
from pathlib import Path
import sqlite3
import sys
import types

from pyfa_source_audit import PYFA_SHA, verify

ROOT = Path(__file__).resolve().parents[2]
REVISION = "075d5c4585b48de6401cb52f74c679c6f994cf19"
FIXTURE = ROOT / "tests/fixtures/capacitor-discrete-v1/pyfa.json"


def cases(shield=False):
    corpus = json.loads((ROOT / "tests/fixtures/capacitor-usage-v1/pyfa.json").read_text(encoding="utf-8"))
    requests = {row["id"]: row["request"] for row in corpus["samples"]}
    if shield:
        for name, level, state in (("shield-0", 0, "active"), ("shield-5", 5, "active"),
                                   ("shield-overload", 5, "overload"), ("shield-online", 5, "online")):
            request = deepcopy(requests[f"propulsion-{level}"])
            request["modules"][0].update(typeId=399, state=state)  # Small Shield Booster II, native item lookup.
            yield name, request, True
        return
    for name in ("repair-0", "repair-5", "propulsion-0", "propulsion-5", "repair-overload",
                 "propulsion-overload", "empty", "nos", "injector", "transmitter", "laser-active"):
        yield name, deepcopy(requests[name]), name not in {"nos", "injector", "transmitter", "laser-active"}
    for family in ("repair", "propulsion"):
        request = deepcopy(requests[family + "-5"])
        request["modules"][0]["state"] = "online"
        yield family + "-online", request, True
        request = deepcopy(requests[family + "-5"])
        request["modules"].append(dict(request["modules"][0], index=1))
        yield family + "-pair", request, True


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
    return LOCK


def native_fit(name, request):
    import eos.db
    from eos.const import FittingModuleState
    from eos.saveddata.character import Character
    from eos.saveddata.fit import Fit
    from eos.saveddata.module import Module
    from eos.saveddata.ship import Ship
    fit = Fit(Ship(eos.db.getItem(request["hullTypeId"])), name)
    profile = request["skills"]
    fit.character = Character(name, profile["defaultLevel"])
    for skill, level in profile["levels"].items():
        fit.character.getSkill(int(skill)).setLevel(level, ignoreRestrict=True)
    states = {"offline": FittingModuleState.OFFLINE, "online": FittingModuleState.ONLINE,
              "active": FittingModuleState.ACTIVE, "overload": FittingModuleState.OVERHEATED}
    paths = {}
    for row in request["modules"]:
        module = Module(eos.db.getItem(row["typeId"]))
        module.state = states[row["state"]]
        if not module.isValidState(module.state):
            raise ValueError("Invalid native module state")
        if row.get("chargeTypeId") is not None:
            charge = eos.db.getItem(row["chargeTypeId"])
            if not module.isValidCharge(charge):
                raise ValueError("Invalid native module charge")
            module.charge = charge
        fit.modules.append(module)
        if module not in fit.modules:
            raise ValueError("Native module collection rejected the source")
        paths[f"{row['rack']}:{row['index']}"] = module
    fit.factorReload = False
    fit.calculateModifiedAttributes()
    # Native calculation resets module overrides; apply the same policy as the usage collector afterward.
    for module in paths.values():
        module.forceReload = False
    return fit, paths


def capture(args):
    lock = bootstrap(args.pyfa, args.db, args.sde)
    sources = {path: hashlib.sha256((args.pyfa / path).read_bytes()).hexdigest()
               for path in ("eos/capSim.py", "eos/saveddata/fit.py", "eos/saveddata/module.py")}
    result = {"generator": "unchanged-pyfa-native-discrete-capacitor", "revision": REVISION,
              "sourceArchiveSha256": PYFA_SHA, "sources": sources, "dataBuild": lock["buildNumber"],
              "dataSourceSha256": lock["sha256"], "horizonMilliseconds": 21600000,
              "factorReload": False, "samples": []}
    for name, request, supported in cases(args.shield):
        fit, paths = native_fit(name, request)
        modules = [{"path": path, "finalCapacitorNeed": module.getModifiedItemAttr("capacitorNeed"),
                    "rawCycleMilliseconds": module.rawCycleTime, "reloadMilliseconds": module.reloadTime,
                    "reactivationMilliseconds": module.reactivationDelay, "clipSize": module.numShots}
                   for path, module in paths.items()]
        native = None
        if supported:
            # Public classification and private driver telemetry both come from unchanged Pyfa.
            stable = bool(fit.capStable)
            state = float(fit.capState)
            sim = fit._Fit__runCapSim()
            native = {"modelStable": stable, "modelStablePercent": state if stable else None,
                      "depletionTimeSeconds": None if stable else state,
                      "termination": "emptyLoad" if sim is None else
                          "periodicReferenceConvergence" if sim.result_optimized_repeats else
                          "horizonReached" if stable else "unaffordablePulse",
                      "simulatedSeconds": sim.t / 1000 if sim is not None else 0,
                      "processedGroupPulses": sim.iterations if sim is not None else 0,
                      "lowWatermarkGj": sim.cap_stable_low if sim is not None else
                          fit.ship.getModifiedItemAttr("capacitorCapacity"),
                      "highWatermarkGj": sim.cap_stable_high if sim is not None else
                          fit.ship.getModifiedItemAttr("capacitorCapacity"),
                      "scheduledGroups": sorted({(row[1], row[2]) for row in sim.state}) if sim else []}
        sample = {"id": name, "request": request, "supported": supported,
                  "capacityGj": fit.ship.getModifiedItemAttr("capacitorCapacity"),
                  "rechargeMilliseconds": fit.ship.getModifiedItemAttr("rechargeRate"),
                  "modules": modules, "native": native}
        if args.curve:
            # New observations only: never rewrite the summary corpus or derive native time/amounts.
            # Keep the genuine terminal-clamped native point as evidence; comparison excludes it.
            sample["nativePostPaymentSamples"] = ([{"timeSeconds": t, "amountGj": amount}
                for t, amount in sim.saved_changes[:512]] if supported and sim is not None else [])
            sample["curveReferenceGaps"] = (["owner895RawCycle3824Versus3825"] if name == "repair-overload"
                                            else ["terminalNegativePaymentClamp"] if supported and not stable else [])
        result["samples"].append(sample)
    if args.curve:
        result["generator"] = "unchanged-pyfa-native-discrete-capacitor-curve"
        result["observationPolicy"] = "first512NativeSavedChangesNoInterpolation"
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--shield", action="store_true", help="Capture the separate local-shield control batch")
    parser.add_argument("--curve", action="store_true", help="Capture NEW saved_changes observations separately")
    args = parser.parse_args()
    result = capture(args)
    fixture = FIXTURE.with_name("pyfa-shield.json") if args.shield else FIXTURE
    if args.curve:
        fixture = fixture.parent.with_name("capacitor-discrete-v2") / fixture.name
    if args.validate:
        if json.loads(fixture.read_text(encoding="utf-8")) != result:
            raise ValueError("Retained native discrete capture differs from recapture")
    else:
        fixture.parent.mkdir(parents=True, exist_ok=True)
        with fixture.open("x", encoding="utf-8", newline="\n") as stream:
            stream.write(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n")
    print(f"{len(result['samples'])} genuine Pyfa profiles; excluded families have no adopted numeric oracle")


if __name__ == "__main__":
    main()
