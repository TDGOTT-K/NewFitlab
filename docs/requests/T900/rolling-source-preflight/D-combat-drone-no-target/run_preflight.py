"""One bounded original-public probe, compiler observer only; frozen engine is never rebuilt/restored."""
import json
import shutil
import subprocess
import sys
import time
import uuid
from pathlib import Path

from inputs import OWN, ROOT, PIN, RAW_PIN, TEMPLATE, create, keep, save, sha

sys.path.insert(0, str(ROOT / "scripts"))
from workboard.development import source_snapshot
from workboard.probes import run_probe

CORE_HASH = "6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f"
PDB_HASH = "e153023c0dc941a3c6995e159ffaaef4775c63761b07b761ef3eaa6a05a88852"
HEAD = "0cb7c8694cbf6144abeaf984d86b8b269d02c574"
STOPPED = Path("D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/validation/T179-newfitlab-5/author")
STOPPED_HEAD = "da49dffe1e8e743e2458fe2e5be632e1ece00198"


def git(root, *args):
    return subprocess.check_output(["git", *args], cwd=root).decode().strip()


def runtime_inputs():
    prepared = json.loads((ROOT / ".tools/environment/current.json").read_bytes())
    sdk = Path(prepared["sdk"])
    directories = [sdk.parent / "shared/Microsoft.NETCore.App/10.0.12",
                   sdk.parent / "packs/Microsoft.NETCore.App.Ref/10.0.12/ref/net10.0",
                   sdk.parent / "sdk/10.0.401/Roslyn/bincore"]
    paths = [sdk]
    for directory in directories:
        assert directory.is_dir(), directory
        paths.extend(p for p in directory.rglob("*") if p.is_file())
    return {str(p): {"bytes": p.stat().st_size, "sha256": sha(p.read_bytes())} for p in sorted(set(paths))}


def guard():
    source = source_snapshot(ROOT, "src/NEngine.Admission/NEngine.Admission.csproj")
    assets = json.loads((ROOT / "oracle/raw/ORACLE.json").read_bytes())
    assert assets["commit"] == RAW_PIN and assets["detMathPatched"] is False
    oracle = {p: sha((ROOT / "oracle/raw" / p).read_bytes())
              for p in [*assets["source_files"], *assets["outputs"], "ORACLE.json"]}
    assert git(ROOT, "rev-parse", "HEAD") == HEAD
    assert git(STOPPED, "rev-parse", "HEAD") == STOPPED_HEAD
    assert not git(STOPPED, "status", "--porcelain")
    paths = git(STOPPED, "diff-tree", "--no-commit-id", "--name-only", "-r", PIN).splitlines()
    note = ROOT / "docs/requests/T176/production/composition.json"
    assert sha(note.read_bytes()) == "f6568dccdcec8566928ebb2d622b706696157c1928b800acc2aea1c72e44e81d"
    return {"native_source": source, "raw_source_and_outputs": oracle, "runtime_inputs": runtime_inputs(),
            "head": HEAD, "dirty_composition_sha256": sha(note.read_bytes()), "stopped_head": STOPPED_HEAD,
            "stopped_code_files": {p: sha((STOPPED / p).read_bytes()) for p in paths},
            "observer_sources": {p.name: sha(p.read_bytes()) for p in OWN.iterdir()
                                 if p.suffix in (".py", ".cs")}}


def child(argv, run, name, timeout):
    start = time.time()
    out_path, err_path = run / (name + ".stdout.bin"), run / (name + ".stderr.bin")
    with out_path.open("wb") as out, err_path.open("wb") as err:
        process = subprocess.Popen(argv, cwd=ROOT, stdout=out, stderr=err)
        timed_out = False
        try:
            code = process.wait(timeout=timeout)
        except subprocess.TimeoutExpired:
            timed_out = True
            process.kill()
            code = process.wait(timeout=5)
    result = {"argv": argv, "cwd": str(ROOT), "pid": process.pid, "exit_code": code,
              "timed_out": timed_out, "seconds": time.time() - start,
              "stdout": {"path": out_path.name, "bytes": out_path.stat().st_size,
                         "sha256": sha(out_path.read_bytes())},
              "stderr": {"path": err_path.name, "bytes": err_path.stat().st_size,
                         "sha256": sha(err_path.read_bytes())}}
    save(run / (name + ".receipt.json"), result)
    return result


def prepare_receipts(run, prepared, raw):
    keep(run, "original-receipts/prepared.json", raw)
    for directory in (ROOT / ".tools/environment").iterdir():
        receipt = directory / "result.json"
        if receipt.is_file() and json.loads(receipt.read_bytes()).get("started") == prepared["started"]:
            for name in ("result.json", "restore.log"):
                keep(run, "original-receipts/prepare/" + name, (directory / name).read_bytes())
    common = Path(git(ROOT, "rev-parse", "--git-common-dir"))
    resources = []
    for path in (common / "validation/runs").glob("*.json"):
        value = json.loads(path.read_bytes())
        if (value.get("checkout") == str(ROOT) and value.get("name") == "prepare"
                and prepared["started"] - 1 <= value.get("requested", 0) <= prepared["finished"]):
            resources.append((path, value))
    assert len(resources) == 1 and resources[0][1]["state"] == "finished", resources
    keep(run, "original-receipts/prepare/resource.json", resources[0][0].read_bytes())
    keep(run, "original-receipts/ORACLE.json", (ROOT / "oracle/raw/ORACLE.json").read_bytes())


