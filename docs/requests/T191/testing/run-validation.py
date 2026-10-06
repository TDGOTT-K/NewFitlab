"""Bounded T191 validation in the existing prepared author and shared heavy queue."""
import argparse
import json
import shutil
import subprocess
import sys
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "scripts"))
from workboard.environment import checkout_environment, sdk_executable
from workboard.processes import execute
from workboard.resources import ValidationSlot

parser = argparse.ArgumentParser()
parser.add_argument("action", choices=("build", "test"))
parser.add_argument("--head", required=True)
parser.add_argument("--filter")
args = parser.parse_args()

def head():
    return subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()

assert head() == args.head
if args.action == "test":
    assert args.filter and args.filter.strip()
sdk, version = sdk_executable(ROOT)
environment = checkout_environment(ROOT, sdk)
environment["NENGINE_CAPTURE_SUCCESS"] = "0"
run = ROOT / "artifacts/T191" / (args.action + "-" + uuid.uuid4().hex)
run.mkdir(parents=True)
command = [str(sdk), args.action, "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj",
           "-c", "Release", "-m:1", "--no-restore", "--nologo", "-v:minimal",
           "-p:UseSharedCompilation=false", "-nodeReuse:false"]
if args.action == "test":
    command += ["--no-build", "--filter", args.filter, "--logger", "trx",
                "--results-directory", str(run / "trx")]
free_before = shutil.disk_usage(ROOT).free
with ValidationSlot(ROOT, "T191-" + args.action, "heavy") as slot:
    assert head() == args.head
    print(json.dumps({"running": True, "head": args.head, "slot": str(slot.path),
                      "run": str(run), "command": command}), flush=True)
    result = execute(command, ROOT, run / "command.log", 120, environment=environment, slot=slot)
result.update(actual_head=args.head, head_after=head(), command=command, root=str(ROOT),
              sdk_version=version, free_before=free_before, free_after=shutil.disk_usage(ROOT).free,
              slot=str(slot.path))
(run / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
print(json.dumps({"run": str(run), "result": result}, indent=2), flush=True)
print((run / "command.log").read_text(encoding="utf-8", errors="replace")[-10000:])
sys.exit(0 if result["exit_code"] == 0 and not result["timed_out"] and head() == args.head else 1)
