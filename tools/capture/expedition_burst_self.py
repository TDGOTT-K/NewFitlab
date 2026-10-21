"""#677: genuine full native Expedition controls through the merged explicit-context collector.

Reuse the accepted6222252623 audit, not a new rule decision or a sibling family's numerical evidence.
Retain raw successes/failures in --work-root; never filter receiver answers or rewrite old controls.
"""
import argparse
import hashlib
import io
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tarfile
import tempfile

from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

DIRECTORY = ROOT / "cases/ref/legacy/expedition-burst-self"
BEARERS = (89608, 89615, 89616)
CHARGES = (89612, 89613, 89614)
ATTRIBUTES = (6, 54, 73, 1371, 1909, 2468, 2469, 2470, 2471, 2472, 2473, 2536, 2537, 5796, 6118, 6119)
RECIPIENTS = ("Sisters Core Probe Launcher /offline\nSalvager II\nSmall Tractor Beam II\n"
              "Data Analyzer II\nRelic Analyzer II /offline\nSmall Shield Booster II\n")


def identity(args):
    """Verify the reused native build's retained source/fixture and exact DLLs, without rebuilding."""
    native = args.cli.parents[4]
    archive = subprocess.check_output(["git", "-C", str(args.legacy_root), "archive", "--format=tar", COMMIT,
                                       "src", "Directory.Build.props", "global.json", "NuGet.Config",
                                       "tests/fixtures"])
    assert (native / "source.tar").read_bytes() == archive
    with tarfile.open(fileobj=io.BytesIO(archive)) as stream:
        for member in stream.getmembers():
            if member.isfile():
                assert (native / "source" / member.name).read_bytes() == stream.extractfile(member).read()
    expected = {"NEngine.Core.dll": "be60550f062542a0031eef2d684d7691bb34bceeb3e5a380ad3b4c5b68f5e67d",
                "NEngine.Cli.dll": "044bfda2938699bc3335a83e08b338f66a9f09867cfd6b986c044aa50c0ae398"}
    for name, fingerprint in expected.items():
        assert hashlib.sha256((args.cli.parent / name).read_bytes()).hexdigest() == fingerprint
    manifest = read(args.legacy_root / "artifacts/sde-mutation-index-002/manifest.json")
    lock = read(ROOT / "data/source-lock.json")
    assert manifest["source"]["sha256"] == lock["sha256"]
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    raw = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
        f"{COMMIT}:tests/fixtures/command-burst-complete-dbuffs-3542233/dbuffs.json"])
    assert hashlib.sha256(raw).hexdigest() == "9fc6a93769a824962ddf1a21ab1575d04d4bd7193ec3b703b2bb20e414ce92cf"
    return {"decision": "#677 accepted6222252623, unchanged12.1(3), medium confidence",
            "audit": "https://github.com/TDGOTT-K/NewFitlab/issues/677#issuecomment-6222252623",
            "all6735Bearers": [42527, 43554, 89608, 89615, 89616, 92455],
            "implementedBearers": list(BEARERS), "charges": list(CHARGES),
            "sdeSha256": lock["sha256"], "legacyCommit": COMMIT, "nativeDllSha256": expected,
            "nativeSourceArchiveSha256": hashlib.sha256(archive).hexdigest(),
            "dbuffRevision": 3542233, "dbuffSha256": hashlib.sha256(raw).hexdigest(),
            "definitions": {str(i): json.loads(raw)[str(i)] for i in (2464, 2468, 2465, 2466, 2481)}}


