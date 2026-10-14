"""#578: shipScan census and genuine paired static-source captures, not scanning results.

Run with the pinned Pyfa venv and --sde/--pyfa/--db. --capture writes this batch only;
otherwise reproduce Pyfa dispatch and validate retained references and legacy source traces.
"""
import argparse
import hashlib
import json
import math
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile

from pyfa_source_audit import verify
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

PUBLISHED = (443, 1855, 6527)
BEARERS = (443, 1855, 6525, 6527, 6529, 6531, 12604)


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = map(table, (
            "dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    assert effects[46] == {
        "_key": 46, "disallowAutoRepeat": False, "dischargeAttributeID": 6, "durationAttributeID": 73,
        "effectCategoryID": 2, "electronicChance": False, "falloffAttributeID": 510, "guid": "effects.ShipScan",
        "isAssistance": False, "isOffensive": False, "isWarpSafe": False, "name": "shipScan",
        "propulsionChance": False, "published": False, "rangeAttributeID": 125, "rangeChance": False}
    assert tuple(sorted(t for t, d in dogma.items() if any(e["effectID"] == 46
                 for e in d.get("dogmaEffects", [])))) == BEARERS
    assert tuple(t for t in BEARERS if types[t]["published"]) == PUBLISHED
    for tid in BEARERS:
        assert types[tid]["groupID"] == 48 and groups[48]["categoryID"] == 7
        assert types[tid]["description"]["en"] == (
            "Scans the target ship and provides a tactical analysis of its capabilities. "
            "The further it goes beyond scan range, the more inaccurate its results will be.")
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 46} for e in (13, 16, 46)]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert all(attrs[a] > 0 for a in (6, 73, 125, 510)) and attrs[182] == 3426
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    modifiers = {k: e["modifierInfo"] for k, e in effects.items()
                 if any(m.get("groupID") == 48 or m.get("skillTypeID") == 3426
                        or m.get("modifiedAttributeID") in (125, 510) for m in e.get("modifierInfo", []))}
    assert modifiers == {744: [{"domain": "shipID", "func": "LocationRequiredSkillModifier",
                               "modifiedAttributeID": 73, "modifyingAttributeID": 308,
                               "operation": 6, "skillTypeID": 3426}]}
    assert sorted(t for t, d in dogma.items() if any(e["effectID"] == 744
                  for e in d.get("dogmaEffects", []))) == [
                      3551, 26104, 26362, 31310, 31312, 31314, 31316, 31318, 31320]
    hashes = {}
    for name in ("EveStaticUtilityActivation.cs", "EveFitting.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/Dogma/{name}"])
        hashes[name] = hashlib.sha256(source).hexdigest()
    verify(args.pyfa)
    print("Complete46 census:", BEARERS, "published:", PUBLISHED, "independent modifier:", modifiers)
    return types, hashes


def inputs(types):
    variants = [(str(t), t, "all5", "") for t in PUBLISHED] + [
        ("survey3", 1855, {"default": 5, "levels": {"3551": 3}}, ""),
        ("rig", 1855, "all5", "\nSmall Signal Focusing Kit I")]
    for name, tid, skills, rig in variants:
        for state in ("online", "active"):
            yield {"id": f"ship-scan-{name}-{state}",
                   "source": "#578 effect46 fitted-source control; no recipient or scan result",
                   "eft": f"[Rifter, Ship scan source control]\n{types[tid]['name']['en']}{rig}",
                   "skills": skills, "states": {"med:0": state}}


def capture(args, cases, hashes):
    batch = [part for case in cases for part in ("--case", case["id"])]
    for case in cases:
        save(ROOT / f"cases/fits/{case['id']}.json", case)
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    with tempfile.TemporaryDirectory(prefix="ship-scan-pyfa-") as staging:
        pyfa.ROOT = Path(staging)
        for case in cases:
            save(pyfa.ROOT / f"cases/fits/{case['id']}.json", case)
        sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *batch]
        assert pyfa.main() == 0
        for case in cases:
            shutil.copyfile(pyfa.ROOT / f"cases/ref/pyfa/{case['id']}.json",
                            ROOT / f"cases/ref/pyfa/{case['id']}.json")
    with tempfile.TemporaryDirectory(prefix="ship-scan-legacy-") as output:
        command = [sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                   "--legacy-root", str(args.legacy_root), "--output", output, "--workers", "2", *batch]
        if args.reuse_capture:
            command += ["--reuse-capture", str(args.reuse_capture)]
        result = subprocess.run(command, check=True, stdout=subprocess.PIPE, encoding="utf-8")
        print(result.stdout)
        raw = Path(re.search(r"Raw capture: (.+)", result.stdout)[1].strip())
        generator = read(raw / "capture.json")["generator"]
        assert not read(raw / "failures.json")
        for case in cases:
            cid = case["id"]
            shutil.copyfile(Path(output) / f"{cid}.json", ROOT / f"cases/ref/legacy/{cid}.json")
            original = raw / cid / "sde-fit.json"
            analysis = read(original)
            attributes = {k: v for k, v in analysis["attributes"].items() if k.startswith("module.eft-2/")}
            pending = [d for a in attributes.values() for d in a["dependencies"]]
            while pending:
                key = pending.pop()
                if key not in attributes:
                    attributes[key] = analysis["attributes"][key]
                    pending.extend(attributes[key]["dependencies"])
            save(ROOT / f"cases/ref/legacy/ship-scan-source/{cid}.json", {
                "generator": generator, "sourceHashes": hashes,
                "rawSha256": hashlib.sha256(original.read_bytes()).hexdigest(),
                "input": read(raw / cid / "fit-all5.json"), "attributes": attributes,
                "coverage": [c for c in analysis["coverage"] if c["effectId"] == 46],
                "staticCoverageComplete": analysis["staticCoverageComplete"],
                "errors": analysis["errors"], "warnings": analysis["warnings"],
                "capacitorContributions": analysis["capacitorContributions"]})


