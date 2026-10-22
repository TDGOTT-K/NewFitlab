"""Shared batch staging and retained receipt mechanics for static self-reception controls.

Family censuses, decisions, selected attributes and validation remain in their wrappers.
Native execution and input-bound resume belong to legacy/capture.py and legacy_cache.py.
"""
import hashlib
from pathlib import Path
import shutil
import tempfile

from warp_disrupt_actions import COMMIT, ROOT, collector, read, save


def raw_hashes(raw):
    return {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(raw.glob("*.json"))}


def receipt(case, raw, *, selections=None, analysis=None, generator=None):
    """Keep full receipts or compact original traces with their complete dependency closure."""
    analysis = read(raw / "sde-fit.json") if analysis is None else analysis
    context = read(raw / "metrics.json")
    assert analysis["staticCoverageComplete"] and not analysis["errors"]
    assert context["areaEffectMode"] == "assume_self_reception"
    if selections is None:
        assert generator is not None
        observed = {k: analysis[k] for k in ("staticCoverageComplete", "errors", "warnings", "coverage",
                    "attributes", "staticCommandBursts") if k in analysis}
        return {"input": case, "request": read(raw / "fit-all5.json"), "context": context,
                "generator": generator, "rawSha256": raw_hashes(raw), "analysis": observed}
    traces = analysis["attributes"]
    selected = {k for k in traces for prefix, attributes in selections.items()
                if k.startswith(prefix) and int(k.rsplit("/", 1)[1]) in attributes}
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
    return {"input": case, "request": read(raw / "fit-all5.json"), "context": context,
            "rawAnalysisSha256": hashlib.sha256((raw / "sde-fit.json").read_bytes()).hexdigest(),
            "analysis": observed}


def capture_batch(args, cases, directory, evidence, make_receipt, validate=None, reuse_capture=None,
                  defense_mode=False, validate_batch=None):
    """Publish only an exact, fully successful staged batch; leave all failed outputs in place."""
    reuse_capture = reuse_capture or getattr(args, "reuse_capture", None)
    requested = sorted(c["id"] for c in cases)
    assert requested and len(set(requested)) == len(requested)
    for case in cases:
        path = ROOT / f"cases/fits/{case['id']}.json"
        if path.exists():
            assert read(path) == case, "Existing input differs; do not silently replace it"
    for case in cases:
        path = ROOT / f"cases/fits/{case['id']}.json"
        if not path.exists():
            save(path, case)
    output = Path(tempfile.mkdtemp(prefix=directory.name + "-references-", dir=args.work_root))
    options = ["--legacy-root", str(args.legacy_root), "--work-root", str(args.work_root),
               "--assume-self-reception", "--commit", COMMIT, "--output", str(output)]
    if defense_mode:
        options.append("--defense-mode")
    options += [a for cid in requested for a in ("--case", cid)]
    if args.cli:
        options += ["--cli", str(args.cli)]
    if reuse_capture:
        options += ["--reuse-capture", str(reuse_capture)]
    work = collector("legacy").main(options)
    manifest = read(work / "capture.json")
    if manifest["failures"] or manifest["successes"] != requested:
        raise ValueError(f"BATCH_INCOMPLETE: expected {requested}; diagnostics retained at {work}")
    assert sorted(p.stem for p in output.glob("*.json")) == requested
    assert manifest["generator"]["version"] == COMMIT
    assert manifest["generator"]["sourceSha256"] == evidence["sdeSha256"]
    receipts = []
    for case in cases:
        cid = case["id"]
        reference = read(output / f"{cid}.json")
        generator = dict(manifest["generator"], areaEffectMode="assume_self_reception")
        assert reference["case"] == cid and reference["generator"] == generator
        observed = make_receipt(case, work / cid, generator)
        if validate:
            validate(case, observed)
        receipts.append(observed)
    assert [r["input"] for r in receipts] == cases
    if validate_batch:
        validate_batch(cases, output, receipts)
    # Complete validation before publishing any reference or audit.
    for case, observed in zip(cases, receipts):
        cid = case["id"]
        shutil.copyfile(output / f"{cid}.json", ROOT / f"cases/ref/legacy/{cid}.json")
        save(directory / f"{cid}.json", observed)
    save(directory / "audit.json", evidence)
    return work


def retained_raw(case, directory, previous_raw):
    """Adopt pre-batch full receipts without recapturing or rewriting completed controls."""
    cid = case["id"]
    assert read(ROOT / f"cases/fits/{cid}.json") == case
    observed = read(directory / f"{cid}.json")
    raw = next(p / cid for p in previous_raw if (p / cid).exists())
    assert (raw / "source.eft").read_text(encoding="utf-8") == case["eft"]
    assert receipt(case, raw, generator=observed["generator"]) == observed
    assert read(ROOT / f"cases/ref/legacy/{cid}.json")["generator"] == observed["generator"]
    for damage in ("em", "thermal", "kinetic", "explosive"):
        assert read(raw / f"metrics-ehp-{damage}.json") == dict(observed["context"],
            incomingDamage={d: int(d == damage) for d in ("em", "thermal", "kinetic", "explosive")})
    return observed
