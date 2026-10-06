"""One bounded existing-board probe: offline SDK compilation and unmodified PUBLIC frozen calls."""
import hashlib
import json
import os
import shutil
import subprocess
import sys
import time
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
OWN = Path(__file__).resolve().parent
PIN = "7b773d4286adf03bffe733a382cbabbea79738c1"


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def save(path, value):
    path.write_bytes((json.dumps(value, indent=2, ensure_ascii=True) + "\n").encode("utf-8"))


def git_bytes(path):
    return subprocess.check_output(["git", "show", PIN + ":" + path], cwd=ROOT)


def run_child(argv, cwd, stem, timeout):
    start = time.time()
    with stem.with_suffix(".stdout.bin").open("wb") as out, stem.with_suffix(".stderr.bin").open("wb") as err:
        process = subprocess.Popen(argv, cwd=cwd, stdout=out, stderr=err)
        timed_out = False
        try:
            exit_code = process.wait(timeout=timeout)
        except subprocess.TimeoutExpired:
            timed_out = True
            process.kill()
            exit_code = process.wait(timeout=5)
    result = {"argv": argv, "cwd": str(cwd), "pid": process.pid, "exit_code": exit_code,
              "timed_out": timed_out, "seconds": time.time() - start}
    for channel in ("stdout", "stderr"):
        path = stem.with_suffix("." + channel + ".bin")
        result[channel] = {"path": str(path), "bytes": path.stat().st_size, "sha256": sha(path.read_bytes())}
    save(stem.with_suffix(".receipt.json"), result)
    return result


run = OWN / ("run-" + uuid.uuid4().hex)
run.mkdir()
original = run / "original"
original.mkdir()
manifest_path = "tests/fixtures/eve-static-data/manifest.json"
manifest_raw = git_bytes(manifest_path)
(original / "manifest.json").write_bytes(manifest_raw)
manifest = json.loads(manifest_raw)
inventory, occurrences = [], []
for entry in manifest["files"]:
    path = entry["path"]
    source = "tests/fixtures/eve-static-data/files/" + path
    raw = git_bytes(source)
    assert sha(raw) == entry["sha256"]
    target = original / "files" / path
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(raw)
    inventory.append({"path": path, "source": source, "bytes": len(raw), "sha256": sha(raw),
                      "git_blob": subprocess.check_output(["git", "rev-parse", PIN + ":" + source],
                                                           cwd=ROOT, text=True).strip()})
    if path.endswith(".jsonl"):
        for line, raw_line in enumerate(raw.splitlines(), 1):
            row = json.loads(raw_line)
            occurrences.append({"file": path, "line": line, "key": row["_key"],
                                "raw_line_sha256": sha(raw_line), "raw_line": raw_line.decode("utf-8")})
assert len(inventory) == 31
requests = run / "requests"
requests.mkdir()
request_source = "tests/NEngine.Integration.Tests/Dogma/Fixtures/caracal-heavy-example-skills.request.json"
original_request = git_bytes(request_source)
(requests / "original.json").write_bytes(original_request)
controls = []
for name, count in (("natural-single", 1), ("natural-no-target", 0), ("natural-two-targets", 2)):
    request = json.loads(original_request)
    request["skills"]["20211"] = 1
    for ordinal in range(count):
        assert request["items"][ordinal]["typeId"] == 501
        assert request["items"][ordinal]["chargeTypeId"] == 209
        request["items"][ordinal]["typeId"] = 2410
    raw = (json.dumps(request, ensure_ascii=False, separators=(",", ":")) + "\n").encode("utf-8")
    (requests / (name + ".json")).write_bytes(raw)
    controls.append({"id": name, "label": "NATURAL SDE; REQUEST-ONLY VARIANT", "altered_sde": [],
                     "original_request_sha256": sha(original_request), "request_sha256": sha(raw),
                     "changes": [{"path": "/skills/20211", "before": None, "after": 1}] +
                     [{"path": "/items/" + str(i) + "/typeId", "before": 501, "after": 2410}
                      for i in range(count)]})
