"""Bounded ordinary dotnet commands using existing shared resource and Windows Job helpers."""
import argparse
import hashlib
import json
import shutil
import sys
import time
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "scripts"))
from workboard.environment import prepare_environment, source_checkout, stored_environment
from workboard.model import git, write_json
from workboard.processes import execute
from workboard.resources import ValidationSlot


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("operation", choices=("prepare", "build", "test"))
    parser.add_argument("--filter", default="FullyQualifiedName~NativeFitting.Scanners")
    args = parser.parse_args()
    project = "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj"
    if args.operation == "prepare":
        result = prepare_environment(source_checkout(ROOT), ROOT, {"references": True}, project=project)
        print(json.dumps({"prepared": result["passed"], "restore": result["restore"]}))
        return
    assert not git(ROOT, "status", "--porcelain", "--untracked-files=no").strip()
    environment = stored_environment(ROOT)
    sdk = Path(environment["DOTNET_ROOT"]) / "dotnet.exe"
    output = ROOT / "docs/requests/T192/testing/runs" / (args.operation + "-" + uuid.uuid4().hex)
    output.mkdir(parents=True)
    command = [str(sdk), args.operation, project, "--no-restore", "-c", "Release", "-m:1",
               "-p:UseSharedCompilation=false", "-nodeReuse:false"]
    if args.operation == "test":
        command += ["--no-build", "--filter", args.filter, "--logger", "trx",
                    "--results-directory", str(output)]
    receipt = {"root": str(ROOT), "head": git(ROOT, "rev-parse", "HEAD").strip(), "command": command,
               "started": time.time(), "free_before": shutil.disk_usage(ROOT).free, "timeout": 120}
    try:
        with ValidationSlot(ROOT, "T192-" + args.operation, "heavy") as slot:
            receipt["resource_receipt"] = str(slot.path)
            receipt["execution"] = execute(command, ROOT, output / "output.log", 120,
                                           environment=environment, slot=slot)
    except BaseException as error:
        receipt.update(error=str(error), error_type=type(error).__name__)
        raise
    finally:
        receipt.update(finished=time.time(), free_after=shutil.disk_usage(ROOT).free,
                       head_after=git(ROOT, "rev-parse", "HEAD").strip())
        log = output / "output.log"
        receipt["log_sha256"] = hashlib.sha256(log.read_bytes()).hexdigest() if log.exists() else None
        write_json(output / "result.json", receipt)
    if args.operation == "test":
        paths = list(output.glob("*.trx"))
        assert len(paths) == 1, "Expected one real test result"
        counters = ET.parse(paths[0]).find("{*}ResultSummary/{*}Counters").attrib
        receipt["tests"] = {key: int(value) for key, value in counters.items()}
        receipt["trx"] = {"path": str(paths[0]),
                          "sha256": hashlib.sha256(paths[0].read_bytes()).hexdigest()}
        write_json(output / "result.json", receipt)
    print(json.dumps({"receipt": str(output / "result.json"), "execution": receipt["execution"],
                      "tests": receipt.get("tests"), "slot": receipt["resource_receipt"]}))
    assert receipt["head"] == receipt["head_after"]
    if args.operation == "test":
        assert receipt["tests"]["total"] > 0
        assert receipt["tests"]["passed"] == receipt["tests"]["total"]
        assert receipt["tests"]["notExecuted"] == 0
    assert receipt["execution"]["exit_code"] == 0 and not receipt["execution"]["timed_out"]


if __name__ == "__main__":
    main()
