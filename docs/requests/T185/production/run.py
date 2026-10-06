"""Bounded T185 observer and minimum production compiles using the prepared shared environment."""
import hashlib
import json
import sys
from pathlib import Path

sys.path.insert(0, "scripts")
from workboard.environment import stored_environment
from workboard.model import git, write_json
from workboard.processes import execute
from workboard.resources import ValidationSlot

root = Path.cwd()
output = root / "docs/requests/T185/production"
sdk_root = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45/.tools/dotnet")
sdk = sdk_root / "dotnet.exe"
protected = Path("D:/AI/Workspaces/OrchestratorPilot/newfitlab/state/worktrees/newfitlab/newfitlab-5")
reference = protected / "docs/requests/T900/rolling-source-preflight/D-combat-drone-no-target"
reference /= "run-6beda276907143e2a3b27e7910d0a182"
core = reference / "binary/NEngine.Core.dll"
store = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45/artifacts/sde-mutation-index-002")
environment = stored_environment(root)


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def run(name, command, extra=None):
    with ValidationSlot(root, "T185-" + name, "heavy") as slot:
        result = execute([str(arg) for arg in command], root, output / (name + ".log"), 120,
                         environment=environment, slot=slot)
    receipt = {"command": [str(arg) for arg in command], "result": result, "slot": str(slot.path),
               "base": git(root, "rev-parse", "HEAD").strip(), **(extra or {})}
    write_json(output / (name + ".json"), receipt)
    print(json.dumps(receipt, ensure_ascii=False), flush=True)
    if result["exit_code"] != 0 or result["timed_out"]:
        sys.exit(1)


if sys.argv[1] == "public":
    source = output / "PublicEnergy.cs"
    lines = source.read_text(encoding="utf-8").splitlines()
    assert len(lines) <= 400 and max(map(len, lines)) <= 120
    binary = output / "PublicEnergy.dll"
    command = [sdk, "exec", sdk_root / "sdk/10.0.401/Roslyn/bincore/csc.dll", "-nologo", "-target:exe",
               "-langversion:preview", "-nullable:enable", "-out:" + str(binary), "-r:" + str(core)]
    command += ["-r:" + str(p) for p in sorted((sdk_root / "packs/Microsoft.NETCore.App.Ref/10.0.12"
                                               / "ref/net10.0").glob("*.dll"))]
    run("public-observer.build", command + [source])
    paths = [core, reference / "binary/NEngine.Core.pdb", reference / "requests/original.json",
             store / "manifest.json"]
    before = {str(p): digest(p) for p in paths}
    command = [sdk, "exec", "--runtimeconfig", reference / "binary/PublicCombatDrone.runtimeconfig.json",
               binary, store, reference / "requests/original.json", output, core]
    run("public.receipt", command, {"protected_hashes": before, "observer_source_sha256": digest(source),
                                   "observer_binary_sha256": digest(binary),
                                   "store_source": json.loads((store / "manifest.json").read_bytes())["source"]})
    after = {str(p): digest(p) for p in paths}
    assert before == after
    receipt = json.loads((output / "public.receipt.json").read_bytes())
    write_json(output / "public.receipt.json", {**receipt, "protected_unchanged": True})
elif sys.argv[1] == "build":
    for project in ["Admission", "Host"]:
        command = [sdk, "build", f"src/NEngine.{project}/NEngine.{project}.csproj", "-c", "Release",
                   "--no-restore", "-m:1", "--nologo", "-v:minimal", "-p:UseSharedCompilation=false",
                   "-p:RestoreLockedMode=true"]
        suffix = sys.argv[2] if len(sys.argv) > 2 else ""
        run(project + ".build" + suffix, command, {"source_state": "uncommitted T185 production delta"})
else:
    raise ValueError("Expected public or build")
