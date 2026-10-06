"""Minimum ordinary mining source production builds using the existing prepared environment and gate."""
import sys
from pathlib import Path

sys.path.insert(0, "scripts")
from workboard.environment import stored_environment
from workboard.model import git, write_json
from workboard.processes import execute
from workboard.resources import ValidationSlot

root = Path.cwd()
output = root / "docs/requests/T194/production"
sdk = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet/dotnet.exe")
environment = stored_environment(root)
suffix = sys.argv[1] if len(sys.argv) > 1 else ""
for project in ["Admission", "Host"]:
    command = [str(sdk), "build", f"src/NEngine.{project}/NEngine.{project}.csproj", "-c", "Release",
               "--no-restore", "-m:1", "--nologo", "-v:minimal", "-p:UseSharedCompilation=false",
               "-p:RestoreLockedMode=true"]
    with ValidationSlot(root, "T194-" + project, "heavy") as slot:
        result = execute(command, root, output / (project + ".build" + suffix + ".log"), 120,
                         environment=environment, slot=slot)
    receipt = {"command": command, "result": result, "slot": str(slot.path),
               "base": git(root, "rev-parse", "HEAD").strip(), "source_state": "uncommitted T194 production delta"}
    write_json(output / (project + ".build" + suffix + ".json"), receipt)
    print(receipt, flush=True)
    if result["exit_code"] != 0 or result["timed_out"]:
        sys.exit(1)
