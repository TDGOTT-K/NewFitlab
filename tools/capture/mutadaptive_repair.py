"""#567: pinned effect7166 census and genuine fitted-source controls, not runtime spool delivery.

Use the Pyfa venv Python with --sde/--pyfa/--db. --capture generates this batch only;
otherwise audit sources and replay Pyfa dispatch against retained dual-reference controls.
"""
import argparse
import ast
import contextlib
import hashlib
import io
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile
import json

from pyfa_source_audit import PYFA_SHA, verify
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

BEARERS = (49770, 49771, 49772, 49773, 49774)
PARAMS = (6, 73, 84, 54, 2044, 2796, 2797)
DIRECTORY = "mutadaptive-repair-source"


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = (table(n) for n in
            ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    assert effects[7166] == {
        "_key": 7166, "disallowAutoRepeat": False, "dischargeAttributeID": 6, "distribution": 2,
        "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "guid": "effects.TriglavianBeam,effects.AttackMode", "isAssistance": True, "isOffensive": False,
        "isWarpSafe": False, "name": "ShipModuleRemoteArmorMutadaptiveRepairer", "propulsionChance": True,
        "published": True, "rangeAttributeID": 54, "rangeChance": False, "resistanceAttributeID": 2116}
    assert sorted(t for t, d in dogma.items() if any(e["effectID"] == 7166
                  for e in d.get("dogmaEffects", []))) == list(BEARERS)
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 2018
        assert groups[2018]["categoryID"] == 7 and not types[tid].get("isDynamicType", False)
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 7166} for e in (12, 16, 3200, 7166)]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert all(a in attrs for a in PARAMS) and attrs[2044] == 0
        assert (attrs[2796], attrs[2797]) == ((0.12, 1.8) if tid == 49774 else (0.1, 1.5))
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    bonuses = {str(k): e for k, e in effects.items()
               if any(m.get("groupID") == 2018 for m in e.get("modifierInfo", []))}
    assert set(bonuses) == {str(i) for i in range(7168, 7174)}
    verify(args.pyfa)
    source = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    handler = next(n for n in ast.parse(source).body if isinstance(n, ast.ClassDef) and n.name == "Effect7166")
    frozen = {}
    for file in ("EveFitting.cs", "EveRepairs.cs", "EveMutadaptiveRepair.cs"):
        content = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
            f"{COMMIT}:src/NEngine.Core/Dogma/{file}"])
        frozen[file] = hashlib.sha256(content).hexdigest()
    return types, {"sdeSha256": lock["sha256"], "pyfaArchiveSha256": PYFA_SHA, "legacyCommit": COMMIT,
        "effect": effects[7166], "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
        "mutationMappings": [], "independentGroupModifiers": bonuses, "legacySourceSha256": frozen,
        "pyfaHandler": ast.get_source_segment(source, handler)}


def inputs(types):
    for hull, tid in [("Rodiva", t) for t in BEARERS] + [("Zarmazd", 49773)]:
        for state in (("online", "active", "overload") if tid == 49773 else ("online", "active")):
            name = f"inventory-mutadaptive-{hull.lower()}-{tid}-{state}"
            yield {"id": name, "source": "issue #567 fitted source only; no recipient or runtime ramp",
                "eft": f"[{hull}, Mutadaptive source]\n{types[tid]['name']['en']}", "skills": "all5",
                "states": {"high:0": state}}


def observed(pyfa, case, sde):
    from eos.effects import Effect7166
    calls = []

    def trace(frame, event, _):
        if event == "call" and frame.f_code is Effect7166.handler.__code__:
            calls.append(list(frame.f_locals["context"]))

    sys.setprofile(trace)
    try:
        fit, entities, _ = pyfa.parse_fit(case, sde)
    finally:
        sys.setprofile(None)
    assert not fit._armorRr and not fit._armorRrPreSpool and not fit._armorRrFullSpool
    module = entities["high:0"]
    ids = {a.name: a.ID for a in module.item.attributes.values()}
    attributes = pyfa.export_attrs(module.itemModifiedAttributes, ids)
    return {"input": case, "handlerContexts": calls,
        "sourceAttributes": {str(a): attributes[str(a)] for a in PARAMS}}


def proof(original):
    return {"staticCoverageComplete": original["staticCoverageComplete"],
        "errors": original["errors"], "warnings": original["warnings"],
        "coverage": [e for e in original["coverage"] if e["effectId"] == 7166],
        "repairs": original["repairs"], "attributes": {k: v for k, v in original["attributes"].items()
            if k.startswith("module.eft-2/")}}


def capture(args, cases, pyfa):
    for case in cases:
        save(ROOT / f"cases/fits/{case['id']}.json", case)
    selected = [a for c in cases for a in ("--case", c["id"])]
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *selected]
    assert pyfa.main() == 0
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="mutadaptive-") as tmp:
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
            ref = read(Path(tmp) / f"{name}.json")
            save(ROOT / f"cases/ref/legacy/{name}.json", ref)
            save(ROOT / f"cases/ref/legacy/{DIRECTORY}/{name}.json", {
                "generator": ref["generator"], "input": read(raw / name / "fit-all5.json"),
                "analysis": proof(read(raw / name / "sde-fit.json"))})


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
        assert len(analysis["coverage"]) == 1
        assert analysis["coverage"][0]["status"] == "outside_static_projection"
        assert not any(s["effectId"] == 7166 for v in analysis["attributes"].values() for s in v["steps"])
        for aid in PARAMS:
            value = control["sourceAttributes"][str(aid)]
            assert value == analysis["attributes"][f"module.eft-2/{aid}"]["value"]
            assert all(ref["items"]["high:0"][str(aid)] == value for ref in refs.values())
        repair = analysis["repairs"]["eft-2"]
        assert repair["effectId"] == 7166 and repair["active"] == (state != "online")
        assert repair["payload"]["amount"] == control["sourceAttributes"]["84"]
        assert repair["spool"]["baseProjection"] == "initial_unspooled"
        if state == "active":
            for source, ref in refs.items():
                online = read(ROOT / f"cases/ref/{source}/{name.removesuffix('active')}online.json")
                assert all(online["items"]["high:0"][str(a)] == ref["items"]["high:0"][str(a)] for a in PARAMS)
        print(name, "source controls agree; runtime/spool delivery not certified")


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
