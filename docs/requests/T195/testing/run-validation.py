"""Bounded exploration source validation using the existing isolated tree and shared prepared dependencies."""
import argparse
import hashlib
import json
import shutil
import subprocess
import sys
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
MAIN = Path("D:/AI/Workspaces/NewFitlab")
sys.path.insert(0, str(ROOT / "scripts"))
from workboard.environment import checkout_environment, sdk_executable
from workboard.processes import execute
from workboard.resources import ValidationSlot

parser = argparse.ArgumentParser()
parser.add_argument("action", choices=("restore", "build", "test"))
parser.add_argument("--head", required=True)
parser.add_argument("--filter")
args = parser.parse_args()
head = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
assert head == args.head, "Tester checkout changed"
assert not subprocess.check_output(["git", "diff", "50418f602441f444a08030226c7131b9ed9efcd0",
                                   "--", "src"], cwd=ROOT), "Fixed producer source differs"
if args.action == "test":
    assert args.filter and args.filter.strip(), "Require a nonempty bounded filter"
sdk, version = sdk_executable(ROOT)
environment = checkout_environment(ROOT, sdk)
environment.update(NUGET_PACKAGES=str(MAIN / ".tools/nuget-packages"),
                   NUGET_HTTP_CACHE_PATH=str(MAIN / ".tools/nuget-http"))
oracle = MAIN / "oracle/raw/bin"
for name, expected in (("NEngine.Core.dll", "6ffe406ff9278a4dee36c6cc1e60bf7dfbce9bedd0a7daa2bc86f46a89cff31f"),
                       ("NEngine.Core.pdb", "e153023c0dc941a3c6995e159ffaaef4775c63761b07b761ef3eaa6a05a88852")):
    assert hashlib.sha256((oracle / name).read_bytes()).hexdigest() == expected
run = ROOT / "artifacts/T195" / (args.action + "-" + uuid.uuid4().hex)
run.mkdir(parents=True)
command = [str(sdk), args.action, "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj",
           "-p:NEngineOracleDir=" + str(oracle), "-p:UseSharedCompilation=false", "-nodeReuse:false"]
if args.action == "restore":
    command += ["--locked-mode", "--disable-parallel", "--packages", environment["NUGET_PACKAGES"]]
else:
    command += ["-c", "Release", "-m:1", "--no-restore", "--nologo", "-v:minimal"]
if args.action == "test":
    command += ["--no-build", "--filter", args.filter, "--logger", "trx",
                "--results-directory", str(run / "trx")]
free_before = shutil.disk_usage(ROOT).free
with ValidationSlot(ROOT, "T195-" + args.action, "heavy") as slot:
    result = execute(command, ROOT, run / "command.log", 120, environment=environment, slot=slot)
result.update(actual_head=head, head_after=subprocess.check_output(
    ["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip(), command=command, root=str(ROOT),
    sdk_version=version, free_before=free_before, free_after=shutil.disk_usage(ROOT).free, slot=str(slot.path))
(run / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
print(json.dumps({"run": str(run), "result": result}, indent=2), flush=True)
print((run / "command.log").read_text(encoding="utf-8", errors="replace")[-6000:])
sys.exit(0 if result["exit_code"] == 0 and not result["timed_out"] and result["head_after"] == head else 1)
