"""#673: genuine skirmish controls via unchanged legacy's explicit assume_self_reception route.

Uses the merged shared collector without receiver filters or formula-based answers. Raw native outputs
stay in --work-root. --validate checks retained captures/provenance without executing the native engine.
"""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

DIRECTORY = ROOT / "cases/ref/legacy/skirmish-burst-self"
BEARERS = (42530, 43556, 92458)
CHARGES = (42838, 42839, 42840)
RECIPIENTS = ("Warp Disruptor II\nWarp Scrambler II /offline\n10MN Afterburner II /offline\n"
              "50MN Microwarpdrive II\nSmall Shield Booster II\n"
              "Inertial Stabilizers II\nInertial Stabilizers II\nNanofiber Internal Structure II")
ATTRIBUTES = (20, 54, 70, 552, 2468, 2469, 2470, 2471, 2472, 2473, 2536, 2537)


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    manifest = read(args.legacy_root / "artifacts/sde-mutation-index-002/manifest.json")
    assert manifest["source"]["sha256"] == lock["sha256"]
    tables, hashes = {}, {}
    with zipfile.ZipFile(args.sde) as archive:
        for name in ("types", "groups", "typeDogma", "dogmaEffects", "dogmaAttributes", "dynamicItemAttributes"):
            raw = archive.read(name + ".jsonl")
            hashes[name] = hashlib.sha256(raw).hexdigest()
            assert hashes[name] == manifest["tables"][name]["sha256"]
            original = args.legacy_root / f"artifacts/sde-mutation-index-002/{name}.jsonl"
            assert hashlib.sha256(original.read_bytes()).hexdigest() == hashes[name]
            tables[name] = {r["_key"]: r for r in map(json.loads, raw.splitlines())}
    types, groups, dogma, effects, attrs, dynamic = tables.values()
    assert sorted(t for t, d in dogma.items()
                  if any(e["effectID"] == 6734 for e in d.get("dogmaEffects", []))) == list(BEARERS)
    assert effects[6734]["effectCategoryID"] == 1
    assert not any(effects[6734].get(k) for k in ("modifierInfo", "preExpression", "postExpression"))
    assert {k: v for k, v in effects[6734].items() if k.endswith("AttributeID")} == {
        "dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54}
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1770
        assert groups[1770]["categoryID"] == 7
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6734} for e in (12, 16, 5264, 6734)]
    assert sorted(t for t, r in types.items() if r.get("published") and r["groupID"] == 1772) == list(CHARGES)
    for tid, package in zip(CHARGES, ((20, 60, 0, 0), (21, 0, 0, 0), (22, 0, 0, 0))):
        values = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert tuple(values[a] for a in (2468, 2470, 2472, 2536)) == package
    mappings = [m for d in dynamic.values() for m in d["inputOutputMapping"]
                if set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS]
    assert not mappings
    assert all(not attrs[a]["stackable"] for a in (20, 54, 70, 552))
    frozen = {}
    for file in ("Dogma/EveFitting.cs", "Dogma/EveCommandBurst.cs", "Dogma/EveStaticCommandBurstContext.cs",
                 "Dogma/EveCommandBurstSourceInputs.cs", "CommandBursts.cs"):
        raw = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                       f"{COMMIT}:src/NEngine.Core/{file}"])
        frozen[file] = hashlib.sha256(raw).hexdigest()
    raw = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
        f"{COMMIT}:tests/fixtures/command-burst-complete-dbuffs-3542233/dbuffs.json"])
    assert hashlib.sha256(raw).hexdigest() == "9fc6a93769a824962ddf1a21ab1575d04d4bd7193ec3b703b2bb20e414ce92cf"
    definitions = json.loads(raw)
    return types, {"sdeSha256": lock["sha256"], "tableSha256": hashes, "effect": effects[6734],
        "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
        "charges": {str(t): {"type": types[t], "dogma": dogma[t]} for t in CHARGES},
        "mutationMappings": mappings, "independentEffects": {str(e): effects[e] for e in (6737, 6779, 5574)},
        "receiverAttributes": {str(a): attrs[a] for a in (20, 54, 70, 552)},
        "legacyCommit": COMMIT, "legacySourceSha256": frozen, "dbuffRevision": 3542233,
        "dbuffSha256": hashlib.sha256(raw).hexdigest(),
        "definitions": {str(i): definitions[str(i)] for i in (20, 60, 21, 22)},
        "decision": "#673 / 6221707479: sole applicable legacy explicit self reception, medium confidence",
        "scope": "one loaded cold active source own fit only; no fleet/range/lifecycle or admission expansion"}


