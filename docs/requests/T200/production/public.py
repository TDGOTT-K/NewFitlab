"""Two original MJD fits, read-only frozen store/Core; bounded results, no Data or fixture copies."""
import hashlib
import json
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
frozen = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45")
sdk_root = frozen / ".tools/dotnet"
sdk = sdk_root / "dotnet.exe"
protected = Path("D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/worktrees/newfitlab/newfitlab-5")
reference = protected / "docs/requests/T900/rolling-source-preflight/D-combat-drone-no-target"
reference /= "run-6beda276907143e2a3b27e7910d0a182"
core = reference / "binary/NEngine.Core.dll"
store = frozen / "artifacts/sde-mutation-index-002"
environment = stored_environment(root)


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def run(name, command, extra=None):
    with ValidationSlot(root, "T200-personal-MJD-" + name, "heavy") as slot:
        free = shutil.disk_usage(root).free
        if free < 64 * 1024 * 1024:
            raise RuntimeError("T200 launch requires at least 64MiB free; no child launched")
        print(json.dumps({"launch": name, "free_bytes": free}), flush=True)
        result = execute([str(arg) for arg in command], root, output / (name + ".log"), 120,
                         environment=environment, slot=slot)
    receipt = {"command": [str(arg) for arg in command], "result": result, "slot": str(slot.path),
               "base": git(root, "rev-parse", "HEAD").strip(), "launch_free_bytes": free, **(extra or {})}
    write_json(output / (name + ".json"), receipt)
    print(json.dumps({"name": name, "result": result, "slot": str(slot.path)}), flush=True)
    if result["exit_code"] != 0 or result["timed_out"]:
        sys.exit(1)


source = output / "PublicPersonalMicroJump.cs"
lines = source.read_text(encoding="utf-8").splitlines()
assert len(lines) <= 400 and max(map(len, lines)) <= 120
binary = output / "PublicPersonalMicroJump.dll"
paths = [core, reference / "binary/NEngine.Core.pdb", store / "manifest.json"]
paths += [frozen / f"experiments/ship-mjd-inputs/{type_id}-level5.request.json" for type_id in [4383, 33915]]
before = {str(path): digest(path) for path in paths}
command = [sdk, "exec", sdk_root / "sdk/10.0.401/Roslyn/bincore/csc.dll", "-nologo", "-target:exe",
           "-langversion:preview", "-nullable:enable", "-out:" + str(binary), "-r:" + str(core)]
command += ["-r:" + str(path) for path in sorted((sdk_root / "packs/Microsoft.NETCore.App.Ref/10.0.12"
                                              / "ref/net10.0").glob("*.dll"))]
run("public-observer.build-repair", command + [source])
command = [sdk, "exec", "--runtimeconfig", reference / "binary/PublicCombatDrone.runtimeconfig.json",
           binary, store, frozen, output, core]
run("public.receipt", command, {"protected_hashes": before, "observer_source_sha256": digest(source),
                               "observer_binary_sha256": digest(binary)})
assert before == {str(path): digest(path) for path in paths}
receipt = json.loads((output / "public.receipt.json").read_bytes())
write_json(output / "public.receipt.json", {**receipt, "protected_unchanged": True})
assert sum(path.stat().st_size for path in output.iterdir() if path.is_file()) < 1024 * 1024