def execute_public(run):
    before = guard()
    save(run / "source-before.json", before)
    try:
        create(run)
        prepared_raw = (ROOT / ".tools/environment/current.json").read_bytes()
        prepared = json.loads(prepared_raw)
        assert prepared["passed"] and prepared["sdk_version"] == "10.0.401"
        assert prepared["lock_files_unchanged"]
        prepare_receipts(run, prepared, prepared_raw)
        sdk = Path(prepared["sdk"])
        core = ROOT / "oracle/raw/bin/NEngine.Core.dll"
        assert sha(core.read_bytes()) == CORE_HASH and sha(core.with_suffix(".pdb").read_bytes()) == PDB_HASH
        pack = sdk.parent / "packs/Microsoft.NETCore.App.Ref/10.0.12/ref/net10.0"
        csc = sdk.parent / "sdk/10.0.401/Roslyn/bincore/csc.dll"
        refs = sorted(pack.glob("*.dll"))
        template = json.loads((run / "template/identity-before.json").read_bytes())
        actual_refs = [{"path": str(p), "sha256": sha(p.read_bytes())} for p in refs]
        assert actual_refs == template["reference_assemblies"] and refs
        assert sha(sdk.read_bytes()) == template["sdk"]["sha256"]
        assert sha(csc.read_bytes()) == template["compiler"]["sha256"]
        output = run / "binary"
        output.mkdir()
        observer = OWN / "PublicCombatDrone.cs"
        keep(run, "PublicCombatDrone.cs", observer.read_bytes())
        argv = [str(sdk), str(csc), "-nologo", "-target:exe", "-langversion:latest", "-nullable:enable",
                "-debug:portable", "-out:" + str(output / "PublicCombatDrone.dll"),
                *["-r:" + str(p) for p in refs], "-r:" + str(core), str(observer)]
        save(run / "identity-before.json", {"fixture_commit": PIN, "template_commit": TEMPLATE,
             "raw_commit": RAW_PIN, "actual_head": HEAD, "core": str(core), "core_sha256": CORE_HASH,
             "pdb_sha256": PDB_HASH, "sdk": {"path": str(sdk), "sha256": sha(sdk.read_bytes())},
             "compiler": {"path": str(csc), "sha256": sha(csc.read_bytes())},
             "reference_assemblies": actual_refs, "prepared_sha256": sha(prepared_raw),
             "observer_sha256": sha(observer.read_bytes()), "no_new_dependency_or_reference_restore": True})
        compiler = child(argv, run, "compiler", 35)
        if compiler["exit_code"] or compiler["timed_out"]:
            return 1
        for name in ("NEngine.Core.dll", "NEngine.Core.pdb", "NEngine.Core.deps.json"):
            shutil.copyfile(core.parent / name, output / name)
        save(output / "PublicCombatDrone.runtimeconfig.json", {"runtimeOptions": {"tfm": "net10.0",
             "framework": {"name": "Microsoft.NETCore.App", "version": "10.0.0"}}})
        runtime = child([str(sdk), str(output / "PublicCombatDrone.dll"), str(run)], run, "public", 60)
        return runtime["exit_code"] or int(runtime["timed_out"])
    except BaseException as error:
        save(run / "investigation-failure.json", {"type": type(error).__name__, "message": str(error)})
        raise
    finally:
        after = guard()
        save(run / "source-after.json", after)
        assert before == after, "Protected source/runtime/identity changed during investigation"


def main():
    if len(sys.argv) == 3 and sys.argv[1] == "--child":
        return execute_public(Path(sys.argv[2]))
    run = OWN / ("run-" + uuid.uuid4().hex)
    run.mkdir()
    save(OWN / "current-run.json", {"run": str(run), "acceptance_evidence": False})
    result = run_probe(ROOT, [sys.executable, str(Path(__file__).resolve()), "--child", str(run)], 120,
                       source_snapshot=guard, metadata={"investigation": "combat-drone-no-target-public",
                       "fixture_commit": PIN, "raw_commit": RAW_PIN, "own_run": str(run)})
    receipt = Path(result["receipt"])
    for name in ("result.json", "output.log"):
        keep(run, "original-receipts/probe/" + name, (receipt.parent / name).read_bytes())
    slot = Path(result["resource_receipt"])
    assert json.loads(slot.read_bytes())["state"] == "finished"
    keep(run, "original-receipts/probe/resource.json", slot.read_bytes())
    save(run / "original-receipts/receipt-origins.json", {"probe_result": str(receipt),
         "probe_log": str(receipt.parent / "output.log"), "probe_slot": str(slot)})
    print(json.dumps({"run": str(run), "probe": str(receipt), "passed": result["passed"],
                      "exit_code": result["execution"]["exit_code"], "acceptance_evidence": False}))
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    sys.exit(main())
