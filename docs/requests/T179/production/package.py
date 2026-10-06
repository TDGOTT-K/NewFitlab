"""Read fixed inputs and package producer provenance; never execute reference or tests."""
import hashlib
import json
import subprocess
import sys
from pathlib import Path

OWN = Path(__file__).resolve().parent
ROOT = OWN.parents[3]
BASE = "e90bd5e2f73001bfa2b43293e2a8c32d12c01e6c"
C_PIN = "3685cac16cbfd378aacc4f47e263b9079cf31134"
C_ROOT = Path("D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/worktrees/newfitlab/newfitlab-5")
C_PREFIX = "docs/requests/T900/rolling-source-preflight/C-cloaking/"
HEADS = {
    "T178": "34e412ef1cac74bbd6c47b1b3e1eaf16d594aeb1",
    "T113": "d6916b23cc03c8f788b9f28f993916923d672769",
    "T114": "d6916b23cc03c8f788b9f28f993916923d672769",
    "T115": "d6916b23cc03c8f788b9f28f993916923d672769",
    "T127": "3c621699a8c033c0509c55d174366ff7a747b9c8",
    "T130": "3c621699a8c033c0509c55d174366ff7a747b9c8",
    "T131": "05698936bce0caf7ce111bb5d953133dfa5bdaef",
    "T151": "8b0b7f2d08eb04cdea76eebb2a80efe3b7f8662d",
    "T153": "9a1c04f1e21a2b6072cd5db3d122fe3a4017ac3f",
    "T136": "169ee0d90f2021a8b9f6ab0f9674ce7c056bcb10",
    "T134": "4e002d8b07d4dd96a1c60bdc3255b4bc793e8672",
    "T165": "58186363c54552f3ca47ea1cc799f73c798353c9",
    "T176": "7b773d4286adf03bffe733a382cbabbea79738c1",
    "T170": "9fed045759d9924f07e77b9b4c6ac6f67335486d",
}


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def save(name, value):
    (OWN / name).write_bytes((json.dumps(value, indent=2, ensure_ascii=True) + "\n").encode())


def leaves(pin, paths):
    rows = git("ls-tree", "-r", pin, "--", *paths).decode().splitlines()
    result = []
    for row in rows:
        meta, path = row.split("\t", 1)
        mode, kind, blob = meta.split()
        assert kind == "blob"
        raw = git("cat-file", "blob", blob)
        result.append({"path": path, "mode": mode, "blob": blob,
                       "bytes": len(raw), "sha256": sha(raw)})
    return result


def audit():
    task = next(t for t in json.loads(git("show", BASE + ":docs/plan/tasks.json"))["tasks"]
                if t["id"] == "T179")
    providers = []
    for name, scope in task["consumes"].items():
        expected = leaves(HEADS[name], scope["paths"])
        actual = leaves(BASE, scope["paths"])
        assert expected == actual, name
        providers.append({"provider": name, "head": HEADS[name], **scope, "leaves": expected})
    external = leaves(C_PIN, [C_PREFIX, "docs/requests/T900/T179-contract-proposal.md"])
    assert len(external) == 151
    for entry in external:
        raw = git("cat-file", "blob", entry["blob"])
        assert (C_ROOT / entry["path"]).read_bytes() == raw, entry["path"]
        if entry["path"].endswith(".json"):
            json.loads(raw)
        elif entry["path"].endswith(".jsonl"):
            for line in raw.splitlines():
                if line.strip():
                    json.loads(line)
    index = json.loads(git("show", C_PIN + ":" + C_PREFIX + "ownership-index.json"))
    for entry in index["files"]:
        actual = next(e for e in external if e["path"] == entry["path"])
        assert all(actual[key] == entry[key] for key in ("mode", "blob", "bytes", "sha256"))
    run = C_PREFIX + "run-eb3462b2c41d498ca574a8442d78e34b/"
    manifest = next(e for e in external if e["path"] == run + "derived-source-manifest.json")
    assert manifest["blob"] == "6e5ad387756d1e37d618de89bf4829c3301fe9d5"
    assert manifest["sha256"] == "644f714bd13a86ce294b7b18da16ce508f817bef77b1a397af408ec370a224c9"
    derived = json.loads(git("show", C_PIN + ":" + manifest["path"]))
    for entry in derived["files"]:
        raw = git("show", C_PIN + ":" + run + entry["path"])
        assert len(raw) == entry["bytes"] and sha(raw) == entry["sha256"]
    summary = {}
    for name in ("natural-no-target", "natural-single", "natural-two-targets"):
        path = run + "observations/" + name + "/"
        get = lambda file: json.loads(git("show", C_PIN + ":" + path + file))
        analysis, failures = get("analysis.json"), get("failures.json")
        assert not analysis["Errors"] and not analysis["Warnings"]
        assert all(v is None for v in failures.values()) and get("export-failure.json") is None
        summary[name] = {"edges": get("848-edges.json"), "coverage": get("848-coverage.json"),
                         "roots": len(get("base-traces.json")), "errors": analysis["Errors"]}
    save("input-audit.json", {
        "base": BASE, "providers": providers, "accepted_leaf_count": sum(
            len(p["leaves"]) for p in providers if p["provider"] != "T178"),
        "external_reference": {"commit": C_PIN, "tree": git("rev-parse", C_PIN + "^{tree}").decode().strip(),
                               "original_root": str(C_ROOT), "files": external,
                               "qualified_manifest": manifest,
                               "review2_sha256": "f075c79a12af58fb57cee9ae159a98dd1006480f61b6cb07d18112d1fd5c0026"},
        "complete_reference_bytes_read_and_parsed": True, "public_observations": summary,
        "mandatory_read_objects": leaves(BASE, task["read"]), "role_scopes": task["ao_roles"],
        "frozen_source": [file_identity(ROOT / path) for path in task["oracle_read"]],
        "inherited_expansion_blob": "c27d607d7bd877291c4a5c0c70df1fd11a5dc30e",
        "reference_rerun": False, "acceptance_evidence": False})
    print(json.dumps({"external_files": len(external), "provider_leaves": sum(
        len(p["leaves"]) for p in providers), "public_observations": summary}))


