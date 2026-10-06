"""Audit the single finished public observation and original bytes; never rerun the reference."""
import json
from pathlib import Path

from inputs import OWN, ROOT, PIN, RAW_PIN, RAW_REPO, git_bytes, identity, save, sha


def read(path):
    return json.loads(path.read_bytes())


run = Path(read(OWN / "current-run.json")["run"])
before, after = read(run / "source-before.json"), read(run / "source-after.json")
assert before == after
probe = read(run / "original-receipts/probe/result.json")
assert probe["passed"] and probe["execution"]["exit_code"] == 0 and not probe["execution"]["timed_out"]
assert probe["source_before"] == probe["source_after"] == before
assert read(run / "original-receipts/probe/resource.json")["state"] == "finished"
origins = read(run / "original-receipts/receipt-origins.json")
for name, source in (("result.json", "probe_result"), ("output.log", "probe_log"), ("resource.json", "probe_slot")):
    assert (run / "original-receipts/probe" / name).read_bytes() == Path(origins[source]).read_bytes()
original_files = read(run / "original-files.json")
assert len(original_files) == 31
for file in original_files:
    raw = (run / file["path"]).read_bytes()
    assert len(raw) == file["bytes"] and sha(raw) == file["sha256"]
    assert raw == git_bytes(PIN, file["origin"]["path"])
original_occurrences = read(run / "original-occurrences.json")
for occurrence in original_occurrences:
    line = (run / occurrence["file"]).read_bytes().splitlines(keepends=True)[occurrence["line"] - 1]
    assert line.decode("utf-8") == occurrence["raw_line"] and sha(line) == occurrence["raw_line_sha256"]
origin_files = read(run / "originating-files.json")
assert len(origin_files) == 7
for file in origin_files:
    raw = (run / file["path"]).read_bytes()
    assert sha(raw) == file["sha256"] and raw == git_bytes(RAW_PIN, file["origin"]["path"], RAW_REPO)
selected = read(run / "supplement-occurrences.json")
assert len(selected) == 8
for occurrence in read(run / "originating-occurrences.json"):
    line = (run / occurrence["file"]).read_bytes().splitlines(keepends=True)[occurrence["line"] - 1]
    assert sha(line) == occurrence["raw_line_sha256"] and line.decode("utf-8") == occurrence["raw_line"]
for occurrence in selected:
    source = (run / occurrence["file"]).read_bytes().splitlines(keepends=True)[occurrence["line"] - 1]
    target = (run / occurrence["derived_file"]).read_bytes().splitlines(keepends=True)
    assert target[occurrence["derived_line"] - 1] == source
manifest = read(run / "derived-source-manifest.json")
assert len(manifest["files"]) == 37 and not manifest["altered_original_rows"]
for entry in manifest["files"]:
    assert sha((run / entry["path"]).read_bytes()) == entry["sha256"]
cases = []
for name, count in (("natural-no-target", 0), ("natural-single", 1), ("natural-two-targets", 2)):
    folder = run / "observations" / name
    analysis, compilation = read(folder / "analysis.json"), read(folder / "compile-analysis.json")
    traces, exported = read(folder / "base-traces.json"), read(folder / "exported-base-traces.json")
    assert analysis == compilation and traces == exported
    assert analysis["StaticCoverageComplete"] and not analysis["Errors"] and not analysis["Warnings"]
    assert read(folder / "failures.json") == {"Analyze": None, "Compile": None}
    assert read(folder / "export-failure.json") is None
    edges, coverage = read(folder / "848-edges.json"), read(folder / "848-coverage.json")
    assert len(edges) == count and len(coverage) == 1 and coverage[0]["MatchedTargets"] == count
    assert coverage[0]["Status"] == ("applied_static" if count else "resolved_no_targets")
    targets = [edge["TargetId"] for edge in edges]
    assert targets == sorted(targets)
    for edge in edges:
        assert (edge["SourceId"], edge["SourceAttribute"], edge["TargetAttribute"], edge["Operation"]) == (
            "skill.11579", 619, 560, 6)
        assert not edge["PenaltyEligible"] and edge["PenaltyGroup"] == "default" and edge["Formula"] is None
    save(folder / "root-bits.json", {key: {"valueBits": value["Value"], "unitId": value["UnitId"]}
                                      for key, value in traces.items()})
    cases.append({"case": name, "edges": edges, "coverage": coverage,
                  "analysis_equal": True, "all_exported_traces_equal": True, "root_count": len(traces),
                  "source_trace": traces["skill.11579/619"], "target_traces": {
                      key: traces[key] for key in traces if key.endswith("/560")},
                  "errors": analysis["Errors"], "warnings": analysis["Warnings"]})
runtime = read(run / "runtime-after.json")
assert runtime["core"]["sha256"] == "6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f"
assert runtime["core"]["pdbSha256"] == "e153023c0dc941a3c6995e159ffaaef4775c63761b07b761ef3eaa6a05a88852"
assert runtime["core"]["moduleVersionId"] == "236ba53c-e223-43af-a570-0e34656a7f03"
for name in ("compiler", "public"):
    receipt = read(run / (name + ".receipt.json"))
    assert not receipt["exit_code"] and not receipt["timed_out"]
    for channel in ("stdout", "stderr"):
        assert sha((run / receipt[channel]["path"]).read_bytes()) == receipt[channel]["sha256"]
assert not (run / "compiler.stdout.bin").read_bytes() and not (run / "compiler.stderr.bin").read_bytes()
for path, expected in before["native_source"]["files"].items():
    assert sha((ROOT / path).read_bytes()) == expected, path
for path, expected in before["raw_source_and_outputs"].items():
    assert sha((ROOT / "oracle/raw" / path).read_bytes()) == expected, path
save(OWN / "audit.json", {"acceptance_evidence": False, "passed": True, "run": str(run), "cases": cases,
     "original_files": 31, "original_occurrences": len(original_occurrences),
     "complete_originating_files": 7, "selected_unmodified_records": selected,
     "native_source_files": len(before["native_source"]["files"]),
     "native_source_digest": before["native_source"]["digest"],
     "oracle_members": len(before["raw_source_and_outputs"]), "source_prepost_equal": True,
     "runtime": runtime, "probe_result": origins["probe_result"],
     "original_manifest": identity(PIN, "tests/fixtures/eve-static-data/manifest.json"),
     "derived_manifest_sha256": sha((run / "derived-source-manifest.json").read_bytes()),
     "raw_stdout_stderr_verified": True, "board_original_receipts_verified": True})
print(json.dumps({"audited": True, "cases": [c["case"] for c in cases],
                  "original_files": 31, "original_occurrences": len(original_occurrences),
                  "native_files": len(before["native_source"]["files"])}))
