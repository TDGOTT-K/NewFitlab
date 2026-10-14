"""#590: complete2757 census and genuine fitted-source online/active controls.

Run in the pinned Pyfa venv with --sde/--pyfa/--db. --capture writes only this batch;
otherwise reproduce Pyfa dispatch and validate retained frozen legacy source traces.
No salvage acquisition, probability, loot, wreck state or runtime lifecycle is evaluated.
"""
import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile

from pyfa_source_audit import verify
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

BEARERS = (25861, 26983, 30836, 74448)
PUBLISHED = (25861, 30836)
SOURCE = "salvaging-source"
SOURCES = ("Dogma/EveFitting.cs", "Dogma/EveStaticUtilityActivation.cs", "SalvageModules.cs",
           "Dogma/EveSalvageModules.cs")


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = map(table, (
            "dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    assert effects[2757] == {
        "_key": 2757, "disallowAutoRepeat": False, "dischargeAttributeID": 6, "durationAttributeID": 73,
        "effectCategoryID": 2, "electronicChance": False, "guid": "effects.Salvaging",
        "isAssistance": False, "isOffensive": False, "isWarpSafe": False, "name": "salvaging",
        "propulsionChance": False, "published": False, "rangeAttributeID": 54, "rangeChance": False}
    assert tuple(sorted(t for t, d in dogma.items() if any(e["effectID"] == 2757
                 for e in d.get("dogmaEffects", [])))) == BEARERS
    assert tuple(t for t in BEARERS if types[t]["published"]) == PUBLISHED
    for tid in BEARERS:
        assert types[tid]["groupID"] == 1122 and groups[1122]["categoryID"] == 7
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 2757} for e in (12, 16, 2757)]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert all(attrs[a] > 0 for a in (6, 73, 54, 902))
        assert (attrs.get(183) == 25863) == (tid != 26983)
        print("Bearer:", tid, types[tid]["name"]["en"], types[tid]["published"], dogma[tid])
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    independent = {k for k, e in effects.items() if any(m.get("skillTypeID") == 25863
                   or m.get("groupID") == 1122 for m in e.get("modifierInfo", []))}
    assert independent == {2794, 4667, 4801, 4817, 5036, 5045, 5048, 5051}
    verify(args.pyfa)
    hashes = {}
    for name in SOURCES:
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/{name}"])
        hashes[name] = hashlib.sha256(source).hexdigest()
    print("Complete2757:", effects[2757], "independent modifiers:", sorted(independent), "source hashes:", hashes)
    return types, hashes


def inputs(types):
    variants = [(str(t), t, "Rifter", "all5", "") for t in PUBLISHED] + [
        ("salvaging3", 25861, "Rifter", {"default": 5, "levels": {"25863": 3}}, ""),
        ("rig", 30836, "Rifter", "all5", "\nSmall Salvage Tackle I"),
        ("noctis", 30836, "Noctis", "all5", ""),
        ("heron", 30836, "Heron", "all5", "")]
    for name, tid, hull, skills, rig in variants:
        for state in ("online", "active"):
            yield {"id": f"salvaging-{name}-{state}",
                   "source": "#590 effect2757 fitted-source control; no wreck or salvage outcome",
                   "eft": f"[{hull}, Salvaging source control]\n{types[tid]['name']['en']}{rig}",
                   "skills": skills, "states": {"high:0": state}}


