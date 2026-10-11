"""Opt-in matched preset-lock, script-free benchmark; build first, coordinate quiet time, then sample."""
import argparse
from datetime import datetime
import hashlib
import json
import os
from pathlib import Path
import time

from convert import convert
from matched_compare import compare, fingerprint, validate
from run import ROOT, read, run, save

HERE = Path(__file__).resolve().parent


def ambient():
    command = "$cpu=Get-CimInstance Win32_Processor; $os=Get-CimInstance Win32_OperatingSystem; "
    command += "@{cpu=$cpu.Name;cores=$cpu.NumberOfCores;logical=$cpu.NumberOfLogicalProcessors;"
    command += "os=$os.Caption;build=$os.BuildNumber;power=(powercfg /getactivescheme);"
    command += "totalCpu=(Get-CimInstance Win32_PerfFormattedData_PerfOS_Processor | "
    command += "Where-Object Name -eq '_Total').PercentProcessorTime;"
    command += "processes=@(Get-Process | Sort-Object CPU -Descending | Select-Object -First 16 "
    command += "ProcessName,Id,CPU);dotnet=@(Get-CimInstance Win32_Process | "
    command += "Where-Object Name -eq 'dotnet.exe' | Select-Object ProcessId,CommandLine)} | ConvertTo-Json -Depth 4"
    return json.loads(run(["pwsh", "-NoProfile", "-Command", command], ROOT))


def sample(command, dotnet, env):
    start = time.perf_counter()
    result = json.loads(run([dotnet, *command], ROOT, env))
    result["wallMs"] = (time.perf_counter() - start) * 1000
    validate(result["result"])
    result["workSha256"] = fingerprint(result["result"])
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--work", type=Path, required=True, help="Prepared frozen export from run.py --prepare")
    parser.add_argument("--legacy", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--build", action="store_true", help="Build only; never during a quiet sampling window")
    parser.add_argument("--samples", type=int, default=5, choices=range(3, 11))
    parser.add_argument("--post-provisional", action="store_true", help="Publish first matched 32-ship pair on #392")
    args = parser.parse_args()
    workdir = args.work.resolve()
    source = workdir / "source"
    dotnet = args.legacy / ".tools/dotnet/dotnet.exe"
    core = source / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Core.dll"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_NOLOGO="1", DOTNET_gcConcurrent="0",
               DOTNET_TieredCompilation="0")
    env.pop("NENGINE_PROFILE_DIRECTORY", None)
    if args.build:
        for project, extra in ((HERE, []), (HERE / "matched-legacy", [f"-p:LegacyCore={core}"])):
            print(run([dotnet, "build", project, "-c", "Release", "-m:1", "-p:RestoreLockedMode=true",
                       "-p:UseSharedCompilation=false", *extra], ROOT, env), flush=True)
        return
    destination = workdir / ("matched-" + datetime.now().strftime("%Y%m%d-%H%M%S"))
    destination.mkdir()
    identity = read(workdir / "identity.json")
    identity["newCommit"] = run(["git", "rev-parse", "HEAD"], ROOT).strip()
    identity["legacyCoreSha256"] = hashlib.sha256(core.read_bytes()).hexdigest()
    identity["newAdapterSha256"] = hashlib.sha256((HERE / "bin/Release/net10.0/legacy-bench.dll").read_bytes())
    identity["newAdapterSha256"] = identity["newAdapterSha256"].hexdigest()
    data = {"sampledAt": datetime.now().astimezone().isoformat(), "identity": identity,
            "before": ambient(), "samples": [], "legacy100Unavailable": None,
            "settings": {"gcConcurrent": False, "tieredCompilation": False, "discardedProcesses": 1,
                         "warmSessionsPerProcess": 1, "measuredSessionsPerProcess": 1,
                         "samplesPerSize": args.samples, "capacitorFraction": 0.5}}
    save(destination / "results.json", data)
    for count in (32, 2, 8, 100):
        scenario = source / f"artifacts/demo/{count}/scenario.json"
        converted = convert(read(scenario), read(scenario.with_name("request.json")))
        converted_path = destination / f"converted-{count}.json"
        save(converted_path, converted)
        old_command = [HERE / "matched-legacy/bin/Release/net10.0/matched-legacy.dll", scenario]
        new_command = [HERE / "bin/Release/net10.0/legacy-bench.dll", converted_path,
                       ROOT / ".cache/static/current.bin", "--matched"]
        for index in range(args.samples + 1):
            print(f"Matched {count} ships, pair {index}/{args.samples}", flush=True)
            # Alternate engine order to expose time/order drift; pair zero is the discarded process warm-up.
            pair = {"ships": count, "sample": index}
            for engine in (("legacy", "new") if index % 2 == 0 else ("new", "legacy")):
                command = old_command if engine == "legacy" else new_command
                if engine == "legacy" and data["legacy100Unavailable"]:
                    continue
                try:
                    pair[engine] = sample(command, dotnet, env)
                except RuntimeError as error:
                    if count != 100 or engine != "legacy" or "1..32 unique ships" not in str(error):
                        raise
                    data["legacy100Unavailable"] = str(error)
            if "legacy" in pair:
                compare(pair["legacy"]["result"], pair["new"]["result"])
            for engine in ("legacy", "new"):
                earlier = [p[engine]["workSha256"] for p in data["samples"]
                           if p["ships"] == count and engine in p]
                if earlier and pair.get(engine, {}).get("workSha256") != earlier[0]:
                    raise ValueError(f"Nondeterministic {engine} work")
            data["samples"].append(pair)
            save(destination / "results.json", data)
            if count == 32 and index == 1:
                old, fresh = pair["legacy"]["result"], pair["new"]["result"]
                body = ("Provisional matched #392 experiment: n=1 measured pair after discarded process warm-up "
                        "and one identical untimed session inside each process. Both preset 32 completed locks, "
                        "run NO controllers/JS and advance 0–8 sim-s at identical 1s observation boundaries. "
                        "Capacitor starts at 50% on both. "
                        f"Direct engine loop: legacy {old['loopMs']:.3f}ms vs NewFitlab {fresh['loopMs']:.3f}ms "
                        f"({old['loopMs'] / fresh['loopMs']:.1f}x for this bounded common workload). "
                        f"Observation queries separately: {old['observationMs']:.3f}/{fresh['observationMs']:.3f}ms. "
                        "Both: 288 real shots, 96 damage batches; every shot and boundary state agree; "
                        f"{old['appliedDamage']:.6f} applied HP, {old['capacitorRecovery']:.6f} GJ cap recovery. "
                        "No acquisition/script/sustained-combat speedup claimed. Variance samples in progress; "
                        "original partial/CLI upper-bound data retained separately in PR #396.")
                print(body, flush=True)
                if args.post_provisional:
                    print(run(["gh", "issue", "comment", "392", "--body", body], ROOT), flush=True)
    data["after"] = ambient()
    save(destination / "results.json", data)
    print(destination / "results.json", flush=True)


if __name__ == "__main__":
    main()
