"""#573: effect6652 fitted-source census and genuine controls; no recipient/runtime certification.

Run with the Pyfa venv Python and --sde/--pyfa/--db. --capture generates only this batch;
otherwise replay owned-context dispatch and validate the retained dual-reference sources.
"""
import argparse
import ast
import contextlib
import hashlib
import io
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

from pyfa_source_audit import PYFA_SHA, verify
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

BEARERS = (41480, 41481, 41482, 41483)
PARAMS = (6, 68, 73, 54, 2044, 56, 128, 1795)
DIRECTORY = "ancillary-remote-shield-source"


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = (table(n) for n in
            ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    assert effects[6652] == {
        "_key": 6652, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "falloffAttributeID": 2044, "guid": "effects.ShieldTransfer", "isAssistance": True,
        "isOffensive": False, "isWarpSafe": False, "name": "shipModuleAncillaryRemoteShieldBooster",
        "propulsionChance": False, "published": False, "rangeAttributeID": 54,
        "rangeChance": False, "resistanceAttributeID": 2116}
    assert sorted(t for t, d in dogma.items() if any(e["effectID"] == 6652
                  for e in d.get("dogmaEffects", []))) == list(BEARERS)
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1697
        assert groups[1697]["categoryID"] == 7 and not types[tid].get("isDynamicType", False)
        expected = (12, 16, 3201, 6652, 6953) if tid == 41481 else (12, 16, 3201, 6652)
        assert dogma[tid]["dogmaEffects"] == [{"effectID": e, "isDefault": e == 6652} for e in expected]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert all(a in attrs for a in PARAMS) and attrs[604] == 87 and attrs[56] == 1
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    bonuses = {str(k): e for k, e in effects.items()
               if any(m.get("groupID") == 1697 for m in e.get("modifierInfo", []))}
    assert set(bonuses) == {"2134", "6368", "6955"}
    verify(args.pyfa)
    source = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    handlers = {n.name: ast.get_source_segment(source, n) for n in ast.parse(source).body
                if isinstance(n, ast.ClassDef) and n.name in ("Effect6652", "Effect804")}
    frozen = {}
    for file in ("EveFitting.cs", "EveRepairs.cs", "EveAncillaryRepairs.cs"):
        content = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
            f"{COMMIT}:src/NEngine.Core/Dogma/{file}"])
        frozen[file] = hashlib.sha256(content).hexdigest()
    charges = (263, 264, 11283, 41489)
    return types, {"sdeSha256": lock["sha256"], "pyfaArchiveSha256": PYFA_SHA, "legacyCommit": COMMIT,
        "effect": effects[6652], "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
        "mutationMappings": [], "independentGroupModifiers": bonuses, "chargeEffect": effects[804],
        "charges": {str(t): {"type": types[t], "dogma": dogma[t]} for t in charges},
        "legacySourceSha256": frozen, "pyfaHandlers": handlers}


def inputs(types):
    for tid, hull, charge in zip(BEARERS, ("Bantam", "Osprey", "Basilisk", "Minokawa"),
                                 (263, 264, 11283, 41489)):
        for loaded in (False, True):
            states = ("online", "active", "overload") if tid == 41482 and loaded else ("online", "active")
            for state in states:
                name = f"inventory-ancillary-shield-{tid}-{'loaded' if loaded else 'empty'}-{state}"
                module = types[tid]["name"]["en"]
                if loaded:
                    module += ", " + types[charge]["name"]["en"]
                yield {"id": name, "source": "issue #573 fitted source only; no recipient/payment/reload/timing",
                    "eft": f"[{hull}, Ancillary remote shield source]\n{module}", "skills": "all5",
                    "states": {"high:0": state}}


def observed(pyfa, case, sde):
    from eos.effects import Effect6652
    calls = []

    def trace(frame, event, _):
        if event == "call" and frame.f_code is Effect6652.handler.__code__:
            calls.append(list(frame.f_locals["context"]))

    sys.setprofile(trace)
    try:
        fit, entities, _ = pyfa.parse_fit(case, sde)
    finally:
        sys.setprofile(None)
    assert not fit._shieldRr
    module = entities["high:0"]
    ids = {a.name: a.ID for a in module.item.attributes.values()}
    attributes = pyfa.export_attrs(module.itemModifiedAttributes, ids)
    return {"input": case, "handlerContexts": calls, "recipientShieldReadouts": fit._shieldRr,
        "sourceAttributes": {str(a): attributes[str(a)] for a in PARAMS}}


