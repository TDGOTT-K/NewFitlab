"""Discover an exact bounded original metadata nameset; no engine/test execution."""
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

HEAD = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
METHOD = ("NEngine.Integration.Tests.NativeFitting.WarpSources.WarpSourceRecordingTests."
          "First_six_unclosed_metadata_sources_keep_all_original_assertions")
FIELDS = ("electronicChance", "propulsionChance", "disallowAutoRepeat", "isAssistance", "isWarpSafe", "isOffensive")
parser = argparse.ArgumentParser()
parser.add_argument("--last-five", action="store_true")
parser.add_argument("--first-three", action="store_true")
parser.add_argument("--remaining-two", action="store_true")
parser.add_argument("--stop6441", action="store_true")
parser.add_argument("--stop6442", action="store_true")
args = parser.parse_args()
assert not (args.stop6441 and args.stop6442)
stopped = 6441 if args.stop6441 else 6442 if args.stop6442 else None
assert not stopped or not (args.last_five or args.first_three or args.remaining_two)
if args.last_five:
    METHOD = ("NEngine.Integration.Tests.NativeFitting.WarpSources.WarpSourceRecordingTests."
              "Last_five_unclosed_metadata_sources_keep_all_original_assertions")
    FIELDS = ("falloffAttributeID", "resistanceAttributeID", "fittingUsageChanceAttributeID", "group", "direct-skill")
assert not args.first_three or args.last_five
assert not args.remaining_two or args.last_five
assert not (args.first_three and args.remaining_two)
test_filter = "FullyQualifiedName=" + METHOD
if args.first_three:
    FIELDS = FIELDS[:3]
    test_filter += "&(" + "|".join("DisplayName~" + field for field in FIELDS) + ")"
if args.remaining_two:
    FIELDS = FIELDS[3:]
    test_filter += "&(" + "|".join("DisplayName~" + field for field in FIELDS) + ")"
if stopped:
    METHOD = ("NEngine.Integration.Tests.NativeFitting.WarpSources.WarpSourceBoundaryTests."
              "Existing_stop_effect_metadata_rejects_before_source_reads")
    FIELDS = ("name", "effectCategoryID", "durationAttributeID", "rangeAttributeID")
    test_filter = "FullyQualifiedName=" + METHOD + "&DisplayName~" + str(stopped)
sdk, version = sdk_executable(ROOT)
environment = checkout_environment(ROOT, sdk)
run = ROOT / "artifacts/T191" / ("discover-" + uuid.uuid4().hex)
run.mkdir(parents=True)
command = [str(sdk), "test", "tests/NEngine.Integration.Tests/NEngine.Integration.Tests.csproj", "-c", "Release",
           "--no-build", "--no-restore", "--list-tests", "--filter", test_filter,
           "--nologo", "-v:minimal", "-m:1", "-p:UseSharedCompilation=false", "-nodeReuse:false"]
with ValidationSlot(ROOT, "T191-discover", "heavy") as slot:
    free = shutil.disk_usage(ROOT).free
    assert free >= 1024 * 1024 * 1024
    result = execute(command, ROOT, run / "command.log", 120, environment=environment, slot=slot)
names = [line.strip() for line in (run / "command.log").read_text(encoding="utf-8", errors="replace").splitlines()
         if line.strip().startswith(METHOD + "(")]
assert result["exit_code"] == 0 and not result["timed_out"], result
assert len(names) == len(FIELDS)
assert all(sum('field: "' + field + '"' in n for n in names) == 1 for field in FIELDS), names
assert not stopped or all("stopped: " + str(stopped) + "," in name for name in names)
after = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
assert after == HEAD
result.update(command=command, actual_head=HEAD, head_after=after, sdk_version=version, names=names,
              slot=str(slot.path), free_before=free, free_after=shutil.disk_usage(ROOT).free,
              scope="Discovery only; zero test assertions or engine calls", expected_count=len(FIELDS))
(run / "result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
print(json.dumps({"run": str(run), "result": result}, indent=2))
