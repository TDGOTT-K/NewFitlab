"""Short ordinary targeted runs, sharing the existing resource queue and Windows Job lifetime."""
import argparse
import hashlib
import json
import shutil
import sys
import uuid
from pathlib import Path

sys.path.insert(0, "scripts")
from workboard.environment import sdk_executable, stored_environment
from workboard.evidence import trx_counts
from workboard.model import git, write_json
from workboard.processes import execute
from workboard.resources import ValidationSlot

parser = argparse.ArgumentParser()
parser.add_argument("kind", choices=["build", "test"])
parser.add_argument("--filter")
args = parser.parse_args()
root = Path.cwd()
sdk, version = sdk_executable(root)
environment = stored_environment(root)
head = git(root, "rev-parse", "HEAD").strip()
paths = list((root / "tests/NEngine.Integration.Tests/NativeFitting/MiningSources").glob("*.cs"))
paths += [root / path for path in git(root, "diff-tree", "--no-commit-id", "--name-only", "-r",
                                   "7f58cc84f4f353d15c7084ab7f792be21e60c6f3").splitlines()]


def sources():
    return {p.relative_to(root).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in paths}


out = root / "docs/requests/T194/testing/runs" / (args.kind + "-" + uuid.uuid4().hex)
out.mkdir(parents=True)
command = [str(sdk), args.kind, "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj",
           "--no-restore", "-c", "Release", "-m:1", "-p:UseSharedCompilation=false", "-nodeReuse:false"]
if args.kind == "test":
    assert args.filter and args.filter.startswith("FullyQualifiedName~")
    command += ["--no-build", "--filter", args.filter, "--logger", "trx", "--results-directory", str(out)]
receipt = {"head": head, "sdk_version": version, "command": command, "source_before": sources(),
           "free_before": shutil.disk_usage(root).free, "passed": False}
try:
    with ValidationSlot(root, "T194-" + args.kind, "heavy") as slot:
        assert head == git(root, "rev-parse", "HEAD").strip()
        receipt["slot"] = str(slot.path)
        receipt["execution"] = execute(command, root, out / "output.log", 120,
                                       environment=environment, slot=slot)
    receipt["source_after"] = sources()
    result = receipt["execution"]
    receipt["passed"] = result["exit_code"] == 0 and not result["timed_out"]
    receipt["passed"] &= receipt["source_before"] == receipt["source_after"]
    if args.kind == "test":
        counts, projects = trx_counts(out)
        receipt["counts"] = counts
        receipt["passed"] &= (projects > 0 and counts["total"] > 0
                              and counts["passed"] == counts["total"]
                              and counts["failed"] == counts["notExecuted"] == 0)
except BaseException as error:
    receipt["error"] = str(error)
    receipt["cancelled"] = isinstance(error, KeyboardInterrupt)
    raise
finally:
    receipt["free_after"] = shutil.disk_usage(root).free
    write_json(out / "result.json", receipt)
    print(json.dumps({"receipt": str(out / "result.json"), **receipt}, ensure_ascii=False), flush=True)
sys.exit(0 if receipt["passed"] else 1)
