"""#670: collect bounded armor self-reception through unchanged legacy's explicit static context.

--capture --work-root C:/ci-diag/<session> retains raw outputs and uses legacy/capture.py.
Without --capture, audit originals and re-evaluate native requests from --raw against retained evidence.
No reference-engine edits, receiver formulas, external sources or rejection-as-no-op controls.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

DIRECTORY = "armor-burst-self"
BEARERS = (42526, 43552, 88263)
CHARGES = (42832, 42833, 42834)
RECIPIENTS = ("Damage Control II\nMultispectrum Energized Membrane II\n"
              "Multispectrum Energized Membrane II\n200mm Steel Plates II\n"
              "Small Armor Repairer II\nSmall Armor Repairer II /offline\n"
              "Small Remote Armor Repairer II\nSmall Shield Booster II")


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
    bearers = sorted(t for t, d in dogma.items()
                     if any(e["effectID"] == 6732 for e in d.get("dogmaEffects", [])))
    assert bearers == list(BEARERS)
    assert effects[6732]["effectCategoryID"] == 1
    assert not any(effects[6732].get(k) for k in ("modifierInfo", "preExpression", "postExpression"))
    assert {k: v for k, v in effects[6732].items() if k.endswith("AttributeID")} == {
        "dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54}
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1770
        assert groups[1770]["categoryID"] == 7
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6732} for e in (12, 16, 5264, 6732)]
    assert sorted(t for t, r in types.items() if r.get("published") and r["groupID"] == 1774) == list(CHARGES)
    for tid, buff in zip(CHARGES, (13, 14, 15)):
        values = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert [values[a] for a in (2468, 2470, 2472, 2536)] == [buff, 0, 0, 0]
    mappings = [m for d in dynamic.values() for m in d["inputOutputMapping"]
                if set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS]
    assert not mappings
    id_writes = [(e["_key"], m["domain"]) for e in effects.values() for m in e.get("modifierInfo", [])
                 if m.get("modifiedAttributeID") in (2468, 2470, 2472, 2536)]
    assert id_writes == [(6737, "otherID")] * 4
    frozen = {}
    for file in ("Dogma/EveFitting.cs", "Dogma/EveStaticCommandBurstContext.cs",
                 "Dogma/EveCommandBurstSourceInputs.cs", "CommandBursts.cs"):
        raw = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                       f"{COMMIT}:src/NEngine.Core/{file}"])
        frozen[file] = hashlib.sha256(raw).hexdigest()
    raw = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
        f"{COMMIT}:tests/fixtures/command-burst-complete-dbuffs-3542233/dbuffs.json"])
    assert hashlib.sha256(raw).hexdigest() == "9fc6a93769a824962ddf1a21ab1575d04d4bd7193ec3b703b2bb20e414ce92cf"
    definitions = json.loads(raw)
    return types, {"sdeSha256": lock["sha256"], "tableSha256": hashes, "effect": effects[6732],
        "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
        "charges": {str(t): {"type": types[t], "dogma": dogma[t]} for t in CHARGES},
        "mutationMappings": mappings, "independentEffects": {str(e): effects[e] for e in (6737, 6776, 5572)},
        "receiverAttributes": {str(a): attrs[a] for a in (6, 73, 265, 267, 268, 269, 270)},
        "legacyCommit": COMMIT, "legacySourceSha256": frozen, "dbuffRevision": 3542233,
        "dbuffSha256": hashlib.sha256(raw).hexdigest(), "definitions": {str(i): definitions[str(i)]
                                                                                   for i in (13, 14, 15)},
        "decision": "#670: sole applicable explicit self-reception, medium confidence under12.1(3)",
        "scope": "one cold loaded active source own fit only; no fleet/range/lifecycle or admission expansion"}


def inputs(types):
    def case(suffix, tid, charge, state, hull="Prophecy", skills="all5"):
        ammo = ", " + types[charge]["name"]["en"] if charge else ""
        return {"id": "armor-self-" + suffix, "source": "issue #670 explicit legacy static self reception",
            "eft": f"[{hull}, Armor self reception]\n{types[tid]['name']['en']}{ammo}\n{RECIPIENTS}",
            "skills": skills, "states": {"high:0": state}}
    for tid in BEARERS:
        for charge in CHARGES:
            for state in ("online", "active"):
                yield case(f"{tid}-{charge}-{state}", tid, charge, state)
    for suffix, tid, hull, skills in (("damnation", 43552, "Damnation", "all5"),
            ("skills-zero", 42526, "Prophecy", {"default": 5, "levels": {"11569": 0}}),
            ("skills-iii", 43552, "Prophecy", {"default": 5, "levels": {"11569": 3}})):
        for state in ("online", "active"):
            yield case(f"{suffix}-{state}", tid, 42832, state, hull, skills)
    # Loaded/offline legacy charge participation conflicts with #349; do not certify that source channel.
    # Loaded/offline receiver exclusion is a structural state-guard test, not a fabricated legacy no-op.
    yield case("offline", 42526, None, "offline")
    yield case("unloaded", 42526, None, "active")


def receipt(case, raw, analysis):
    # Compact provenance, not a numerical-reference filter: the normal collector exports every attribute/stat.
    # Retain original trace objects and their full dependency closure, plus the complete raw-output fingerprint.
    traces = analysis["attributes"]
    selected = {k for k in traces if (k.startswith("ship/") and int(k.rsplit("/", 1)[1]) in
                (265, 267, 268, 269, 270)) or (k.startswith("module.") and int(k.rsplit("/", 1)[1]) in
                (6, 73, 54, 2468, 2469, 2470, 2471, 2472, 2473, 2536, 2537))}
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
        analysis = read(ROOT / f"cases/ref/legacy/{DIRECTORY}/{cid}.json")["analysis"]
        projection = analysis.get("staticCommandBursts")
        assert bool(projection) == cid.endswith("-active")
        if not projection:
            continue
        binding, = projection["bindings"]
        assert len(projection["sources"]) == 1 and binding["state"] == "bound_to_graph"
        assert binding["operation"] == "PostPercent"
        online = read(ROOT / f"cases/ref/legacy/{cid.removesuffix('-active')}-online.json")
        assert online["items"]["high:0"] == reference["items"]["high:0"]
        assert online["items"]["med:0"] == reference["items"]["med:0"]  # ineligible shield booster
        targets = {13: [("ship", a) for a in (267, 268, 269, 270)],
                   14: [(p, a) for p in ("low:4", "low:5", "high:1") for a in (6, 73)],
                   15: [("ship", 265)]}[binding["buffId"]]
        assert len(binding["targetKeys"]) == len(targets)
        for path, attr in targets:
            assert online["items"][path][str(attr)] != reference["items"][path][str(attr)]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--retain-raw", action="store_true", help="Retain provenance from actual --raw, not answers")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--work-root", type=Path, required=True)
    parser.add_argument("--raw", type=Path, help="Raw native capture to reproduce without rewriting answers")
    parser.add_argument("--cli", type=Path, help="Previously built unchanged pinned legacy CLI")
    parser.add_argument("--case", action="append", help="Collect/reproduce only these controls")
    args = parser.parse_args()
    types, evidence = audit(args)
    directory = ROOT / f"cases/ref/legacy/{DIRECTORY}"
    if args.capture:
        save(directory / "audit.json", evidence)
    assert read(directory / "audit.json") == evidence
    cases, legacy = list(inputs(types)), collector("legacy")
    if args.case:
        assert set(args.case) <= {c["id"] for c in cases}
        cases = [c for c in cases if c["id"] in args.case]
    if args.capture:
        for case in cases:
            save(ROOT / f"cases/fits/{case['id']}.json", case)
        output = Path(tempfile.mkdtemp(prefix="armor-references-", dir=args.work_root))
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--work-root", str(args.work_root),
                    "--assume-self-reception", "--output", str(output)] + [
                        a for c in cases for a in ("--case", c["id"])]
        if args.cli:
            sys.argv += ["--cli", str(args.cli), "--commit", COMMIT]
        before = set(args.work_root.glob("s2-legacy-*"))
        legacy.main()
        args.raw, = set(args.work_root.glob("s2-legacy-*")) - before
        assert read(args.raw / "capture.json")["successes"] == sorted(c["id"] for c in cases)
        for case in cases:
            shutil.copyfile(output / f"{case['id']}.json", ROOT / f"cases/ref/legacy/{case['id']}.json")
    assert args.raw is not None, "Supply --raw from the retained original capture"
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    cli = args.cli or args.raw / "build/bin/NEngine.Cli/release/NEngine.Cli.dll"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent))
    for case in cases:
        cid, raw = case["id"], args.raw / case["id"]
        analysis = read(raw / "sde-fit.json")
        assert analysis["staticCoverageComplete"] and not analysis["errors"]
        assert read(raw / "metrics.json")["areaEffectMode"] == "assume_self_reception"
        observed = receipt(case, raw, analysis)
        if args.capture or args.retain_raw:
            save(directory / f"{cid}.json", observed)
        assert read(directory / f"{cid}.json") == observed
        replay = args.work_root / f"{cid}-verify.json"
        legacy.run([str(dotnet), str(cli), "sde-fit", "--data",
            str(args.legacy_root / "artifacts/sde-mutation-index-002"), "--fit", str(raw / "fit-all5.json"),
            "--metrics", str(raw / "metrics.json"), "--out", str(replay)], args.legacy_root, env)
        assert read(replay) == analysis
        print("native static self-reception reproduced:", cid, flush=True)
    validate_pairs(list(inputs(types)))
    print("Audited all three bearers/charges; controls:", len(cases), flush=True)


if __name__ == "__main__":
    main()
