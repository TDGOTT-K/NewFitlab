"""Package one completed public investigation; isolated Git index preserves the original HEAD/index."""
import json
import os
import subprocess
from pathlib import Path

from inputs import OWN, ROOT, PIN, RAW_PIN, keep, save, sha

SOURCE = "4927e2db1276fac7825accfbc8591e39b207ebe0"
PREFIX = OWN.relative_to(ROOT).as_posix()
RAW_REPO = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45")


def git(*args, env=None, repo=ROOT):
    return subprocess.check_output(["git", *args], cwd=repo, env=env)


def load(path):
    return json.loads(path.read_bytes())


def files():
    return sorted(p for p in OWN.rglob("*") if p.is_file() and "__pycache__" not in p.parts)


def physical(path):
    raw = path.read_bytes()
    result = subprocess.check_output(["git", "hash-object", "--no-filters", str(path)], cwd=ROOT)
    return {"path": path.relative_to(ROOT).as_posix(), "mode": "100644",
            "blob": result.decode().strip(), "bytes": len(raw), "sha256": sha(raw)}


def audit(run):
    before, after = load(run / "source-before.json"), load(run / "source-after.json")
    assert before == after
    receipt = load(run / "original-receipts/probe/result.json")
    assert receipt["passed"] and receipt["source_before"] == receipt["source_after"]
    assert receipt["execution"]["exit_code"] == 0 and not receipt["execution"]["timed_out"]
    assert receipt["execution"]["seconds"] <= 120
    assert load(run / "original-receipts/probe/resource.json")["state"] == "finished"
    prepared = load(run / "original-receipts/prepared.json")
    assert prepared["passed"] and prepared["lock_files_unchanged"]
    originals, occurrences = load(run / "original-files.json"), load(run / "original-occurrences.json")
    assert len(originals) == 31
    for entry in originals:
        raw = (run / entry["path"]).read_bytes()
        origin = entry["origin"]
        assert raw == git("show", PIN + ":" + origin["path"])
        assert len(raw) == entry["bytes"] and sha(raw) == entry["sha256"]
        assert physical(run / entry["path"])["blob"] == origin["blob"]
    observations = load(run / "observations.json")
    assert [o["id"] for o in observations] == ["baseline", "natural-level1", "natural-level3", "natural-level5"]
    cases = []
    for observation in observations:
        directory = run / "observations" / observation["id"]
        analysis = load(directory / "analysis.json")
        compiled = load(directory / "compile-analysis.json")
        assert analysis == compiled and observation["observedBoundary"]
        assert analysis["Errors"] == [] and analysis["Warnings"] == []
        assert load(directory / "failures.json") == {"Analyze": None, "Compile": None}
        assert load(directory / "export-failure.json") is None
        roots = load(directory / "all-root-bits.json")
        assert len(roots) == observation["rootCount"] and all(r["compiled"] == r["exported"] for r in roots)
        traces, exported = load(directory / "base-traces.json"), load(directory / "exported-base-traces.json")
        assert traces == exported and len(traces) == len(roots)
        coverage = load(directory / "1730-coverage.json")
        assert load(directory / "1730-edges.json") == []
        scaling = load(directory / "292-scaling-observation.json")
        if observation["id"] == "baseline":
            assert coverage == [] and scaling["source"] is None
            value, steps = None, []
        else:
            assert len(coverage) == 1 and coverage[0]["Status"] == "resolved_no_targets"
            assert coverage[0]["MatchedTargets"] == 0
            trace = scaling["sourceTraces"]["skill.24241/292"]
            value, steps = trace["Value"], trace["Steps"]
            assert len(steps) == 1 and steps[0]["EffectId"] == 146
        cases.append({"id": observation["id"], "roots": len(roots), "coverage": len(analysis["Coverage"]),
                      "errors": analysis["Errors"], "warnings": analysis["Warnings"],
                      "1730_coverage": coverage, "final292_bits": value, "292_steps": steps})
    source_files = load(run / "original-receipts/ORACLE.json")["source_files"]
    frozen = []
    for relative, expected in source_files.items():
        origin = relative.removeprefix("src/")
        raw = (ROOT / "oracle/raw" / relative).read_bytes()
        record = git("ls-tree", RAW_PIN, "--", origin, repo=RAW_REPO).decode().strip()
        metadata, actual = record.split("\t", 1)
        mode, kind, blob = metadata.split()
        assert actual == origin and kind == "blob" and sha(raw) == expected
        assert raw == git("show", RAW_PIN + ":" + origin, repo=RAW_REPO)
        frozen.append({"oracle_path": relative, "origin_commit": RAW_PIN, "origin_path": origin,
                       "mode": mode, "blob": blob, "bytes": len(raw), "sha256": expected})
    save(run / "frozen-source-index.json", frozen)
    for relative in ("src/src/NEngine.Core/Dogma/EveFitting.cs", "src/src/NEngine.Core/Dogma/DogmaGraph.cs"):
        keep(run, "frozen-source/" + Path(relative).name, (ROOT / "oracle/raw" / relative).read_bytes())
    summary = {"source_pin": SOURCE, "fixture_pin": PIN, "raw_pin": RAW_PIN,
               "actual_execution_head": receipt["head"], "source_writes": "STOPPED",
               "native_input_files": len(before["native_source"]["files"]),
               "native_input_digest": before["native_source"]["digest"],
               "raw_input_files": len(before["raw_source_and_outputs"]),
               "runtime_input_files": len(before["runtime_inputs"]),
               "all_prepost_maps_equal": True, "original_files": len(originals),
               "original_occurrences": len(occurrences), "cases": cases,
               "probe_seconds": receipt["execution"]["seconds"], "probe_exit": 0,
               "compiler": load(run / "compiler.receipt.json"), "public": load(run / "public.receipt.json"),
               "original_receipts": load(run / "original-receipts/receipt-origins.json"),
               "acceptance_evidence": False, "reference_approval": False,
               "recommendation": "Natural24241 no-target closure qualifies for a minimal fixed future contract."}
    save(OWN / "delivery.json", summary)


