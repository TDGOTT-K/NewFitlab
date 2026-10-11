"""Reproduce the frozen fleet demo, then sample both engines without changing the legacy checkout."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tarfile
import time
import math
from collections import Counter
from datetime import datetime

from convert import convert

ROOT = Path(__file__).resolve().parents[3]
PIN = "d45e7547"


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def save(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False, allow_nan=False) + "\n", encoding="utf-8")


def run(command, cwd, env=None):
    result = subprocess.run(list(map(str, command)), cwd=cwd, env=env, capture_output=True, timeout=600)
    output = result.stdout.decode("utf-8-sig", "replace")
    if result.returncode:
        raise RuntimeError(output + result.stderr.decode("utf-8-sig", "replace"))
    return output


def prepare(args, env, dotnet):
    work = args.work.resolve()
    work.mkdir(parents=True, exist_ok=False)
    commit = run(["git", "rev-parse", PIN], args.legacy).strip()
    archive = work / "source.tar"
    run(["git", "archive", "--format=tar", f"--output={archive.as_posix()}", commit,
         "src", "scripts", "examples", "Directory.Build.props", "global.json", "NuGet.Config", "tests/fixtures"],
        args.legacy)
    source = work / "source"
    source.mkdir()
    with tarfile.open(archive) as stream:
        for member in stream.getmembers():
            if not (source / member.name).resolve().is_relative_to(source) or not (member.isfile() or member.isdir()):
                raise ValueError("Unexpected archive path or link")
        stream.extractall(source)
    # The original scripts resolve the SDK relative to their own root. Only the fresh export receives a junction.
    sdk_link = source / ".tools/dotnet"
    sdk_link.parent.mkdir()
    link_command = f"New-Item -ItemType Junction -Path '{sdk_link}' -Target '{dotnet.parent}'"
    run(["pwsh", "-NoProfile", "-Command", link_command], ROOT, env)
    data = args.data.resolve()
    print("Regenerating the original 2/8/32 demo (including actual JS and recovery checks)", flush=True)
    log = run(["pwsh", "-NoProfile", "-File", source / "scripts/fleet-script-demo.ps1",
               "-DataDirectory", data, "-OutputDirectory", "artifacts/demo"], source, env)
    (work / "prepare.log").write_text(log, encoding="utf-8")
    cli = source / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"
    request = read(source / "artifacts/demo/32/request.json")
    import copy
    request["id"] = "fleet-script-100"
    request["participants"] = [copy.deepcopy(request["participants"][i % 2]) for i in range(100)]
    for i, pilot in enumerate(request["participants"]):
        pilot["id"] = f"ship{i}"
        pilot["position"]["x"] = (i // 2) * 3000 + (i % 2) * 1000
    directory = source / "artifacts/demo/100"
    save(directory / "request.json", request)
    # The official assembler admits at most 32 conventional ships. Scale its actual 2-ship output verbatim.
    base = read(source / "artifacts/demo/2/scenario.json")

    def rename(value, old, new):
        if isinstance(value, str):
            return value.replace(old, new)
        if isinstance(value, list):
            return [rename(v, old, new) for v in value]
        if isinstance(value, dict):
            return {rename(k, old, new): rename(v, old, new) for k, v in value.items()}
        return value

    scenario = copy.deepcopy(base)
    scenario["id"] = "fleet-script-100"
    scenario["ships"], scenario["attributes"]["objects"] = [], []
    for i in range(100):
        old, new = f"ship{i % 2}", f"ship{i}"
        ship = rename(base["ships"][i % 2], old, new)
        ship["position"]["x"] = (i // 2) * 3000 + (i % 2) * 1000
        scenario["ships"].append(ship)
        scenario["attributes"]["objects"].extend(
            rename(obj, old, new) for obj in base["attributes"]["objects"] if old in obj["id"])
    save(directory / "scenario.json", scenario)
    save(work / "identity.json", {"legacyCommit": commit, "newBaseCommit": run(["git", "rev-parse", "HEAD"], ROOT),
                                 "sdk": run([dotnet, "--version"], ROOT).strip(), "legacyData": str(data)})
    print(f"Prepared {work}", flush=True)


def mechanics(directory, count):
    events = [json.loads(line) for line in (directory / "events.jsonl").read_text(encoding="utf-8-sig").splitlines()]
    counts = Counter(e["kind"] for e in events)
    damage = sum(t["appliedHitpoints"] for t in read(directory / "damage-accounting.json")["targets"])
    if counts["ControllerFault"] or counts["TurretResolved"] != 9 * count or counts["LockCompleted"] != count:
        raise ValueError(f"Legacy combat failed: {counts}")
    if damage <= 0:
        raise ValueError("No legacy applied damage")
    checkpoint = read(directory / "checkpoint.json")
    last_shields = {}
    for event in events:
        if event["kind"] == "LayeredDamageResolved":
            last_shields[event["targetId"]] = event["layeredDamage"]["defense"]["layers"][0]["hitpoints"]
    recovery = sum(s["defense"]["layers"][0]["hitpoints"] - last_shields[s["id"]]
                   for s in checkpoint["world"]["ships"])
    if recovery <= 0:
        raise ValueError("No legacy shield recharge")
    return {"counts": dict(counts), "appliedDamage": damage, "stateHash": checkpoint["stateHash"],
            "eventHash": hashlib.sha256((directory / "events.jsonl").read_bytes()).hexdigest(),
            "finalCapacitor": sum(s["capacitor"] for s in checkpoint["world"]["ships"]),
            "shieldRecovery": recovery}


def legacy_sample(source, directory, count, sample, dotnet, env):
    profile = directory / "profile"
    sample_env = dict(env, NENGINE_PROFILE_DIRECTORY=str(profile)) if sample else dict(env)
    if not sample:
        sample_env.pop("NENGINE_PROFILE_DIRECTORY", None)
    start = time.perf_counter()
    run([dotnet, source / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll", "run",
         "--scenario", source / f"artifacts/demo/{count}/scenario.json", "--policy", "examples/fleet-duelist.js",
         "--ticks", "8", "--out", directory / "run"], source, sample_env)
    result = {"ships": count, "sample": sample, "wallMs": (time.perf_counter() - start) * 1000,
              "profiles": [read(p) for p in profile.glob("*.json")] if sample else []}
    result.update(mechanics(directory / "run", count))
    return result


def sample(args, env, dotnet):
    work, source = args.work.resolve(), args.work.resolve() / "source"
    destination = work / ("samples-" + datetime.now().strftime("%Y%m%d-%H%M%S"))
    destination.mkdir()
    # Both engines use identical GC settings. Fresh processes include cold per-process JIT, even after warmup.
    env = dict(env, DOTNET_gcConcurrent="0")
    env.pop("NENGINE_PROFILE_DIRECTORY", None)
    machine = run(["pwsh", "-NoProfile", "-Command",
                   "$cpu=Get-CimInstance Win32_Processor; $os=Get-CimInstance Win32_OperatingSystem; "
                   "@{cpu=$cpu.Name;cores=$cpu.NumberOfCores;logical=$cpu.NumberOfLogicalProcessors;"
                   "os=$os.Caption;build=$os.BuildNumber;power=(powercfg /getactivescheme);"
                   "processes=@(Get-Process | Sort-Object CPU -Descending | Select-Object -First 12 "
                   "ProcessName,Id,CPU)} | ConvertTo-Json -Depth 4"], ROOT)
    save(destination / "machine.json", json.loads(machine))
    legacy_results, new_results = [], []
    for count in (2, 8, 32, 100):
        converted = convert(read(source / f"artifacts/demo/{count}/scenario.json"),
                            read(source / f"artifacts/demo/{count}/request.json"))
        save(destination / f"converted-{count}.json", converted)
    print("Running the original phase profiler (2/8/32; warmup + three profiled samples)", flush=True)
    profile_relative = "artifacts/profile-" + destination.name
    log = run(["pwsh", "-NoProfile", "-File", source / "scripts/fleet-phase-profile.ps1",
               "-ScenarioDirectory", "artifacts/demo", "-OutputDirectory", profile_relative], source, env)
    (destination / "phase-profile.log").write_text(log, encoding="utf-8")
    for result in read(source / profile_relative / "summary.json")["cases"]:
        count, index = result["ships"], result["sample"]
        result.update(mechanics(source / profile_relative / f"{count}-{index}/run", count))
        legacy_results.append(result)
    for index in range(4):
        print(f"Legacy 100 ships sample {index}", flush=True)
        try:
            result = legacy_sample(source, destination / f"legacy-100-{index}", 100, index, dotnet, env)
        except RuntimeError as error:
            # This is an explicit frozen admission limit, not a timing sample or a failed combat result.
            if "INVALID_SCENARIO" not in str(error) or "1..32 unique ships" not in str(error):
                raise
            save(destination / "legacy-100-unavailable.json", {"ships": 100, "error": str(error)})
            break
        legacy_results.append(result)
    cli = ROOT / "tools/capture/legacy-bench/bin/Release/net10.0/legacy-bench.dll"
    for count in (2, 8, 32, 100):
        for index in range(4):
            start = time.perf_counter()
            output = run([dotnet, cli, destination / f"converted-{count}.json", ROOT / ".cache/static/current.bin"],
                         ROOT, env)
            result = json.loads(output)
            result.update(sample=index, wallMs=(time.perf_counter() - start) * 1000)
            new_results.append(result)
        print(f"NewFitlab {count} ships checked", flush=True)
    for results in (legacy_results, new_results):
        for count in (2, 8, 32, 100):
            hashes = {r["stateHash"] for r in results if r["ships"] == count}
            if results is legacy_results and count == 100 and (destination / "legacy-100-unavailable.json").exists():
                continue
            if len(hashes) != 1:
                raise ValueError("Nondeterministic sample state")
    for old in legacy_results:
        fresh = next(r for r in new_results if r["ships"] == old["ships"] and r["sample"] == old["sample"])
        for name in ("appliedDamage", "shieldRecovery"):
            if not math.isclose(old[name], fresh[name], rel_tol=1e-9):
                raise ValueError(f"Different actual combat outcome: {old['ships']} ships {name}")
    result = {"identity": read(work / "identity.json"), "machine": json.loads(machine),
              "sampledAt": datetime.now().astimezone().isoformat(),
              "newCommit": run(["git", "rev-parse", "HEAD"], ROOT).strip(),
              "gcConcurrent": False, "legacy": legacy_results, "new": new_results}
    unavailable = destination / "legacy-100-unavailable.json"
    if unavailable.exists():
        result["legacy100Unavailable"] = read(unavailable)
    save(destination / "results.json", result)
    print(destination / "results.json", flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--legacy", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--data", type=Path)
    parser.add_argument("--work", type=Path, required=True, help="Fresh directory for --prepare; retained for sampling")
    parser.add_argument("--prepare", action="store_true")
    args = parser.parse_args()
    args.data = args.data or args.legacy / "artifacts/sde-mutation-index-002"
    dotnet = args.legacy / ".tools/dotnet/dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    if args.prepare:
        prepare(args, env, dotnet)
    else:
        sample(args, env, dotnet)


if __name__ == "__main__":
    main()
