"""Minimum personal MJD production builds using existing locked dependencies and shared queue."""
import shutil
import sys
from pathlib import Path

sys.path.insert(0, "scripts")
from workboard.environment import stored_environment
from workboard.model import git, write_json
from workboard.processes import execute
from workboard.resources import ValidationSlot

root = Path.cwd()
output = root / "docs/requests/T200/production"
sdk = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/dotnet.exe")
environment = stored_environment(root)
for project in ["Admission", "Host"]:
    command = [str(sdk), "build", f"src/NEngine.{project}/NEngine.{project}.csproj", "-c", "Release",
               "--no-restore", "-m:1", "--nologo", "-v:minimal", "-p:UseSharedCompilation=false",
               "-p:RestoreLockedMode=true"]
    with ValidationSlot(root, "T200-" + project, "heavy") as slot:
        free = shutil.disk_usage(root).free
        if free < 64 * 1024 * 1024:
            raise RuntimeError("T200 compile launch requires at least 64MiB free")
        print({"launch": project, "free_bytes": free}, flush=True)
        result = execute(command, root, output / (project + ".build.log"), 120,
                         environment=environment, slot=slot)
    receipt = {"command": command, "result": result, "slot": str(slot.path),
               "base": git(root, "rev-parse", "HEAD").strip(), "source_state": "uncommitted T200 production delta",
               "launch_free_bytes": free}
    write_json(output / (project + ".build.json"), receipt)
    print(receipt, flush=True)
    if result["exit_code"] != 0 or result["timed_out"]:
        sys.exit(1)