def inputs(types):
    def case(suffix, tid, charge, state, hull="Cyclone", skills="all5", states=None):
        ammo = ", " + types[charge]["name"]["en"] if charge else ""
        return {"id": "skirmish-self-" + suffix, "source": "issue #673 explicit legacy static self reception",
            "eft": f"[{hull}, Skirmish self reception]\n{types[tid]['name']['en']}{ammo}\n{RECIPIENTS}",
            "skills": skills, "states": {"high:0": state, **(states or {})}}
    for tid in BEARERS:
        for charge in CHARGES:
            for state in ("online", "active"):
                yield case(f"{tid}-{charge}-{state}", tid, charge, state)
    for suffix, tid, hull, skills, charge, states in (
            ("claymore", 43556, "Claymore", "all5", 42838, None),
            ("skills-zero", 42530, "Cyclone", {"default": 5, "levels": {"11572": 0}}, 42838, None),
            ("skills-iii", 43556, "Cyclone", {"default": 5, "levels": {"11572": 3}}, 42838, None),
            ("propulsion-active", 43556, "Cyclone", "all5", 42840, {"med:2": "active", "med:3": "offline"})):
        for state in ("online", "active"):
            yield case(f"{suffix}-{state}", tid, charge, state, hull, skills, states)
    # Loaded/offline legacy charge participation conflicts with #349; retain structural coverage only.
    yield case("offline", 42530, None, "offline")
    yield case("unloaded", 42530, None, "active")


def receipt(case, raw):
    analysis = read(raw / "sde-fit.json")
    assert analysis["staticCoverageComplete"] and not analysis["errors"]
    assert read(raw / "metrics.json")["areaEffectMode"] == "assume_self_reception"
    traces = analysis["attributes"]
    selected = {k for k in traces if (k.startswith("ship/") or k.startswith("module."))
                and int(k.rsplit("/", 1)[1]) in ATTRIBUTES}
    pending = list(selected)
    while pending:
        for key in traces[pending.pop()]["dependencies"]:
            if key not in selected:
                selected.add(key)
                pending.append(key)
    observed = {k: analysis[k] for k in ("staticCoverageComplete", "errors", "warnings", "coverage")}
    observed["attributes"] = {k: traces[k] for k in sorted(selected)}
    if "staticCommandBursts" in analysis:
        projection = analysis["staticCommandBursts"]
        observed["staticCommandBursts"] = {**projection, "sources": [
            {**s, "input": {k: v for k, v in s["input"].items() if k not in ("inputs", "request")}}
            for s in projection["sources"]]}
    return {"input": case, "request": read(raw / "fit-all5.json"), "context": read(raw / "metrics.json"),
            "rawAnalysisSha256": hashlib.sha256((raw / "sde-fit.json").read_bytes()).hexdigest(),
            "analysis": observed}


def validate_pairs(cases):
    for case in cases:
        cid = case["id"]
        reference = read(ROOT / f"cases/ref/legacy/{cid}.json")
        assert reference["generator"]["areaEffectMode"] == "assume_self_reception"
        analysis = read(DIRECTORY / f"{cid}.json")["analysis"]
        projection = analysis.get("staticCommandBursts")
        assert bool(projection) == cid.endswith("-active")
        if not projection:
            continue
        assert len(projection["sources"]) == 1
        online = read(ROOT / f"cases/ref/legacy/{cid.removesuffix('-active')}-online.json")
        assert online["items"]["high:0"] == reference["items"]["high:0"]
        assert online["items"]["med:4"] == reference["items"]["med:4"]  # ineligible shield booster
        for binding in projection["bindings"]:
            assert binding["state"] == "bound_to_graph" and binding["operation"] == "PostPercent"
            targets = {20: [("ship", 552)], 60: [("ship", 70)],
                       21: [("med:0", 54), ("med:1", 54)],
                       22: [("med:2", 20), ("med:3", 20)]}[binding["buffId"]]
            assert len(binding["targetKeys"]) == len(targets)
            for path, attr in targets:
                assert online["items"][path][str(attr)] != reference["items"][path][str(attr)]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--work-root", type=Path)
    parser.add_argument("--raw", type=Path)
    parser.add_argument("--cli", type=Path, help="Existing unchanged pinned native CLI")
    args = parser.parse_args()
    if args.work_root:
        args.work_root = args.work_root.resolve()
    assert args.capture != args.validate, "Choose capture or offline validation"
    types, evidence = audit(args)
    cases = list(inputs(types))
    if args.capture:
        assert args.work_root and args.cli
        save(DIRECTORY / "audit.json", evidence)
        for case in cases:
            save(ROOT / f"cases/fits/{case['id']}.json", case)
        output = Path(tempfile.mkdtemp(prefix="skirmish-references-", dir=args.work_root))
        legacy = collector("legacy")
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--work-root", str(args.work_root),
                    "--assume-self-reception", "--cli", str(args.cli), "--commit", COMMIT,
                    "--output", str(output)] + [a for c in cases for a in ("--case", c["id"])]
        before = set(args.work_root.glob("s2-legacy-*"))
        legacy.main()
        args.raw, = set(args.work_root.glob("s2-legacy-*")) - before
        assert read(args.raw / "capture.json")["successes"] == sorted(c["id"] for c in cases)
        for case in cases:
            shutil.copyfile(output / f"{case['id']}.json", ROOT / f"cases/ref/legacy/{case['id']}.json")
            save(DIRECTORY / f"{case['id']}.json", receipt(case, args.raw / case["id"]))
    assert read(DIRECTORY / "audit.json") == evidence
    for case in cases:
        assert read(ROOT / f"cases/fits/{case['id']}.json") == case
        if args.raw:
            assert read(DIRECTORY / f"{case['id']}.json") == receipt(case, args.raw / case["id"])
    validate_pairs(cases)
    print("Skirmish original audit and full native controls validated:", len(cases), flush=True)


if __name__ == "__main__":
    main()