def capture(args, cases, hashes):
    batch = [part for case in cases for part in ("--case", case["id"])]
    for case in cases:
        save(ROOT / f"cases/fits/{case['id']}.json", case)
    if not args.reuse_capture:
        pyfa = collector("pyfa")
        pyfa.DB = args.db
        with tempfile.TemporaryDirectory(prefix="salvaging-pyfa-") as staging:
            pyfa.ROOT = Path(staging)
            for case in cases:
                save(pyfa.ROOT / f"cases/fits/{case['id']}.json", case)
            sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *batch]
            assert pyfa.main() == 0
            for case in cases:
                shutil.copyfile(pyfa.ROOT / f"cases/ref/pyfa/{case['id']}.json",
                                ROOT / f"cases/ref/pyfa/{case['id']}.json")
    with tempfile.TemporaryDirectory(prefix="salvaging-legacy-") as output:
        command = [sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                   "--legacy-root", str(args.legacy_root), "--output", output, "--workers", "2", *batch]
        if args.reuse_capture:
            prior = read(args.reuse_capture / "capture.json")
            assert not prior["failures"] and prior["successes"] == sorted(c["id"] for c in cases)
            for case in cases:
                directory = args.reuse_capture / case["id"]
                assert (directory / "source.eft").read_text(encoding="utf-8") == case["eft"]
                for name in ("sde-eft-import", "sde-fit", *[f"sde-fit-ehp-{d}" for d in (
                        "em", "thermal", "kinetic", "explosive")]):
                    assert (directory / f"{name}.json").is_file()
            # Recover only complete successful raw captures, never retry failed or absent numeric results.
            command += ["--reuse-capture", str(args.reuse_capture)]
        result = subprocess.run(command, check=True, stdout=subprocess.PIPE, encoding="utf-8",
                                env=dict(os.environ, PYTHONUTF8="1"))
        print(result.stdout)
        raw = Path(re.search(r"Raw capture: (.+)", result.stdout)[1].strip())
        generator = read(raw / "capture.json")["generator"]
        assert not read(raw / "failures.json")
        dll = (args.reuse_capture or raw) / "build/bin/NEngine.Cli/release/NEngine.Core.dll"
        assert hashlib.sha256(dll.read_bytes()).hexdigest() == generator["coreDllSha256"]
        for case in cases:
            cid = case["id"]
            shutil.copyfile(Path(output) / f"{cid}.json", ROOT / f"cases/ref/legacy/{cid}.json")
            original = raw / cid / "sde-fit.json"
            analysis = read(original)
            # Audit ALL raw traces before retaining source module/hull plus their dependency closure.
            assert not any(s["effectId"] == 2757 for a in analysis["attributes"].values() for s in a["steps"])
            attributes = {k: v for k, v in analysis["attributes"].items()
                          if k.startswith(("module.eft-2/", "ship/"))}
            pending = [d for a in attributes.values() for d in a["dependencies"]]
            while pending:
                key = pending.pop()
                if key not in attributes:
                    attributes[key] = analysis["attributes"][key]
                    pending.extend(attributes[key]["dependencies"])
            save(ROOT / f"cases/ref/legacy/{SOURCE}/{cid}.json", {
                "generator": generator, "sourceHashes": hashes,
                "rawSha256": hashlib.sha256(original.read_bytes()).hexdigest(),
                "input": read(original.parent / "fit-all5.json"), "attributes": attributes,
                "coverage": [c for c in analysis["coverage"] if c["effectId"] == 2757],
                "staticCoverageComplete": analysis["staticCoverageComplete"],
                "errors": analysis["errors"], "warnings": analysis["warnings"],
                "capacitorContributions": analysis["capacitorContributions"]})