def capture(args, cases, pyfa):
    for case in cases:
        save(ROOT / f"cases/fits/{case['id']}.json", case)
    selected = [a for c in cases for a in ("--case", c["id"])]
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *selected]
    assert pyfa.main() == 0
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="ancillary-shield-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", *selected]
        if args.legacy_reuse:
            sys.argv.extend(["--reuse-capture", str(args.legacy_reuse)])
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue())
        raw = Path(next(line.removeprefix("Raw capture: ") for line in log.getvalue().splitlines()
                        if line.startswith("Raw capture: ")))
        assert not read(raw / "failures.json"), f"Missing genuine legacy controls: {raw}"
        for case in cases:
            name = case["id"]
            ref, original = read(Path(tmp) / f"{name}.json"), read(raw / name / "sde-fit.json")
            proof = {k: original[k] for k in ("staticCoverageComplete", "errors", "warnings", "repairs")}
            proof["coverage"] = [e for e in original["coverage"] if e["effectId"] in (6652, 804)]
            proof["attributes"] = {k: v for k, v in original["attributes"].items()
                                   if k.startswith(("module.eft-2/", "charge.eft-2/"))}
            save(ROOT / f"cases/ref/legacy/{name}.json", ref)
            save(ROOT / f"cases/ref/legacy/{DIRECTORY}/{name}.json", {"generator": ref["generator"],
                "input": read(raw / name / "fit-all5.json"), "analysis": proof})


def validate(args, cases, pyfa):
    for case in cases:
        name, state = case["id"], case["states"]["high:0"]
        assert read(ROOT / f"cases/fits/{name}.json") == case
        control = observed(pyfa, case, args.sde)
        assert control["handlerContexts"] == ([] if state == "online" else [["module"]])
        path = ROOT / f"cases/ref/pyfa/{DIRECTORY}/{name}.json"
        if args.capture:
            save(path, control)
        assert read(path) == control
        refs = {s: read(ROOT / f"cases/ref/{s}/{name}.json") for s in ("pyfa", "legacy")}
        for source, ref in refs.items():
            assert not ref.get("dataMismatch") and not ref.get("comparisonExclusions")
            assert ref["generator"]["data"] == "3503375"
            assert ref["generator"]["version"] == (COMMIT if source == "legacy" else "v2.68.0")
            assert all(ref["stats"][f"repair.{layer}_hp_s"] == 0 for layer in ("armor", "shield"))
        receipt = read(ROOT / f"cases/ref/legacy/{DIRECTORY}/{name}.json")
        assert receipt["generator"] == refs["legacy"]["generator"]
        analysis = receipt["analysis"]
        assert analysis["staticCoverageComplete"] and not analysis["errors"] and not analysis["warnings"]
        coverage = [e for e in analysis["coverage"] if e["effectId"] == 6652]
        assert len(coverage) == 1 and coverage[0]["status"] == "outside_static_projection"
        assert not any(s["effectId"] == 6652 for v in analysis["attributes"].values() for s in v["steps"])
        for aid in PARAMS:
            value = control["sourceAttributes"][str(aid)]
            assert value == analysis["attributes"][f"module.eft-2/{aid}"]["value"]
            assert all(ref["items"]["high:0"][str(aid)] == value for ref in refs.values())
        repair = analysis["repairs"]["eft-2"]
        assert repair["effectId"] == 6652 and repair["active"] == (state != "online")
        assert repair["payload"]["amount"] == control["sourceAttributes"]["68"]
        loaded = "-loaded-" in name
        assert repair["ancillary"]["chargeState"] == (
            "selected_charge_reference" if loaded else "unfueled_reference")
        cost = analysis["attributes"]["module.eft-2/6"]
        assert (cost["value"] == 0) == loaded
        assert any(s["effectId"] == 804 for s in cost["steps"]) == loaded
        if loaded and "-41483-" in name:
            # Independent Minokawa12835 discrepancy is retained for #574, not repaired by6652 coverage.
            assert refs["pyfa"]["items"]["high:0/charge"]["67"] == 6400
            assert refs["legacy"]["items"]["high:0/charge"]["67"] == 3200
        if loaded and state != "overload":
            for source, ref in refs.items():
                empty = read(ROOT / f"cases/ref/{source}/{name.replace('-loaded-', '-empty-')}.json")
                assert all(empty["items"]["high:0"][str(a)] == ref["items"]["high:0"][str(a)]
                           for a in PARAMS if a != 6)
        if state == "active":
            for source, ref in refs.items():
                online = read(ROOT / f"cases/ref/{source}/{name.removesuffix('active')}online.json")
                assert all(online["items"]["high:0"][str(a)] == ref["items"]["high:0"][str(a)] for a in PARAMS)
        print(name, "source controls agree; ancillary/recipient runtime not certified")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--legacy-reuse", type=Path, help="Reuse fingerprint-verified frozen raw capture")
    args = parser.parse_args()
    types, evidence = audit(args)
    path = ROOT / f"cases/ref/legacy/{DIRECTORY}/audit.json"
    if args.capture:
        save(path, evidence)
    assert read(path) == evidence
    cases, pyfa = list(inputs(types)), collector("pyfa")
    pyfa.DB = args.db
    if args.capture:
        capture(args, cases, pyfa)
    else:
        pyfa.bootstrap(args.pyfa, False, args.sde)
    validate(args, cases, pyfa)


if __name__ == "__main__":
    main()