def validate(args, cases, hashes):
    tolerance = read(ROOT / "cases/tolerance.json")["default"]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.effects import BaseEffect, Effect46
    assert Effect46.handler is BaseEffect.handler and Effect46.type == "active"
    for tid in BEARERS:
        item = eos.db.getItem(tid)
        if tid not in PUBLISHED:
            assert item is None  # Native Pyfa database excludes these unpublished types.
            continue
        effect = item.effects["shipScan"]
        assert effect.handler is BaseEffect.handler and effect.type == ("active",)
    pairs = {}
    for case in cases:
        cid = case["id"]
        assert read(ROOT / f"cases/fits/{cid}.json") == case
        active = case["states"]["med:0"] == "active"
        calls = []

        def profile(frame, event, arg):
            if event == "call" and frame.f_code is BaseEffect.handler.__code__:
                if frame.f_locals["kwargs"]["effect"].ID == 46:
                    calls.append(list(frame.f_locals["context"]))

        previous = sys.getprofile()
        try:
            sys.setprofile(profile)
            fit, paths, _ = pyfa.parse_fit(case, args.sde)
        finally:
            sys.setprofile(previous)
        assert calls == ([["module"]] if active else [])
        module = paths["med:0"]
        assert len(fit.modules) == (2 if "-rig-" in cid else 1)
        assert all(m.fits(fit) for m in fit.modules) and not fit.ignoreRestrictions
        ids = {a.name: a.ID for a in module.item.attributes.values()}
        refs = {s: read(ROOT / f"cases/ref/{s}/{cid}.json") for s in ("pyfa", "legacy")}
        assert pyfa.export_attrs(module.itemModifiedAttributes, ids) == refs["pyfa"]["items"]["med:0"]
        for source, ref in refs.items():
            assert not ref.get("dataMismatch") and not ref.get("comparisonExclusions")
            assert ref["generator"]["data"] == "3503375"
            assert ref["generator"]["version"] == (COMMIT if source == "legacy" else "v2.68.0")
            pairs.setdefault((source, cid.rsplit("-", 1)[0]), []).append(ref)
        p, l = (refs[s]["items"]["med:0"] for s in ("pyfa", "legacy"))
        # Cross-reference static values use the existing case tolerance, not bitwise arithmetic ordering.
        assert all(math.isclose(p[k], l[k], rel_tol=tolerance, abs_tol=0) for k in p.keys() & l.keys())
        proof = read(ROOT / f"cases/ref/legacy/ship-scan-source/{cid}.json")
        assert proof["generator"] == refs["legacy"]["generator"] and proof["sourceHashes"] == hashes
        assert proof["staticCoverageComplete"] and not proof["errors"] and not proof["warnings"]
        native, = (m for m in proof["input"]["items"] if m["id"] == "eft-2")
        assert native["typeId"] == module.item.ID and native["online"] and native["active"] == active
        assert not native["overheated"] and native["mutation"] is None and native["chargeTypeId"] is None
        coverage, = proof["coverage"]
        assert coverage["status"] == ("outside_static_projection" if active else "inactive_state")
        if active:
            assert "static-utility-activation-v7" in coverage["reason"]
        steps = set()
        for key, attribute in proof["attributes"].items():
            steps.update(s["effectId"] for s in attribute["steps"])
            assert all(d in proof["attributes"] for d in attribute["dependencies"])
            if key.startswith("module.eft-2/"):
                assert attribute["value"] == l[key.rsplit("/", 1)[1]]
        assert 46 not in steps and 744 in steps
        cycle = proof["attributes"]["module.eft-2/73"]
        assert set(cycle["dependencies"]) == ({"skill.3551/308", "module.eft-3/308"}
                                               if "-rig-" in cid else {"skill.3551/308"})
        assert proof["input"]["skills"]["3551"] == (3 if "-survey3-" in cid else 5)
        assert proof["input"]["shipTypeId"] == fit.ship.item.ID
        assert len(proof["capacitorContributions"]) == int(active)
        if active:
            contribution, = proof["capacitorContributions"]
            assert contribution["effectId"] == 46 and contribution["state"] == "available"
            assert set(contribution["attributeKeys"]) == {"module.eft-2/6", "module.eft-2/73"}
        print(cid, "genuine dispatch and fitted source verified", {k: p[k] for k in ("6", "73", "125", "510")})
    for (source, cid), (online, active) in pairs.items():
        for path, attrs in online["items"].items():
            changed = active["items"][path]
            assert all(changed[k] == v for k, v in attrs.items()), (cid, path)
            assert set(changed) - set(attrs) <= ({"763"} if source == "legacy" and path == "med:0" else set())
        assert online["stats"] == active["stats"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--reuse-capture", type=Path)
    args = parser.parse_args()
    types, hashes = audit(args)
    cases = list(inputs(types))
    if args.capture:
        capture(args, cases, hashes)
    validate(args, cases, hashes)


if __name__ == "__main__":
    main()