def validate(args, cases, hashes):
    tolerance = read(ROOT / "cases/tolerance.json")["default"]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.gamedata import AttributeInfo
    from eos.effects import BaseEffect, Effect2757
    ids = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    assert Effect2757.handler is BaseEffect.handler and Effect2757.type == "active"
    # Civilian is an actual native DB record despite being unpublished; QA is absent, not forced in.
    assert eos.db.getItem(74448) is None
    for tid in (25861, 26983, 30836):
        effect = eos.db.getItem(tid).effects["salvaging"]
        assert effect.handler is BaseEffect.handler and effect.type == ("active",)
    pairs = {}
    for case in cases:
        cid = case["id"]
        assert read(ROOT / f"cases/fits/{cid}.json") == case
        active = case["states"]["high:0"] == "active"
        calls = []

        def profile(frame, event, arg):
            if event == "call" and frame.f_code is BaseEffect.handler.__code__:
                if frame.f_locals["kwargs"]["effect"].ID == 2757:
                    calls.append([frame.f_locals["module"].item.ID, list(frame.f_locals["context"])])

        previous = sys.getprofile()
        try:
            sys.setprofile(profile)
            fit, paths, _ = pyfa.parse_fit(case, args.sde)
        finally:
            sys.setprofile(previous)
        module = paths["high:0"]
        assert calls == ([[module.item.ID, ["module"]]] if active else [])
        assert all(m.fits(fit) for m in fit.modules) and not fit.ignoreRestrictions
        assert len(fit.modules) == (2 if "-rig-" in cid else 1)
        refs = {s: read(ROOT / f"cases/ref/{s}/{cid}.json") for s in ("pyfa", "legacy")}
        for path in ("ship", "high:0"):
            entity = paths[path]
            assert pyfa.export_attrs(entity.itemModifiedAttributes, ids) == refs["pyfa"]["items"][path]
        for source, ref in refs.items():
            assert not ref.get("dataMismatch") and not ref.get("comparisonExclusions")
            assert ref["generator"]["data"] == "3503375"
            assert ref["generator"]["version"] == (COMMIT if source == "legacy" else "v2.68.0")
            pairs.setdefault((source, cid.rsplit("-", 1)[0]), []).append(ref)
        p, l = (refs[s]["items"]["high:0"] for s in ("pyfa", "legacy"))
        assert all(math.isclose(p[k], l[k], rel_tol=tolerance) for k in p.keys() & l.keys())
        proof = read(ROOT / f"cases/ref/legacy/{SOURCE}/{cid}.json")
        assert proof["generator"] == refs["legacy"]["generator"] and proof["sourceHashes"] == hashes
        assert proof["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
        assert proof["staticCoverageComplete"] and not proof["warnings"]
        if "-salvaging3-" in cid:
            diagnostic, = proof["errors"]  # Preserve the All5 dependent-skill diagnostic; do not force qualification.
            assert diagnostic == {
                "code": "SKILL_REQUIRED", "message": "skill.57164 requires 25863 level 4.",
                "instanceId": "skill.57164", "details": {
                    "fieldPath": "/skills/25863", "typeId": 57164, "instanceId": "skill.57164",
                    "resourceId": "skill_level", "used": 3, "limit": 4, "skillTypeId": 25863,
                    "dependencies": ["skill.57164", "skill.25863"]}}
        else:
            assert not proof["errors"]
        native, = (m for m in proof["input"]["items"] if m["id"] == "eft-2")
        assert native["typeId"] == module.item.ID and native["online"] and native["active"] == active
        assert not native["overheated"] and native["mutation"] is None and native["chargeTypeId"] is None
        assert proof["input"]["shipTypeId"] == fit.ship.item.ID
        assert proof["input"]["skills"]["25863"] == (3 if "-salvaging3-" in cid else 5)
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
        assert 2757 not in steps and {4801, 4804} <= steps
        assert (2794 in steps) == ("-rig-" in cid)
        assert ({4665, 4667} <= steps) == ("-noctis-" in cid)
        assert (5045 in steps) == ("-heron-" in cid)
        assert len(proof["capacitorContributions"]) == int(active)
        if active:
            contribution, = proof["capacitorContributions"]
            assert contribution["effectId"] == 2757 and contribution["state"] == "available"
            assert set(contribution["attributeKeys"]) == {"module.eft-2/6", "module.eft-2/73"}
        print(cid, "actual source dispatch verified", {k: l[k] for k in ("6", "73", "54", "902")})
    for (source, cid), (online, active) in pairs.items():
        assert online["stats"] == active["stats"]
        for path, attrs in online["items"].items():
            changed = active["items"][path]
            assert all(changed[k] == v for k, v in attrs.items()), (cid, path)
            assert set(changed) - set(attrs) <= ({"763"} if source == "legacy" and path == "high:0" else set())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--reuse-capture", type=Path, help="Export a complete successful raw batch; no numeric retries")
    args = parser.parse_args()
    types, hashes = audit(args)
    cases = list(inputs(types))
    if args.capture:
        capture(args, cases, hashes)
    validate(args, cases, hashes)


if __name__ == "__main__":
    main()