def commit():
    paths = files()
    index = OWN / "ownership-index.json"
    save(index, {"source_pin": SOURCE, "parent_fixture_pin": PIN, "scope": PREFIX + "/",
         "index_self": "Excluded from its own hash list; bound separately by final Git tree and handoff SHA256.",
         "files": [physical(p) for p in paths if p != index], "acceptance_evidence": False})
    paths = files()
    common = Path(git("rev-parse", "--git-common-dir").decode().strip())
    environment = {**os.environ, "GIT_INDEX_FILE": str(common / "t900-d-newfitlab-5-evidence.index")}
    git("read-tree", SOURCE, env=environment)
    for path in paths:
        relative = path.relative_to(ROOT).as_posix()
        blob = git("hash-object", "-w", "--no-filters", str(path)).decode().strip()
        git("update-index", "--add", "--cacheinfo", "100644," + blob + "," + relative, env=environment)
    tree = git("write-tree", env=environment).decode().strip()
    pin = git("commit-tree", tree, "-p", SOURCE, "-m",
              "T900: bind natural combat-drone no-target public feasibility evidence").decode().strip()
    for path in paths:
        relative = path.relative_to(ROOT).as_posix()
        assert path.read_bytes() == git("show", pin + ":" + relative), relative
    scope = git("diff", "--name-only", PIN, pin).decode().splitlines()
    assert set(scope) == {p.relative_to(ROOT).as_posix() for p in paths}
    for entry in load(index)["files"]:
        record = git("ls-tree", pin, "--", entry["path"]).decode().split("\t")[0].split()
        assert record == [entry["mode"], "blob", entry["blob"]]
        raw = git("show", pin + ":" + entry["path"])
        assert len(raw) == entry["bytes"] and sha(raw) == entry["sha256"]
    git("update-ref", "refs/heads/ao/newfitlab-5/t900-d-preflight-evidence", pin)
    assert git("rev-parse", "HEAD").decode().strip() == "0cb7c8694cbf6144abeaf984d86b8b269d02c574"
    print(json.dumps({"source": SOURCE, "evidence": pin, "tree": tree, "paths": len(paths),
                      "committed_equals_physical": True, "index_sha256": sha(index.read_bytes()),
                      "delivery_sha256": sha((OWN / "delivery.json").read_bytes())}))


if __name__ == "__main__":
    audit(Path(load(OWN / "current-run.json")["run"]))
    commit()
