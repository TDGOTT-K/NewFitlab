"""Bounded AO source investigation; no board DB, approval, publication or capture execution."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import sys

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OLD = Path("D:/AI/Workspaces/NewFitlab/.worktrees/T174-1")
sys.path.insert(0, str(ROOT / "scripts"))
from workboard.environment import prepare_environment, stored_environment
from source_process import supervised
from source_environment import boundaries
SLOT = None


def digest(path):
    data = path.read_bytes()
    return {"bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()}


def save(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def snapshot():
    paths = []
    for name in ("docs/requests/T174", "artifacts/probes",
                 "tests/NEngine.Integration.Tests/NativeFitting/EmptyDroneBayReference"):
        paths.extend(p for p in (OLD / name).rglob("*") if p.is_file())
    return [{"path": p.relative_to(OLD).as_posix(), **digest(p)} for p in sorted(paths)]


def run(argv, target, environment):
    receipt = supervised(argv, ROOT, target, save, environment=environment, slot=SLOT)
    assert receipt["exit_code"] == 0 and not receipt["timed_out"] and receipt["log_complete"], str(target)


def archive(evidence):
    destination = evidence / "build-bytes"
    destination.mkdir(exist_ok=False)
    directories = [HERE / "bin"] + [ROOT / ("src/NEngine." + name) / area
                    for name in ("Admission", "Kernel", "Dogma", "Rules.Eve", "Analyzers")
                    for area in ("bin", "obj")]
    files = [p for directory in directories for p in directory.rglob("*")
             if p.is_file() and p.suffix in (".dll", ".pdb")]
    files += [HERE / name for name in ("compile-closure.json", "capture-plan.json", "identity.json")
              if (HERE / name).is_file()]
    index = []
    for path in files:
        saved = destination / path.relative_to(ROOT)
        saved.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(path, saved)
        assert digest(path) == digest(saved)
        index.append({"path": path.relative_to(ROOT).as_posix(), **digest(saved)})
    save(evidence / "build-bytes-index.json", index)


def main():
    round_name = sys.argv[1]
    evidence = HERE / "investigation" / round_name
    evidence.mkdir(parents=True, exist_ok=False)
    before = snapshot()
    save(evidence / "prior-before.json", before)
    try:
        prior5 = OLD / "docs/requests/T174/observations/review-round5"
        prior6 = OLD / "docs/requests/T174"
        details = {"old_tree": str(OLD), "round5": {}, "round6": {}, "acceptance_evidence": False}
        for label, directory in (("round5", prior5), ("round6", prior6)):
            closure = json.loads((directory / "compile-closure.json").read_bytes())
            retained = {p["actual_path"].lower() for p in closure["external"]}
            details[label] = {"plan": digest(directory / "capture-plan.json"),
                              "closure": digest(directory / "compile-closure.json"),
                              "external_originals": len(retained), "projects": []}
            for project in closure["projects"]:
                refs = project["evaluation"]["Items"]["ReferencePath"]
                missing = {r["FullPath"].lower() for r in refs
                           if not Path(r["FullPath"]).is_relative_to(OLD)
                           and r["FullPath"].lower() not in retained}
                details[label]["projects"].append({"project": project["project"],
                    "references": len(refs), "missing_external": sorted(missing),
                    "recorded_analyzers": len(project.get("analyzers", [])), "argv": project["argv"]})
        save(evidence / "prior-audit.json", details)
        with boundaries(ROOT, evidence / "environment-boundaries", save):
            prepare_environment(Path("D:/AI/Workspaces/NewFitlab"), ROOT, {"references": True},
                                project="docs/requests/T174/Capture.csproj", output=evidence / "prepare")
        environment = {**os.environ, **stored_environment(ROOT)}
        run([sys.executable, str(HERE / "build_identity.py"), round_name], evidence / "identity-build.json",
            environment)
        from workboard.reference_bundle import identity
        save(HERE / "identity.json", identity(ROOT, "docs/requests/T174/capture-plan.json"))
        sdk = json.loads((ROOT / ".tools/environment/current.json").read_bytes())["sdk"]
        run([sdk, str(HERE / "bin/Release/net10.0/Capture.dll"), "--provenance", str(ROOT),
             str(evidence / "proof")], evidence / "proof-run.json", environment)
        save(evidence / "result.json", {"passed": True, "acceptance_evidence": False,
                                       "capture_executed": False, "approved": False})
    finally:
        archive(evidence)
        after = snapshot()
        save(evidence / "prior-after.json", after)
        save(evidence / "prior-preservation.json", {"unchanged": before == after,
                                                   "files": len(before), "before": digest(
                                                       evidence / "prior-before.json"),
                                                   "after": digest(evidence / "prior-after.json")})
        assert before == after, "Prior bytes changed; preserve and investigate"


if __name__ == "__main__":
    main()
