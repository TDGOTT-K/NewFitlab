"""#674: mining controls using the merged collector and unchanged frozen explicit self reception.

Full numerical answers are exported by legacy/capture.py, never assembled from these selector checks.
Raw inputs/outputs/failures remain under --work-root. --validate audits retained evidence without execution.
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

DIRECTORY = ROOT / "cases/ref/legacy/mining-burst-self"
BEARERS = (42528, 43551, 92456)
CHARGES = (42829, 42830, 42831, 90733)
BUFFS = (23, 24, 25, 2474, 2516, 2517)
ATTRIBUTES = (6, 54, 73, 783, 3154, 5967, 5979, 5985, 2468, 2469, 2470, 2471, 2472, 2473, 2536, 2537)
RECIPIENTS = ("Miner II /offline\n"
              "Modulated Deep Core Miner II, Simple Asteroid Mining Crystal Type A II\n"
              "Modulated Deep Core Miner II, Mercoxit Asteroid Mining Crystal Type A II\n"
              "'Crop' Gas Cloud Scoop /offline\n")
INDEPENDENT = (6737, 6780, 3744, 1848, 4575, 6793, 8119, 12556, 6774, 8264, 8472)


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
                  if any(e["effectID"] == 6736 for e in d.get("dogmaEffects", []))) == list(BEARERS)
    assert effects[6736]["effectCategoryID"] == 1 and not effects[6736].get("guid")
    assert not any(effects[6736].get(k) for k in ("modifierInfo", "preExpression", "postExpression"))
    assert {k: v for k, v in effects[6736].items() if k.endswith("AttributeID")} == {
        "dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54}
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1770
        assert groups[1770]["categoryID"] == 7
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6736} for e in (12, 16, 5264, 6736)]
    assert sorted(t for t, r in types.items() if r.get("published") and r["groupID"] == 1771) == list(CHARGES)
    for tid, package in zip(CHARGES, ((23, 2474, 0, 0), (24, 2474, 0, 0),
                                    (25, 2474, 0, 0), (2516, 2474, 2517, 0))):
        values = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert tuple(values[a] for a in (2468, 2470, 2472, 2536)) == package
    mappings = [m for d in dynamic.values() for m in d["inputOutputMapping"]
                if set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS]
    assert not mappings
    id_writes = [(e["_key"], m["domain"]) for e in effects.values() for m in e.get("modifierInfo", [])
                 if m.get("modifiedAttributeID") in (2468, 2470, 2472, 2536)]
    assert id_writes == [(6737, "otherID")] * 4
    assert attrs[5979]["maxAttributeID"] == 5985
    frozen = {}
    for file in ("Dogma/EveFitting.cs", "Dogma/EveStaticCommandBurstContext.cs", "Dogma/EveCommandBurst.cs",
                 "Dogma/EveCommandBurstSourceInputs.cs", "Dogma/EveSemanticTargets.cs", "CommandBursts.cs",
                 "NativeCommandBurst.cs"):
        raw = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                       f"{COMMIT}:src/NEngine.Core/{file}"])
        frozen[file] = hashlib.sha256(raw).hexdigest()
    raw = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
        f"{COMMIT}:tests/fixtures/command-burst-complete-dbuffs-3542233/dbuffs.json"])
    assert hashlib.sha256(raw).hexdigest() == "9fc6a93769a824962ddf1a21ab1575d04d4bd7193ec3b703b2bb20e414ce92cf"
    definitions = json.loads(raw)
    selectors = {23: [(54, s) for s in (3386, 16281, 25544)],
                 24: [(a, s) for a in (6, 73) for s in (3386, 16281, 25544)],
                 25: [(783, 3386)], 2474: [], 2516: [(5967, s) for s in (3386, 16281)],
                 2517: [(3154, s) for s in (3386, 16281, 25544)]}
    for buff in BUFFS:
        definition = definitions[str(buff)]
        assert definition["operationName"] == ("PostAssignment" if buff == 2474 else "PostPercent")
        assert definition["aggregateMode"] == ("Maximum" if buff in (23, 2474, 2516) else "Minimum")
        assert [(s["dogmaAttributeID"], s["skillID"]) for s in definition["locationRequiredSkillModifiers"]] \
            == selectors[buff]
        assert definition["itemModifiers"] == ([{"dogmaAttributeID": 5979}] if buff == 2474 else [])
        assert not definition["locationModifiers"] and not definition["locationGroupModifiers"]
    return types, {"sdeSha256": lock["sha256"], "tableSha256": hashes, "effect": effects[6736],
        "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
        "charges": {str(t): {"type": types[t], "dogma": dogma[t]} for t in CHARGES},
        "mutationMappings": mappings, "independentEffects": {str(e): effects[e] for e in INDEPENDENT},
        "receiverAttributes": {str(a): attrs[a] for a in ATTRIBUTES},
        "legacyCommit": COMMIT, "legacySourceSha256": frozen, "dbuffRevision": 3542233,
        "dbuffSha256": hashlib.sha256(raw).hexdigest(),
        "definitions": {str(i): definitions[str(i)] for i in BUFFS},
        "decision": "#674 / 6221927680: sole applicable unchanged legacy, medium confidence under12.1(3)",
        "scope": "one cold loaded active source own fit; no fleet/range/lifecycle/admission expansion",
        "iceLimit": "Ice harvesters require463/543; no6736 bearer admits those hull groups. Selector audited only."}


def inputs(types):
    def case(suffix, tid, charge, state, hull="Ferox", skills="all5", core=False, implant=False):
        ammo = ", " + types[charge]["name"]["en"] if charge else ""
        industrial = hull == "Orca"
        receivers = ("Small Remote Shield Booster II\n" if industrial else RECIPIENTS)
        tail = "Large Industrial Core II" if core else "Small Remote Shield Booster II"
        return {"id": "mining-self-" + suffix, "source": "issue #674 explicit legacy static self reception",
            "eft": f"[{hull}, Mining self reception]\n{types[tid]['name']['en']}{ammo}\n{receivers}{tail}\n"
                   + "Mining Laser Upgrade II\nMining Laser Upgrade II\n"
                   + ("\nMining Foreman Mindlink\n" if implant else ""),
            "skills": skills, "states": {"high:0": state, **({"high:2": "active"} if core else {})}}
    for tid in BEARERS:
        for charge in CHARGES:
            for state in ("online", "active"):
                yield case(f"{tid}-{charge}-{state}", tid, charge, state)
    for suffix, hull, skills, core, implant in (
            ("skills-zero", "Ferox", {"default": 5, "levels": {
                "22552": 0, "28374": 0, "29637": 0, "62453": 0}}, False, False),
            ("skills-iii", "Ferox", {"default": 5, "levels": {"22552": 3}}, False, False),
            ("orca", "Orca", "all5", False, False),
            ("orca-core", "Orca", "all5", True, False),
            ("orca-mindlink-core", "Orca", "all5", True, True)):
        for state in ("online", "active"):
            tid = 42528 if suffix == "skills-zero" else 43551
            yield case(f"{suffix}-{state}", tid, 90733, state, hull, skills, core, implant)
    # Loaded/offline legacy charge participation conflicts with349. Do not certify that source channel.
    yield case("offline", 42528, None, "offline")
    yield case("unloaded", 42528, None, "active")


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
        # Every independent source and ineligible receiver field is still exported and compared.
        assert online["items"]["high:0"] == reference["items"]["high:0"]
        industrial = "-orca-" in cid
        negative = "high:1" if industrial else "high:5"
        assert online["items"][negative] == reference["items"][negative]
        expected = {23: [(f"high:{i}", 54) for i in (1, 2, 3, 4)],
                    24: [(f"high:{i}", a) for i in (1, 2, 3, 4) for a in (6, 73)],
                    25: [(f"high:{i}/charge", 783) for i in (2, 3)],
                    2474: [("ship", 5979)],
                    2516: [(f"high:{i}", 5967) for i in (1, 2, 3)],
                    2517: [(f"high:{i}", 3154) for i in (1, 2, 3, 4)]}
        for binding in projection["bindings"]:
            buff = binding["buffId"]
            targets = expected[buff] if not industrial or buff == 2474 else []
            assert binding["state"] == ("bound_to_graph" if targets else "resolved_no_targets")
            assert binding["operation"] == ("PostAssignment" if buff == 2474 else "PostPercent")
            assert len(binding["targetKeys"]) == len(targets)
            for path, attr in targets:
                assert online["items"][path].get(str(attr), 0) != reference["items"][path][str(attr)]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--work-root", type=Path)
    parser.add_argument("--raw", type=Path)
    parser.add_argument("--cli", type=Path, help="Existing unchanged pinned native CLI")
    parser.add_argument("--case", action="append", help="Only these controls; unchanged successes need no recapture")
    parser.add_argument("--reuse-capture", type=Path, help="Export verified successful raw via merged cache helper")
    parser.add_argument("--retain-failure", type=Path, action="append", default=[],
                        help="Archive original rejected controls without creating passing references")
    args = parser.parse_args()
    if args.work_root:
        args.work_root = args.work_root.resolve()
    assert args.capture != args.validate, "Choose capture or offline validation"
    types, evidence = audit(args)
    cases = list(inputs(types))
    if args.case:
        assert set(args.case) <= {c["id"] for c in cases}
        cases = [c for c in cases if c["id"] in args.case]
    if args.capture:
        assert args.work_root and args.cli
        save(DIRECTORY / "audit.json", evidence)
        for prior in args.retain_failure:
            failed = read(prior / "capture.json")
            failures = []
            for failure in failed["failures"]:
                raw = prior / failure["case"]
                failures.append({**failure, "eft": (raw / "source.eft").read_text(encoding="utf-8"),
                    "request": read(raw / "fit-all5.json"), "context": read(raw / "metrics.json")})
            save(ROOT / f"cases/diagnostics/6736/{prior.name}.json",
                 {"generator": failed["generator"], "failures": failures})
        for case in cases:
            save(ROOT / f"cases/fits/{case['id']}.json", case)
        output = Path(tempfile.mkdtemp(prefix="mining-references-", dir=args.work_root))
        legacy = collector("legacy")
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--work-root", str(args.work_root),
                    "--assume-self-reception", "--cli", str(args.cli), "--commit", COMMIT,
                    "--output", str(output)] + [a for c in cases for a in ("--case", c["id"])]
        if args.reuse_capture:
            previous = read(args.reuse_capture / "capture.json")
            assert {c["id"] for c in cases} <= set(previous["successes"])
            sys.argv += ["--reuse-capture", str(args.reuse_capture)]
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
    print("Mining original audit and full native controls validated:", len(cases), flush=True)


if __name__ == "__main__":
    main()