def file_identity(path):
    raw = path.read_bytes()
    return {"path": str(path), "bytes": len(raw), "sha256": sha(raw)}


def copy_receipt(path, relative):
    raw = path.read_bytes()
    destination = OWN / "original-receipts" / relative
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_bytes(raw)
    return {"origin": file_identity(path), "copy": file_identity(destination)}


def package(code):
    subprocess.check_call(["git", "merge-base", "--is-ancestor", code, "HEAD"], cwd=ROOT)
    assert git("rev-parse", code + "^").decode().strip() == BASE
    task = next(t for t in json.loads(git("show", BASE + ":docs/plan/tasks.json"))["tasks"]
                if t["id"] == "T179")
    paths = [p for p in task["ao_roles"]["producer"] if not p.endswith("/")]
    changed = git("diff", "--name-only", BASE, code).decode().splitlines()
    assert sorted(changed) == sorted(paths)
    old = {e["path"]: e for e in leaves(BASE, paths)}
    new = {e["path"]: e for e in leaves(code, paths)}
    delta = [{"path": p, "old": old.get(p), "new": new.get(p),
              "deleted": p not in new} for p in paths]
    for entry in new.values():
        assert sha((ROOT / entry["path"]).read_bytes()) == entry["sha256"]
    common = Path(git("rev-parse", "--git-common-dir").decode().strip())
    slots = [(p, json.loads(p.read_bytes())) for p in (common / "validation/runs").glob("*.json")]
    receipts = []
    prepare = json.loads((ROOT / ".tools/environment/current.json").read_bytes())
    assert prepare["passed"] and prepare["lock_files_unchanged"] and prepare["sdk_version"] == "10.0.401"
    for directory in (ROOT / ".tools/environment").iterdir():
        path = directory / "result.json"
        if path.is_file() and json.loads(path.read_bytes()).get("started") == prepare["started"]:
            files = [copy_receipt(directory / name, "prepare/" + name)
                     for name in ("result.json", "restore.log")]
            slot = [p for p, v in slots if v["checkout"] == str(ROOT) and v["name"] == "prepare"
                    and prepare["started"] - 1 <= v["requested"] <= prepare["finished"]]
            assert len(slot) == 1 and json.loads(slot[0].read_bytes())["state"] == "finished"
            files.append(copy_receipt(slot[0], "prepare/resource.json"))
            receipts.append({"kind": "prepare", "files": files})
    builds = []
    for path in sorted((ROOT / "artifacts/probes").glob("*/result.json")):
        value = json.loads(path.read_bytes())
        assert value["kind"] == "development_build" and value["passed"]
        assert value["head"] == BASE and value["source_before"] == value["source_after"]
        assert value["execution"]["exit_code"] == 0 and not value["execution"]["timed_out"]
        assert value["execution"]["seconds"] <= 120
        assert value["artifacts"]["output.log"] == sha((path.parent / "output.log").read_bytes())
        files = [copy_receipt(path.parent / name, path.parent.name + "/" + name)
                 for name in ("result.json", "output.log")]
        slot = Path(value["resource_receipt"])
        assert json.loads(slot.read_bytes())["state"] == "finished"
        files.append(copy_receipt(slot, path.parent.name + "/resource.json"))
        receipts.append({"kind": "development_build", "project": value["inputs"]["project"],
                         "actual_execution_head": value["head"], "seconds": value["execution"]["seconds"],
                         "fingerprint": value["source_before"]["digest"], "files": files})
        builds.append(value)
    assert len(builds) == 2 and len(receipts) == 3
    assert {b["inputs"]["project"] for b in builds} == {
        "src/NEngine.Admission/NEngine.Admission.csproj", "src/NEngine.Host/NEngine.Host.csproj"}
    all_sources = {}
    for build in builds:
        for path, digest in build["source_before"]["files"].items():
            assert path not in all_sources or all_sources[path] == digest
            all_sources[path] = digest
    for path, digest in all_sources.items():
        assert sha((ROOT / path).read_bytes()) == digest, path
    for path, entry in new.items():
        if path.startswith("src/"):
            assert all_sources[path] == entry["sha256"], path
    inputs = json.loads((OWN / "input-audit.json").read_bytes())
    save("source-index.json", {"base": BASE, "code": code,
         "code_tree": git("rev-parse", code + "^{tree}").decode().strip(),
         "complete_producer_delta": delta, "deletions": [], "providers": inputs["providers"],
         "role_scopes": inputs["role_scopes"],
         "role_baseline_leaf_maps": {role: leaves(BASE, scope)
                                     for role, scope in inputs["role_scopes"].items()},
         "complete_compiled_source_files": all_sources,
         "receipt_origins_and_copies": receipts, "external_reference": inputs["external_reference"],
         "inherited_expansion_blob": inputs["inherited_expansion_blob"]})
    save("delivery.json", {"task": "T179", "producer": "newfitlab-5", "base": BASE,
         "code": code, "tree": git("rev-parse", code + "^{tree}").decode().strip(),
         "worktree": str(ROOT), "source_writes": "STOPPED", "source_scope": delta,
         "compile_receipts": receipts, "source_index": file_identity(OWN / "source-index.json"),
         "input_audit": file_identity(OWN / "input-audit.json"),
         "provider_code": HEADS["T178"], "allow_candidate": True,
         "qualified_reference_commit": C_PIN,
         "reference_review2_sha256": inputs["external_reference"]["review2_sha256"],
         "qualification": inputs["external_reference"]["qualified_manifest"],
         "runtime_identity": {"sdk_version": prepare["sdk_version"],
                              "actual_dotnet": file_identity(Path(prepare["sdk"])),
                              "prepared_environment": prepare["environment"],
                              "runtime_configs": [file_identity(p) for p in sorted(
                                  Path(prepare["sdk"]).parent.glob("sdk/10.0.401/*.runtimeconfig.json"))]},
         "compiled_source_file_count": len(all_sources),
         "compiled_source_digest": builds[0]["source_before"]["digest"],
         "interface_changes": ["internal Classification.CloakingSkill flag",
                               "internal ImperativeCloakingSkill trusted factory",
                               "fixed skill11579/effect848 helper; no public API changes"],
         "risks": ["Independent production differential, boundary and Host tests pending",
                   "Review and formal dependency closure/acceptance pending"],
         "tests_run_by_producer": False, "acceptance_evidence": False,
         "metadata_pin_transport": "Separate full metadata commit SHA delivered by AO; no self-pin",
         "metadata_parent_code": code})
    own = []
    for path in sorted(OWN.rglob("*")):
        if path.is_file() and path.name != "ownership-index.json" and "__pycache__" not in path.parts:
            raw = path.read_bytes()
            own.append({"path": path.relative_to(ROOT).as_posix(), "mode": "100644",
                        "blob": git("hash-object", "--no-filters", str(path)).decode().strip(),
                        "bytes": len(raw), "sha256": sha(raw)})
    save("ownership-index.json", {"scope": "docs/requests/T179/production/", "files": own})
    print(json.dumps({"code": code, "source_index": file_identity(OWN / "source-index.json"),
                      "delivery": file_identity(OWN / "delivery.json"), "receipts": receipts}))


if __name__ == "__main__":
    if sys.argv[1] == "audit":
        audit()
    else:
        assert sys.argv[1] == "package"
        package(sys.argv[2])
