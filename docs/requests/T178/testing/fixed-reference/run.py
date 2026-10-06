"""One <=120s raw public-helper feasibility run, no restore/reference/production build."""
import hashlib
import json
import os
from pathlib import Path
import sys
import time

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[4]
sys.path.insert(0, str(ROOT / "scripts"))
sys.path.insert(0, str(ROOT / "docs/requests/T174"))
from source_process import capture, artifact
from workboard.processes import execute
from workboard.resources import ValidationSlot


def save(path, value):
    assert not path.exists(), "Preserve original evidence: " + str(path)
    path.write_text(json.dumps(value, ensure_ascii=True, indent=2) + "\n", encoding="utf-8")


def child():
    began = time.monotonic()
    evidence = HERE / "probe-1"
    prepared = json.loads((ROOT / ".tools/environment/current.json").read_bytes())
    assert prepared["passed"] and prepared["sdk_version"] == "10.0.401"
    environment = {**os.environ, **prepared["environment"]}
    sdk = Path(prepared["sdk"])
    csc = sdk.parent / "sdk/10.0.401/Roslyn/bincore/csc.dll"
    framework = sdk.parent / "shared/Microsoft.NETCore.App/10.0.12"
    refs = sorted((sdk.parent / "packs/Microsoft.NETCore.App.Ref/10.0.12/ref/net10.0").glob("*.dll"))
    assert refs
    raw = ROOT / "oracle/raw"
    fixture = ROOT / "tests/fixtures/eve-static-data/files/tests/fixtures/eve-static-3503375"
    proof_path = ROOT / "docs/requests/T174/investigation/round16/proof/runtime.json"
    proof = json.loads(proof_path.read_bytes())
    pair = next(p for p in proof["Pairs"] if p["Slot"] == "raw-oracle")
    dll, pdb = raw / "bin/NEngine.Core.dll", raw / "bin/NEngine.Core.pdb"
    assert artifact(dll)["sha256"] == pair["DllSha256"]
    assert artifact(pdb)["sha256"] == pair["PdbSha256"]
    documents = [d for d in pair["Documents"] if (d["Source"] or "").endswith(
        ("Dogma/EvePropulsion.cs", "Dogma/DogmaGraph.cs", "Core/Attributes.cs", "Dogma/EveFitting.cs"))]
    assert len(documents) == 4
    for document in documents:
        assert artifact(ROOT / document["Source"])["sha256"] == document["Sha256"]
    paths = [HERE / "Probe.cs", Path(__file__), ROOT / "docs/requests/T174/source_process.py",
             ROOT / "scripts/workboard/processes.py", ROOT / "scripts/workboard/resources.py",
             ROOT / ".tools/environment/current.json", dll, pdb, raw / "bin/NEngine.Core.deps.json",
             raw / "ORACLE.json", proof_path, sdk, csc,
             csc.with_suffix(".deps.json"), csc.with_suffix(".runtimeconfig.json")]
    paths += [ROOT / d["Source"] for d in documents]
    paths += sorted(framework.glob("*")) + refs
    paths += sorted((sdk.parent / "host/fxr/10.0.12").glob("*"))
    paths += [fixture / n for n in ("types.jsonl", "groups.jsonl", "typeDogma.jsonl",
                                   "dogmaEffects.jsonl", "dogmaAttributes.jsonl")]
    before = [artifact(p) for p in paths if p.is_file()]
    save(evidence / "identity-before.json", {"files": before, "source_pdb_pair": pair,
         "environment": prepared["environment"], "sdk_version": prepared["sdk_version"],
         "frozen_commit": "d45e7547f6daba2a9d94707ac30d85b2e60b59c8",
         "boundary": "untouched original raw DLL; new standalone helper harness, not admitted fitting"})
    output = HERE / "Probe.dll"
    assert not output.exists()
    config = HERE / "Probe.runtimeconfig.json"
    save(config, {"runtimeOptions": {"tfm": "net10.0", "framework": {
        "name": "Microsoft.NETCore.App", "version": "10.0.12"}, "rollForward": "Disable"}})
    argv = [str(sdk), str(csc), "-noconfig", "-nostdlib+", "-target:exe", "-nullable:enable",
            "-langversion:latest", "-debug:portable", "-out:" + str(output),
            "-reference:" + str(dll), *["-reference:" + str(p) for p in refs], str(HERE / "Probe.cs")]
    result = capture(argv, ROOT, evidence, "compile", save, environment=environment, timeout=35)
    assert result.returncode == 0, "Helper harness compilation failed; no retry"
    remaining = 105 - (time.monotonic() - began)
    assert remaining > 0
    result = capture([str(sdk), str(output), str(fixture), str(dll)], ROOT, evidence,
                     "public-helper", save, environment=environment, timeout=remaining)
    assert result.returncode == 0, "Public helper probe failed; no retry"
    actual = json.loads(result.stdout.decode("utf-8", errors="strict"))
    assert actual["Runtime"]["RuntimeVersion"] == "10.0.12"
    loaded = next(a for a in actual["Runtime"]["Assemblies"] if a["Name"].startswith("NEngine.Core,"))
    assert Path(loaded["Location"]).resolve() == dll.resolve()
    assert loaded["File"]["Sha256"] == pair["DllSha256"]
    after = [artifact(Path(p["expected_path"])) for p in before]
    save(evidence / "identity-after.json", {"files": after, "same_bytes": before == after})
    assert before == after
    save(evidence / "result.json", {"standalone_public_helper_passed": True,
         "full_fitting_passed": None, "acceptance_evidence": False,
         "compile_cases": len(actual["Cases"]), "formula_cases": len(actual["Formulas"]),
         "natural_cases": [c["TypeId"] for c in actual["Cases"] if c["Label"] == "natural"],
         "stdout": artifact(evidence / "public-helper.stdout.bin"),
         "receipts": [artifact(evidence / n) for n in ("compile.json", "public-helper.json")],
         "before": artifact(evidence / "identity-before.json"),
         "after": artifact(evidence / "identity-after.json"), "seconds": time.monotonic() - began})


def main():
    evidence = HERE / "probe-1"
    evidence.mkdir(exist_ok=False)
    argv = [sys.executable, str(Path(__file__)), "--child"]
    try:
        with ValidationSlot(ROOT, "T900-B-public-propulsion-helper", "heavy", wait_seconds=0) as slot:
            save(evidence / "resource-slot-pointer.json", {"path": str(slot.path)})
            result = execute(argv, ROOT, evidence / "supervisor.log", 115, slot=slot)
            save(evidence / "supervisor.json", {"argv": argv, **result,
                 "diagnostic": artifact(evidence / "supervisor.log")})
            assert result["exit_code"] == 0 and not result["timed_out"], "Actual probe failed"
        save(evidence / "slot-release.json", {"path": str(slot.path),
             "receipt": json.loads(slot.path.read_bytes()), "file": artifact(slot.path)})
    except BaseException as error:
        save(evidence / "failure.json", {"type": type(error).__name__, "error": str(error),
             "notes": list(getattr(error, "__notes__", [])),
             "diagnostic": artifact(evidence / "supervisor.log"),
             "slot": None if "slot" not in locals() else json.loads(slot.path.read_bytes())})
        raise


if __name__ == "__main__":
    child() if "--child" in sys.argv else main()