def inputs(args):
    types = {}
    with (args.legacy_root / "artifacts/sde-mutation-index-002/types.jsonl").open(encoding="utf-8") as stream:
        for row in map(json.loads, stream):
            if row["_key"] in (*BEARERS, *CHARGES, 89808):
                types[row["_key"]] = row["name"]["en"]

    def case(suffix, tid, charge, state, skills="all5", hull=None):
        ammo = ", " + types[charge] if charge else ""
        return {"id": "expedition-receiver-" + suffix, "source": "issue #677 explicit legacy static self reception",
                "eft": f"[{hull or types[89808]}, Expedition self reception]\n{types[tid]}{ammo}\n{RECIPIENTS}",
                "skills": skills, "states": {"high:0": state}}

    for tid in BEARERS:
        for charge in CHARGES:
            for state in ("online", "active"):
                yield case(f"{tid}-{charge}-{state}", tid, charge, state)
    for suffix, skills, hull in (("skill-zero", {"default": 5, "levels": {"89610": 0, "89609": 0}}, "Ferox"),
                                ("skill-iii", {"default": 5, "levels": {"89610": 3}}, "Ferox"),
                                ("ferox", "all5", "Ferox")):
        for state in ("online", "active"):
            yield case(f"{suffix}-{state}", 89608, 89612, state, skills, hull)
    yield case("offline", 89608, None, "offline")
    yield case("unloaded", 89608, None, "active")


def preserve_negative(args):
    """Keep former loaded-probe controls as exact, explicitly NEGATIVE supporting diagnostics (#752).

    This moves the full original input/reference bytes, not a filtered answer or a passing comparison.
    Raw native outputs remain at their original paths; no native commands are rerun here.
    """
    directory = ROOT / "cases/diagnostics/6735/expedition-loaded-probe"
    records = []
    for raw in args.negative_capture:
        capture = read(raw / "capture.json")
        for cid in capture["successes"]:
            fit = ROOT / f"cases/fits/{cid}.json"
            moved_fit = directory / "inputs" / fit.name
            if fit.exists():
                moved_fit.parent.mkdir(parents=True, exist_ok=True)
                shutil.move(str(fit), moved_fit)
            reference = ROOT / f"cases/ref/legacy/{cid}.json"
            moved_ref = directory / "references" / reference.name
            if reference.exists():
                moved_ref.parent.mkdir(parents=True, exist_ok=True)
                shutil.move(str(reference), moved_ref)
            if not moved_ref.exists():
                candidates = list(args.work_root.glob(f"expedition-references-*/{cid}.json"))
                original, = candidates
                moved_ref.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(original, moved_ref)
            trace = DIRECTORY / f"{cid}.json"
            if trace.exists():
                target = directory / "traces" / trace.name
                target.parent.mkdir(parents=True, exist_ok=True)
                shutil.move(str(trace), target)
            records.append({"case": cid, "rawDirectory": str(raw / cid),
                "inputSha256": hashlib.sha256(moved_fit.read_bytes()).hexdigest(),
                "fullReferenceSha256": hashlib.sha256(moved_ref.read_bytes()).hexdigest(),
                "nativeAnalysisSha256": hashlib.sha256((raw / cid / "sde-fit.json").read_bytes()).hexdigest()})
        for failure in capture["failures"]:
            fit = ROOT / f"cases/fits/{failure['case']}.json"
            if fit.exists():
                target = directory / "inputs" / fit.name
                target.parent.mkdir(parents=True, exist_ok=True)
                shutil.move(str(fit), target)
    save(directory / "manifest.json", {"status": "negative diagnostics, NOT passing receiver controls",
        "followup": "https://github.com/TDGOTT-K/NewFitlab/issues/752", "controls": records,
        "rawCaptures": [str(p) for p in args.negative_capture]})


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


def restore_loaded():
    """Restore generated full controls after merged #752, retaining historical diagnostics unchanged.

    This is an offline byte-preserving export, not recapture or replacement numerical evidence.
    The two native failures have no answers and remain diagnostic inputs, never fabricated references.
    """
    directory = ROOT / "cases/diagnostics/6735/expedition-loaded-probe"
    manifest = read(directory / "manifest.json")
    for control in manifest["controls"]:
        cid = control["case"]
        for source, target, key in ((directory / "inputs", ROOT / "cases/fits", "inputSha256"),
                                    (directory / "references", ROOT / "cases/ref/legacy", "fullReferenceSha256")):
            original, destination = source / f"{cid}.json", target / f"{cid}.json"
            assert hashlib.sha256(original.read_bytes()).hexdigest() == control[key]
            if not destination.exists():
                shutil.copyfile(original, destination)
            assert destination.read_bytes() == original.read_bytes()
        reference = read(ROOT / f"cases/ref/legacy/{cid}.json")
        assert reference["generator"]["areaEffectMode"] == "assume_self_reception"
        raw = Path(control["rawDirectory"])
        assert hashlib.sha256((raw / "sde-fit.json").read_bytes()).hexdigest() == control["nativeAnalysisSha256"]
        assert read(raw / "metrics.json")["areaEffectMode"] == "assume_self_reception"
    print("Restored unchanged full loaded controls:", len(manifest["controls"]), flush=True)


