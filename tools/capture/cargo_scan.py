"""#570: cargoScan census and genuine paired static-source captures, not scanning results.

Run with the pinned Pyfa venv and --sde/--pyfa/--db. --capture writes this batch only;
otherwise reproduce Pyfa dispatch and validate retained references and legacy source traces.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile

from pyfa_source_audit import verify
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

PUBLISHED = (442, 2038, 6131, 6135)
BEARERS = (442, 2038, 6129, 6131, 6133, 6135)


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = map(table, (
            "dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    assert effects[47] == {
        "_key": 47, "disallowAutoRepeat": False, "dischargeAttributeID": 6, "durationAttributeID": 73,
        "effectCategoryID": 2, "electronicChance": False, "guid": "effects.CargoScan",
        "isAssistance": False, "isOffensive": False, "isWarpSafe": False, "name": "cargoScan",
        "propulsionChance": False, "published": False, "rangeAttributeID": 126, "rangeChance": False}
    assert tuple(sorted(t for t, d in dogma.items() if any(e["effectID"] == 47
                 for e in d.get("dogmaEffects", [])))) == BEARERS
    assert tuple(t for t in BEARERS if types[t]["published"]) == PUBLISHED
    for tid in BEARERS:
        assert types[tid]["groupID"] == 47 and groups[47]["categoryID"] == 7
        assert types[tid]["description"]["en"] == "Scans the cargo hold of another ship."
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 47} for e in (13, 16, 47)]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert all(attrs[a] > 0 for a in (6, 73, 126)) and attrs[182] == 3426
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    modifiers = {k: e["modifierInfo"] for k, e in effects.items()
                 if any(m.get("groupID") == 47 for m in e.get("modifierInfo", []))}
    assert modifiers == {3493: [{"domain": "shipID", "func": "LocationGroupModifier", "groupID": 47,
                                "modifiedAttributeID": 126, "modifyingAttributeID": 1235, "operation": 6}]}
    hashes = {}
    for name in ("EveStaticUtilityActivation.cs", "EveFitting.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/Dogma/{name}"])
        hashes[name] = hashlib.sha256(source).hexdigest()
    verify(args.pyfa)
    print("Complete47 census:", BEARERS, "published:", PUBLISHED, "independent modifier:", modifiers)
    return types, hashes


def inputs(types):
    for hull, tid in [("Rifter", t) for t in PUBLISHED] + [("Rorqual", 2038)]:
        for state in ("online", "active"):
            yield {"id": f"cargo-scan-{hull.lower()}-{tid}-{state}",
                   "source": "#570 effect47 fitted-source control; no recipient or scan result",
                   "eft": f"[{hull}, Cargo scan source control]\n{types[tid]['name']['en']}",
                   "skills": "all5", "states": {"med:0": state}}


def capture(args, cases, hashes):
    batch = [part for case in cases for part in ("--case", case["id"])]
    for case in cases:
        save(ROOT / f"cases/fits/{case['id']}.json", case)
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    with tempfile.TemporaryDirectory(prefix="cargo-scan-pyfa-") as staging:
        pyfa.ROOT = Path(staging)
        for case in cases:
            save(pyfa.ROOT / f"cases/fits/{case['id']}.json", case)
        sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *batch]
        assert pyfa.main() == 0
        for case in cases:
            shutil.copyfile(pyfa.ROOT / f"cases/ref/pyfa/{case['id']}.json",
                            ROOT / f"cases/ref/pyfa/{case['id']}.json")
    with tempfile.TemporaryDirectory(prefix="cargo-scan-legacy-") as output:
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
            save(ROOT / f"cases/ref/legacy/cargo-scan-source/{cid}.json", {
                "generator": generator, "sourceHashes": hashes,
                "rawSha256": hashlib.sha256(original.read_bytes()).hexdigest(),
                "input": read(raw / cid / "fit-all5.json"), "attributes": attributes,
                "coverage": [c for c in analysis["coverage"] if c["effectId"] == 47],
                "staticCoverageComplete": analysis["staticCoverageComplete"],
                "errors": analysis["errors"], "warnings": analysis["warnings"],
                "capacitorContributions": analysis["capacitorContributions"]})


def validate(args, cases, hashes):
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.effects import BaseEffect, Effect47
    assert Effect47.handler is BaseEffect.handler and Effect47.type == "active"
    for tid in BEARERS:
        item = eos.db.getItem(tid)
        if tid not in PUBLISHED:
            assert item is None  # Native Pyfa database excludes these unpublished types.
            continue
        effect = item.effects["cargoScan"]
        assert effect.handler is BaseEffect.handler and effect.type == ("active",)
    pairs = {}
    for case in cases:
        cid = case["id"]
        assert read(ROOT / f"cases/fits/{cid}.json") == case
        active = case["states"]["med:0"] == "active"
        calls = []

        def profile(frame, event, arg):
            if event == "call" and frame.f_code is BaseEffect.handler.__code__:
                if frame.f_locals["kwargs"]["effect"].ID == 47:
                    calls.append(list(frame.f_locals["context"]))

        previous = sys.getprofile()
        try:
            sys.setprofile(profile)
            fit, paths, _ = pyfa.parse_fit(case, args.sde)
        finally:
            sys.setprofile(previous)
        assert calls == ([["module"]] if active else [])
        module = paths["med:0"]
        assert len(fit.modules) == 1 and module.fits(fit) and not fit.ignoreRestrictions
        ids = {a.name: a.ID for a in module.item.attributes.values()}
        refs = {s: read(ROOT / f"cases/ref/{s}/{cid}.json") for s in ("pyfa", "legacy")}
        assert pyfa.export_attrs(module.itemModifiedAttributes, ids) == refs["pyfa"]["items"]["med:0"]
        for source, ref in refs.items():
            assert not ref.get("dataMismatch") and not ref.get("comparisonExclusions")
            assert ref["generator"]["data"] == "3503375"
            assert ref["generator"]["version"] == (COMMIT if source == "legacy" else "v2.68.0")
            pairs.setdefault((source, cid.rsplit("-", 1)[0]), []).append(ref)
        p, l = (refs[s]["items"]["med:0"] for s in ("pyfa", "legacy"))
        assert all(p[k] == l[k] for k in p.keys() & l.keys())
        proof = read(ROOT / f"cases/ref/legacy/cargo-scan-source/{cid}.json")
        assert proof["generator"] == refs["legacy"]["generator"] and proof["sourceHashes"] == hashes
        assert proof["staticCoverageComplete"] and not proof["errors"] and not proof["warnings"]
        native, = proof["input"]["items"]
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
        assert 47 not in steps and 744 in steps and (3493 in steps) == (fit.ship.item.ID == 28352)
        assert proof["input"]["shipTypeId"] == fit.ship.item.ID
        assert len(proof["capacitorContributions"]) == int(active)
        if active:
            contribution, = proof["capacitorContributions"]
            assert contribution["effectId"] == 47 and contribution["state"] == "available"
            assert set(contribution["attributeKeys"]) == {"module.eft-2/6", "module.eft-2/73"}
        print(cid, "genuine dispatch and fitted source verified", {k: p[k] for k in ("6", "73", "126")})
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
