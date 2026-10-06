"""Ordinary bounded commands with the existing shared resource queue and Windows Job."""
import argparse
import json
import shutil
import subprocess
import sys
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
PROVIDER = Path("D:/AI/Workspaces/NewFitlab")
sys.path.insert(0, str(PROVIDER / "scripts"))
from workboard.environment import checkout_environment, prepare_environment, sdk_executable
from workboard.processes import execute
from workboard.resources import ValidationSlot

PROJECT = "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj"
parser = argparse.ArgumentParser()
parser.add_argument("action", choices=("prepare", "build", "test"))
parser.add_argument("--filter")
args = parser.parse_args()
run = ROOT / "artifacts/resumed178" / (args.action + "-" + uuid.uuid4().hex)
run.mkdir(parents=True)
head = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
free_before = shutil.disk_usage(ROOT).free
if args.action == "prepare":
    result = prepare_environment(PROVIDER, ROOT, {"references": True}, project=PROJECT, output=run / "prepare")
else:
    sdk, version = sdk_executable(ROOT)
    environment = checkout_environment(ROOT, sdk)
    command = [str(sdk), args.action, PROJECT, "-c", "Release", "-m:1", "--no-restore",
               "--nologo", "-v:minimal", "-p:UseSharedCompilation=false"]
    if args.action == "test":
        if not args.filter:
            raise ValueError("A nonempty filter is required")
        command += ["--no-build", "--filter", args.filter, "--logger", "trx",
                    "--results-directory", str(run / "trx")]
    with ValidationSlot(ROOT, "T178-" + args.action, "heavy") as slot:
        result = execute(command, ROOT, run / "command.log", 120, environment=environment, slot=slot)
    result.update(command=command, sdk_version=version, environment={k: v for k, v in environment.items()
                                                                  if k != "PATH"})
result.update(actual_head=head, root=str(ROOT), free_before=free_before, free_after=shutil.disk_usage(ROOT).free)
(run / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
summary = {key: result.get(key) for key in ("passed", "exit_code", "timed_out", "seconds", "actual_head",
                                         "free_before", "free_after")}
print(json.dumps({"run": str(run), "result": summary}, indent=2))
if args.action != "prepare":
    print((run / "command.log").read_text(encoding="utf-8", errors="replace")[-6000:])
    sys.exit(0 if result["exit_code"] == 0 and not result["timed_out"] else 1)
