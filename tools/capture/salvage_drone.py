"""#579: complete effect5163 census and genuine bay/deployed fitted-source controls.

Run in the pinned Pyfa venv with --sde/--pyfa/--db; --capture writes only this batch.
Without --capture, reproduce Pyfa evaluation and verify retained legacy source traces.
No salvage outcomes, probability, target eligibility or lifecycle are calculated here.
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

BEARERS = (32787, 44274, 55760, 55761)
PUBLISHED = (32787, 55760, 55761)
SOURCE = "salvage-drone-source"


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = map(table, (
            "dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    assert effects[5163] == {
        "_key": 5163, "disallowAutoRepeat": False, "dischargeAttributeID": 6, "durationAttributeID": 73,
        "effectCategoryID": 2, "electronicChance": False, "guid": "effects.Salvaging",
        "isAssistance": False, "isOffensive": False, "isWarpSafe": True, "name": "salvageDroneEffect",
        "propulsionChance": False, "published": True, "rangeAttributeID": 54, "rangeChance": False}
    assert tuple(sorted(t for t, d in dogma.items() if any(e["effectID"] == 5163
                 for e in d.get("dogmaEffects", [])))) == BEARERS
    assert tuple(t for t in BEARERS if types[t]["published"]) == PUBLISHED
    for tid in BEARERS:
        assert types[tid]["groupID"] == 1159 and groups[1159]["categoryID"] == 18
        assert dogma[tid]["dogmaEffects"] == [{"effectID": 5163, "isDefault": True}]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert 6 not in attrs and all(attrs[a] > 0 for a in (73, 54, 902, 1272))
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    verify(args.pyfa)
    assert "class Effect5163(" not in (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    hashes = {}
    for name in ("EveFitting.cs", "EveUtilityDrones.cs", "EveCollectionDroneInputs.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/Dogma/{name}"])
        hashes[name] = hashlib.sha256(source).hexdigest()
    print("Complete5163 census:", BEARERS, "published:", PUBLISHED, "mutation mappings: none")
    return types, hashes


def inputs(types):
    for tid in PUBLISHED:
        for state in ("bay", "deployed"):
            yield {"id": f"salvage-drone-{tid}-{state}",
                   "source": "#579 effect5163 fitted-source control; no salvage outcome or lifecycle",
                   "eft": f"[Vexor, Salvage source control]\n{types[tid]['name']['en']} x1",
                   "skills": "all5", "droneActive": {"drone:0": int(state == "deployed")}}


def capture(args, cases, hashes):
    batch = [part for case in cases for part in ("--case", case["id"])]
    for case in cases:
        save(ROOT / f"cases/fits/{case['id']}.json", case)
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    with tempfile.TemporaryDirectory(prefix="salvage-drone-pyfa-") as staging:
        pyfa.ROOT = Path(staging)
        for case in cases:
            save(pyfa.ROOT / f"cases/fits/{case['id']}.json", case)
        sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *batch]
        assert pyfa.main() == 0
        for case in cases:
            shutil.copyfile(pyfa.ROOT / f"cases/ref/pyfa/{case['id']}.json",
                            ROOT / f"cases/ref/pyfa/{case['id']}.json")
    with tempfile.TemporaryDirectory(prefix="salvage-drone-legacy-") as output:
        command = [sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                   "--legacy-root", str(args.legacy_root), "--output", output, "--workers", "2", *batch]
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
            attributes = {k: v for k, v in analysis["attributes"].items() if k.startswith("drone.")}
            pending = [d for a in attributes.values() for d in a["dependencies"]]
            while pending:
                key = pending.pop()
                if key not in attributes:
                    attributes[key] = analysis["attributes"][key]
                    pending.extend(attributes[key]["dependencies"])
            save(ROOT / f"cases/ref/legacy/{SOURCE}/{cid}.json", {
                "generator": generator, "sourceHashes": hashes,
                "rawSha256": hashlib.sha256(original.read_bytes()).hexdigest(),
                "input": read(raw / cid / "fit-all5.json"), "attributes": attributes,
                "coverage": [c for c in analysis["coverage"] if c["effectId"] == 5163],
                "staticCoverageComplete": analysis["staticCoverageComplete"],
                "errors": analysis["errors"], "warnings": analysis["warnings"],
                "utilityDrones": analysis["utilityDrones"], "droneEntities": analysis["droneEntities"]})


def validate(args, cases, hashes):
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.effects import BaseEffect
    assert eos.db.getItem(44274) is None  # Unpublished QA bearer is census-only, not a fabricated reference.
    pairs = {}
    for case in cases:
        cid = case["id"]
        assert read(ROOT / f"cases/fits/{cid}.json") == case
        calls = []

        def profile(frame, event, arg):
            if event == "call" and frame.f_code is BaseEffect.handler.__code__:
                if frame.f_locals["kwargs"]["effect"].ID == 5163:
                    calls.append(list(frame.f_locals["context"]))

        previous = sys.getprofile()
        try:
            sys.setprofile(profile)
            fit, paths, _ = pyfa.parse_fit(case, args.sde)
        finally:
            sys.setprofile(previous)
        drone = paths["drone:0"]
        effect = drone.item.effects["salvageDroneEffect"]
        assert effect.handler is BaseEffect.handler and effect.type is None and calls == []
        assert drone.amount == 1 and drone.amountActive == case["droneActive"]["drone:0"]
        assert not fit.ignoreRestrictions and len(fit.drones) == 1
        assert fit.ship.getModifiedItemAttr("droneCapacity") >= drone.getModifiedItemAttr("volume")
        assert fit.ship.getModifiedItemAttr("droneBandwidth") >= drone.getModifiedItemAttr("droneBandwidthUsed")
        ids = {a.name: a.ID for a in drone.item.attributes.values()}
        refs = {s: read(ROOT / f"cases/ref/{s}/{cid}.json") for s in ("pyfa", "legacy")}
        assert pyfa.export_attrs(drone.itemModifiedAttributes, ids) == refs["pyfa"]["items"]["drone:0"]
        for source, ref in refs.items():
            assert not ref.get("dataMismatch") and not ref.get("comparisonExclusions")
            assert ref["generator"]["data"] == "3503375"
            assert ref["generator"]["version"] == (COMMIT if source == "legacy" else "v2.68.0")
            pairs.setdefault((source, drone.item.ID), []).append(ref["items"]["drone:0"])
        p, l = (refs[s]["items"]["drone:0"] for s in ("pyfa", "legacy"))
        assert all(math.isclose(p[k], l[k], rel_tol=1e-9) for k in p.keys() & l.keys())
        proof = read(ROOT / f"cases/ref/legacy/{SOURCE}/{cid}.json")
        assert proof["generator"] == refs["legacy"]["generator"] and proof["sourceHashes"] == hashes
        assert proof["staticCoverageComplete"] and not proof["errors"] and not proof["warnings"]
        assert proof["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
        native, = proof["input"]["drones"]
        assert native["typeId"] == drone.item.ID and native["deployed"] == bool(drone.amountActive)
        coverage, = proof["coverage"]
        assert coverage["status"] == "outside_static_projection"
        utility, = proof["utilityDrones"].values()
        entity, = proof["droneEntities"].values()
        assert utility["effectId"] == 5163 and utility["role"] == entity["role"] == "salvage"
        assert utility["targetApplicationState"] == "unsupported" and entity["deployed"] == native["deployed"]
        assert utility["cycleSeconds"] == l["73"] / 1000 and utility["rangeMeters"] == l["54"]
        steps = set()
        for key, attribute in proof["attributes"].items():
            steps.update(s["effectId"] for s in attribute["steps"])
            assert all(d in proof["attributes"] for d in attribute["dependencies"])
            if key.startswith("drone."):
                assert attribute["value"] == l[key.rsplit("/", 1)[1]]
        assert 5163 not in steps and 5168 in steps and (8104 in steps) == (drone.item.ID == 55760)
        print(cid, "source verified; Pyfa5163 fallback not dispatched", {k: l[k] for k in ("73", "54", "902")})
    for pair in pairs.values():
        assert pair[0] == pair[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    types, hashes = audit(args)
    cases = list(inputs(types))
    if args.capture:
        capture(args, cases, hashes)
    validate(args, cases, hashes)


if __name__ == "__main__":
    main()