save(run / "original-files.json", inventory)
save(run / "original-occurrences.json", occurrences)
save(run / "request-controls.json", controls)
prepared = json.loads((ROOT / ".tools/environment/current.json").read_bytes())
assert prepared["passed"] and prepared["sdk_version"] == "10.0.401"
sdk = Path(prepared["sdk"])
output = run / "binary"
output.mkdir()
core = ROOT / "oracle/raw/bin/NEngine.Core.dll"
reference_pack = sdk.parent / "packs/Microsoft.NETCore.App.Ref/10.0.12/ref/net10.0"
assert reference_pack.is_dir(), str(reference_pack)
csc = sdk.parent / "sdk/10.0.401/Roslyn/bincore/csc.dll"
refs = sorted(reference_pack.glob("*.dll"))
argv = [str(sdk), str(csc), "-nologo", "-target:exe", "-langversion:latest", "-nullable:enable",
        "-debug:portable", "-out:" + str(output / "Public1851.dll"),
        *["-r:" + str(path) for path in refs], "-r:" + str(core), str(OWN / "Public1851.cs")]
source_manifest = [{"path": str(path), "sha256": sha(path.read_bytes())}
                   for path in sorted((ROOT / "oracle/raw/src").rglob("*.cs"))]
save(run / "identity-before.json", {"fixed_input_commit": PIN, "actual_harness_checkout_head":
     subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip(),
     "sdk": {"path": str(sdk), "sha256": sha(sdk.read_bytes())},
     "core": {"path": str(core), "sha256": sha(core.read_bytes())},
     "core_pdb_sha256": sha(core.with_suffix(".pdb").read_bytes()), "raw_source_files": source_manifest,
     "prepared_receipt_sha256": sha((ROOT / ".tools/environment/current.json").read_bytes()),
     "compiler": {"path": str(csc), "sha256": sha(csc.read_bytes())},
     "reference_assemblies": [{"path": str(p), "sha256": sha(p.read_bytes())} for p in refs],
     "manifest_sha256": sha(manifest_raw), "source": str(OWN / "Public1851.cs"),
     "source_sha256": sha((OWN / "Public1851.cs").read_bytes()), "no_restore_or_package_changes": True})
compile_result = run_child(argv, ROOT, run / "compiler", 45)
if compile_result["exit_code"] != 0 or compile_result["timed_out"]:
    print(json.dumps({"run": str(run), "phase": "compiler", "receipt": compile_result}))
    sys.exit(1)
for name in ("NEngine.Core.dll", "NEngine.Core.pdb", "NEngine.Core.deps.json"):
    shutil.copyfile(core.parent / name, output / name)
save(output / "Public1851.runtimeconfig.json", {"runtimeOptions": {"tfm": "net10.0",
     "framework": {"name": "Microsoft.NETCore.App", "version": "10.0.0"}}})
runtime_result = run_child([str(sdk), str(output / "Public1851.dll"), str(run)], ROOT, run / "public", 60)
save(run / "identity-after.json", {"core_sha256": sha(core.read_bytes()),
     "core_pdb_sha256": sha(core.with_suffix(".pdb").read_bytes()),
     "raw_source_files": [{"path": v["path"], "sha256": sha(Path(v["path"]).read_bytes())}
                          for v in source_manifest],
     "original_files": [{**v, "current_sha256": sha((original / "files" / v["path"]).read_bytes())}
                        for v in inventory]})
index = [{"path": str(p.relative_to(run)).replace("\\", "/"), "bytes": p.stat().st_size,
          "sha256": sha(p.read_bytes())} for p in sorted(run.rglob("*")) if p.is_file()]
save(run / "artifact-index.json", index)
print(json.dumps({"run": str(run), "runtime": runtime_result, "acceptance_evidence": False}))
sys.exit(runtime_result["exit_code"] or int(runtime_result["timed_out"]))