def validate_pairs(cases):
    for case in cases:
        cid = case["id"]
        reference = read(ROOT / f"cases/ref/legacy/{cid}.json")
        assert reference["generator"]["areaEffectMode"] == "assume_self_reception"
        projection = read(DIRECTORY / f"{cid}.json")["analysis"].get("staticCommandBursts")
        assert bool(projection) == cid.endswith("-active")
        if not projection:
            continue
        assert len(projection["sources"]) == 1
        online = read(ROOT / f"cases/ref/legacy/{cid.removesuffix('-active')}-online.json")
        assert online["items"]["high:0"] == reference["items"]["high:0"]
        assert online["items"]["med:2"] == reference["items"]["med:2"]
        expected = {2464: [("high:1", 6118)], 2468: [("med:0", 1909), ("med:1", 1909)],
                    2465: [("ship", 5796), ("high:2", 54), ("med:0", 54), ("med:1", 54)],
                    2466: [("high:1", 6119)], 2481: [("high:2", 73)]}
        for binding in projection["bindings"]:
            targets = expected[binding["buffId"]]
            assert binding["state"] == "bound_to_graph" and len(binding["targetKeys"]) == len(targets)
            assert binding["operation"] == ("ModAdd" if binding["buffId"] == 2468 else "PostPercent")
            for path, attr in targets:
                assert online["items"][path][str(attr)] != reference["items"][path][str(attr)]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--restore-loaded", action="store_true",
                        help="Offline byte-preserving restoration after normal #752 integration")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--work-root", type=Path)
    parser.add_argument("--raw", type=Path)
    parser.add_argument("--cli", type=Path, required=True)
    parser.add_argument("--case", action="append")
    parser.add_argument("--reuse-capture", type=Path)
    parser.add_argument("--retain-failure", type=Path, action="append", default=[])
    parser.add_argument("--negative-capture", type=Path, action="append", default=[],
                        help="Preserve earlier full loaded-probe controls as negative diagnostics, without execution")
    args = parser.parse_args()
    if args.negative_capture:
        preserve_negative(args)
        return
    assert args.capture != args.validate, "Choose capture or offline validation"
    evidence, cases = identity(args), list(inputs(args))
    if args.restore_loaded:
        restore_loaded()
    if args.case:
        assert set(args.case) <= {c["id"] for c in cases}
        cases = [c for c in cases if c["id"] in args.case]
    if args.capture:
        assert args.work_root
        args.work_root.mkdir(parents=True, exist_ok=True)
        save(DIRECTORY / "audit.json", evidence)
        for prior in args.retain_failure:
            failed = read(prior / "capture.json")
            failures = []
            for failure in failed["failures"]:
                raw = prior / failure["case"]
                failures.append({**failure, "eft": (raw / "source.eft").read_text(encoding="utf-8"),
                    "request": read(raw / "fit-all5.json"), "context": read(raw / "metrics.json")})
            save(ROOT / f"cases/diagnostics/6735/expedition-{prior.name}.json",
                 {"generator": failed["generator"], "failures": failures})
        for case in cases:
            save(ROOT / f"cases/fits/{case['id']}.json", case)
        output = Path(tempfile.mkdtemp(prefix="expedition-references-", dir=args.work_root))
        legacy = collector("legacy")
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--work-root", str(args.work_root),
                    "--assume-self-reception", "--defense-mode", "--cli", str(args.cli), "--commit", COMMIT,
                    "--output", str(output)] + [a for c in cases for a in ("--case", c["id"])]
        if args.reuse_capture:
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
    print("Expedition accepted source identity and full native controls validated:", len(cases), flush=True)


if __name__ == "__main__":
    main()
