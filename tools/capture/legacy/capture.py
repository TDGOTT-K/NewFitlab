"""Capture cases/README.md references using the unchanged legacy CLI (Python standard library).
Run: python tools/capture/legacy/capture.py
Builds the frozen commit in the legacy repository's ignored artifacts directory. --cli requires
--commit for an existing build. The default commit is pinned even if the ignored oracle record moves.
Raw CLI outputs and failures remain in the printed artifacts directory; failed cases have no reference.
--reuse-capture reuses verified raw outputs from a previous run, retrying missing CLI results.
"""
import argparse
from collections import Counter
from concurrent.futures import ThreadPoolExecutor, as_completed
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import tarfile
import tempfile
import sys
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import holds
spec = importlib.util.spec_from_file_location("legacy_modes", Path(__file__).with_name("modes.py"))
modes = importlib.util.module_from_spec(spec)
spec.loader.exec_module(modes)
defense_modes = modes.defense_modes
spec = importlib.util.spec_from_file_location("legacy_locking", Path(__file__).with_name("locking.py"))
locking = importlib.util.module_from_spec(spec)
spec.loader.exec_module(locking)
spec = importlib.util.spec_from_file_location("legacy_skills", Path(__file__).with_name("skills.py"))
profiles = importlib.util.module_from_spec(spec)
spec.loader.exec_module(profiles)
ROOT = Path(__file__).resolve().parents[3]
LEGACY = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45")
FROZEN_COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
METRICS = {
    "cpu.used": "resources.cpu.used", "cpu.total": "resources.cpu.capacity",
    "pg.used": "resources.powergrid.used", "pg.total": "resources.powergrid.capacity",
    "calibration.used": "resources.calibration.used",
    "calibration.total": "resources.calibration.capacity",
    "ehp.omni": "defense.effectiveHitpoints",
    "cap.capacity": "capacitorRecharge.capacity",
    "cap.recharge_s": "capacitorRecharge.nominalRechargeSeconds",
    "cap.recharge_peak_gj_s": "capacitorRecharge.peakRecharge",
    "shield.recharge_peak_hp_s": "shieldRecharge.peakRecharge",
    "drone.bay_m3": "resources.droneBay.capacity",
    "drone.bandwidth_total_mbit_s": "resources.droneBandwidth.capacity",
    "speed.max": "motion.maximumSpeedMetersPerSecond",
    "align_s": "motion.fromRestTo75PercentSeconds", "signature": "signatureRadiusMeters",
    "lock.range": "lockingRangeMeters", "lock.scanres": "scanResolution",
    "lock.max_targets": "targetCountLimits.maximum",
    "sensor.radar": "sensorStrengths.radar", "sensor.ladar": "sensorStrengths.ladar",
    "sensor.magnetometric": "sensorStrengths.magnetometric", "sensor.gravimetric": "sensorStrengths.gravimetric",
}
for layer in ("shield", "armor", "hull"):
    METRICS[f"hp.{layer}"] = f"defense.layers.{layer}.hitpoints"
    for damage in ("em", "thermal", "kinetic", "explosive"):
        METRICS[f"resist.{layer}.{damage}"] = f"defense.layers.{layer}.resonances.{damage}"
def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))
def save(path, value):
    path.write_text(json.dumps(value, ensure_ascii=False, allow_nan=False, indent=2) + "\n", encoding="utf-8")
def run(command, cwd, env=None):
    result = subprocess.run(command, cwd=cwd, env=env, capture_output=True, timeout=300)
    if result.returncode:
        message = (result.stderr + result.stdout).decode("utf-8-sig", "replace").strip()
        raise RuntimeError(message)
    return result.stdout.decode("utf-8-sig")
def build(args, dotnet, env, work):
    commit = args.commit or FROZEN_COMMIT
    commit = run(["git", "rev-parse", f"{commit}^{{commit}}"], args.legacy_root).strip()
    if args.cli:
        return args.cli.resolve(), commit
    archive = work / "source.tar"
    run(["git", "archive", "--format=tar", f"--output={archive}", commit,
         "src", "Directory.Build.props", "global.json", "NuGet.Config", "tests/fixtures"], args.legacy_root)
    source = work / "source"
    source.mkdir()
    with tarfile.open(archive) as stream:
        for member in stream.getmembers():
            if not (source / member.name).resolve().is_relative_to(source) or not (member.isfile() or member.isdir()):
                raise ValueError("SOURCE_ARCHIVE: unexpected path or link in git archive")
        stream.extractall(source)
    output = work / "build"
    log = run([str(dotnet), "build", str(source / "src/NEngine.Cli/NEngine.Cli.csproj"),
               "-c", "Release", "-m:1", "--artifacts-path", str(output),
               "-p:UseSharedCompilation=false", "-nr:false"], args.legacy_root, env)
    (work / "build.log").write_text(log, encoding="utf-8")
    return output / "bin/NEngine.Cli/release/NEngine.Cli.dll", commit
def tables(data):
    # Used only to identify paths and enumerate all *published* skills, never to calculate values.
    def load(name):
        with (data / f"{name}.jsonl").open(encoding="utf-8") as stream:
            return {row["_key"]: row for row in map(json.loads, stream)}
    types, groups, dogma = load("types"), load("groups"), load("typeDogma")
    skills = {str(t): 5 for t, row in types.items()
              if row.get("published") and groups[row["groupID"]]["categoryID"] == 16}
    racks = {}
    for t, row in dogma.items():
        slots = [e["effectID"] for e in row.get("dogmaEffects", []) if e["effectID"] in (11, 12, 13, 2663)]
        if len(slots) == 1:
            racks[t] = {11: "low", 12: "high", 13: "med", 2663: "rig"}[slots[0]]
    turrets = {t for t, row in types.items() if row["groupID"] in (53, 55, 74)}
    launchers = {t for t, row in types.items() if row["groupID"] in
                 (506, 507, 508, 509, 510, 511, 524, 771, 1245, 1327, 1562, 1673, 1674)}
    repairs = {}
    for t, row in dogma.items():
        attrs = {a["attributeID"]: a["value"] for a in row.get("dogmaAttributes", [])}
        required = {attrs.get(a) for a in (182, 183, 184, 1285, 1289, 1290)}
        for effect, group, skill, amount, layer in ((27, 62, 3393, 84, "armor"), (4, 40, 3416, 68, "shield")):
            if (types[t]["groupID"] == group and skill in required and amount in attrs and 73 in attrs
                    and any(e["effectID"] == effect and e["isDefault"] for e in row.get("dogmaEffects", []))):
                repairs[t] = layer
    return skills, racks, turrets, launchers, repairs, {t: groups[r["groupID"]]["categoryID"] for t, r in types.items()}
def paths(fit, racks):
    # Native module identities use EFT line numbers; counters must ignore empty slot placeholders.
    result = {"ship": "ship", "pilot": "char"}
    if fit.get("tacticalModeTypeId") is not None:
        result["mode"] = "mode"
    counters = Counter()
    module_paths = {}
    for item in fit["items"]:
        rack = racks[item["typeId"]]
        path = f"{rack}:{counters[rack]}"
        counters[rack] += 1
        module_paths[path] = item
        result["module." + item["id"]] = path
        if item.get("chargeTypeId") is not None:
            result["charge." + item["id"]] = path + "/charge"
    for collection, prefix, label in (("subsystems", "subsystem.", "sub"),
                                      ("implants", "implant.", "implant"), ("boosters", "booster.", "booster")):
        for index, item in enumerate(fit[collection]):
            result[prefix + item["id"]] = f"{label}:{index}"
    drone_groups = {}
    for item in fit["drones"]:
        # One group per EFT line, not one per type: repeated same-type lines remain distinct.
        line = item["id"].rsplit("-", 1)[0]
        index = drone_groups.setdefault(line, len(drone_groups))
        result["drone." + item["id"]] = f"drone:{index}"
    if fit["fighters"]:
        raise ValueError("FIGHTER_PATH_UNDEFINED: README does not define fighter paths")
    return result, module_paths
def capture(case_path, args, cli, dotnet, env, work, generator, source_tables):
    case = read(case_path)
    profiles.validate_case(case, case_path)
    directory = work / case["id"]
    directory.mkdir()
    text = directory / "source.eft"
    text.write_text(case["eft"], encoding="utf-8")
    def command(name, *options, capture_name=None):
        output = directory / ((capture_name or name) + ".json")
        if args.reuse_capture:
            previous = args.reuse_capture / case["id"]
            cached = previous / output.name
            if cached.is_file():
                if (previous / "source.eft").read_text(encoding="utf-8") != case["eft"]:
                    raise ValueError("CACHE_INPUT: EFT differs from the previous capture")
                if name in ("sde-fit", "sde-warp-time") and read(previous / "fit-all5.json") != read(fit_path):
                    raise ValueError("CACHE_INPUT: native fit differs from the previous capture")
                value = read(cached)
                save(output, value)
                return value
        run([str(dotnet), str(cli), name, "--data", str(args.data), *map(str, options),
             "--out", str(output)], args.legacy_root, env)
        return read(output)
    imported = command("sde-eft-import", "--id", case["id"], "--text", text)
    if imported["state"] != "converted" or not imported.get("fit"):
        raise ValueError("EFT_REJECTED: " + json.dumps(imported["issues"], ensure_ascii=False))
    skills, racks, turrets, launchers, repairs, categories = source_tables
    fit = imported["fit"]
    fit["skills"] = profiles.expand(case["skills"], skills)
    if fit["shipTypeId"] in args.tactical_modes:
        fit["tacticalModeTypeId"] = args.tactical_modes[fit["shipTypeId"]]
    if args.cargo_capacity and fit.get("inventory") is None:
        # Request the fitted-capacity readout only when inventory is absent; preserve imported stock.
        fit["inventory"] = {}
    native_paths, modules = paths(fit, racks)
    drone_active = case.get("droneActive", {})
    drone_paths = {p for p in native_paths.values() if p.startswith("drone:")}
    if set(drone_active) - drone_paths:
        raise ValueError("DRONE_STATE: unresolved droneActive path")
    group_members = Counter()
    group_counts = Counter(native_paths["drone." + d["id"]] for d in fit["drones"])
    for drone in fit["drones"]:
        path = native_paths["drone." + drone["id"]]
        active = drone_active.get(path, 0)
        if type(active) is not int or not 0 <= active <= group_counts[path]:
            raise ValueError(f"DRONE_STATE: invalid active count at {path}")
        drone["deployed"] = group_members[path] < active
        group_members[path] += 1
    for path, state in case.get("states", {}).items():
        if path not in modules or state not in ("offline", "online", "active", "overload"):
            raise ValueError(f"MODULE_STATE: unsupported {path}={state}")
        modules[path].update(online=state != "offline", active=state in ("active", "overload"),
                             overheated=state == "overload")
    fit_path = directory / "fit-all5.json"
    save(fit_path, fit)
    # The legacy evaluator requires an explicit initial RAH snapshot; adaptation is outside static fitting.
    metrics_path = directory / "metrics.json"
    context = {"reactiveArmorMode": "initial"}
    if getattr(args, "assume_self_reception", False):
        context["areaEffectMode"] = "assume_self_reception"
    save(metrics_path, context)
    analysis = command("sde-fit", "--fit", fit_path, "--metrics", metrics_path)
    if not analysis["staticCoverageComplete"]:
        blockers = [c for c in analysis["coverage"] if c["status"] == "unsupported_static"]
        raise ValueError("STATIC_INCOMPLETE: " + json.dumps(blockers, ensure_ascii=False))
    launched = [d for d in analysis["droneEntities"].values() if d["deployed"]]
    bandwidth = sum(d["bandwidthMegabitsPerSecond"] for d in launched)
    bay = analysis["droneBay"]
    if len(launched) > bay["maximumActive"] or bandwidth > bay["bandwidthMegabitsPerSecond"]:
        raise ValueError("DRONE_STATE: request exceeds final active count or bandwidth")
    # sde-fit invokes EvaluateAll: explicit typeDogma attributes, mass/volume/capacity and
    # every modified target. Keep only traces computed by that evaluator; do not fill defaults.
    # Installation issues do not invalidate a complete numerical capture of legacy behavior.
    items = {path: {} for path in native_paths.values()}
    for trace in analysis["attributes"].values():
        native, attr = trace["key"].rsplit("/", 1)
        if native not in native_paths:
            continue
        values = items[native_paths[native]]
        value = float(trace["value"])
        if attr in values and values[attr] != value:
            raise ValueError("DRONE_GROUP_ATTRIBUTES: group members have different attributes")
        values[attr] = value
    if any(not values for values in items.values()):
        raise ValueError("ITEM_ATTRIBUTES_MISSING: expected item has no evaluated attributes")
    stats = holds.legacy_stats(analysis, fit["shipTypeId"], args.data, args.hold_definitions) \
        if args.holds and categories[fit["shipTypeId"]] == 6 else {}
    if args.cargo_capacity:
        cargo = analysis["metricReadouts"]["readings"]["resources.cargo.capacity"]
        if cargo["state"] != "available":
            raise ValueError(f"CARGO_CAPACITY_UNAVAILABLE: {cargo}")
        stats["cargo.capacity_m3"] = float(cargo["value"])
    if args.warp_speed:
        # Read the frozen CLI's fitted nominal maximum, never its distance-dependent timing/peak.
        warp = command("sde-warp-time", "--fit", fit_path, "--distance-au", 10)
        stats["warp.speed_au_s"] = float(warp["parameters"]["maximumWarpAuPerSecond"])
    peak = analysis["metricReadouts"]["readings"]["capacitorRecharge.peakRecharge"]
    if peak["state"] != "available":
        raise ValueError(f"CAP_RECHARGE_PEAK_UNAVAILABLE: {peak}")
    for name, metric in METRICS.items():
        reading = analysis["metricReadouts"]["readings"].get(metric)
        if reading and reading["state"] == "available":
            value = float(reading["value"])
            stats[name] = 1.0 - value if name.startswith("resist.") else value
    if args.lock_times:
        stats.update(locking.lock_times(args.lock_adapter, cli, dotnet, env, directory, stats["lock.scanres"],
                                        categories[fit["shipTypeId"]]))
    stats.update(weapon_output(analysis, modules, turrets, "turret"))
    stats.update(weapon_output(analysis, modules, launchers, "missile"))
    stats.update(drone_output(analysis, fit["drones"]))
    stats.update(repair_output(analysis, modules, repairs))
    # Frozen ShipMetrics.Analyze sums Layer.EffectiveHitpoints under context.IncomingDamage.
    # Supply named components: the legacy record's positional order differs from the case order.
    for damage in ("em", "thermal", "kinetic", "explosive"):
        profile_path = directory / f"metrics-ehp-{damage}.json"
        save(profile_path, {**context, "incomingDamage":
                            {d: int(d == damage) for d in ("em", "thermal", "kinetic", "explosive")}})
        profile = command("sde-fit", "--fit", fit_path, "--metrics", profile_path,
                          capture_name=f"sde-fit-ehp-{damage}")
        reading = profile["metricReadouts"]["readings"]["defense.effectiveHitpoints"]
        if reading["state"] != "available":
            raise ValueError(f"EHP_UNAVAILABLE: {damage}: {reading}")
        stats[f"ehp.{damage}"] = float(reading["value"])
    if "areaEffectMode" in context: generator = dict(generator, areaEffectMode=context["areaEffectMode"])
    reference = {"case": case["id"], "generator": generator, "items": items, "stats": stats}
    unsupported = [m["id"] for m in modules.values()
                   if m["id"] in analysis["weapons"] and m["typeId"] not in turrets | launchers]
    unsupported.extend(analysis["smartbombs"])
    unsupported.extend(analysis["bombLaunchers"])
    unsupported.extend(analysis["fighters"])
    if unsupported:
        reason = "unsupported damage components: " + ", ".join(unsupported)
        reference["comparisonExclusions"] = {"dps.total": reason, "volley.total": reason}
    else:
        for kind in ("dps", "volley"):
            stats[f"{kind}.total"] = sum(stats[f"{kind}.{c}"] for c in ("turret", "missile", "drone"))
    if args.preserve_stats_from:
        previous_path = args.preserve_stats_from / case_path.name
        if previous_path.is_file():
            previous = read(previous_path)
            if items != previous["items"] or any(stats.get(k) != v for k, v in previous["stats"].items()):
                raise ValueError("REFRESH_CHANGED: existing attributes or statistics changed")
            # Values all come from this CLI run; preserve the old statistic set and add the four sensors.
            reference["stats"] = {k: stats[k] for k in stats if k in previous["stats"] or k.startswith("sensor.")}
    save(args.output / f"{case['id']}.json", reference)
    return case["id"]
def repair_output(analysis, modules, types):
    result = {"repair.armor_hp_s": 0.0, "repair.shield_hp_s": 0.0}
    readings = analysis["metricReadouts"]["readings"]
    for module in modules.values():
        if (module["typeId"] not in types or not module["active"] or not module["online"]
                or module.get("chargeTypeId") is not None):
            continue
        reading = readings[f"repairs/{module['id']}/activeHpPerSecond"]
        if reading["state"] != "available":
            raise ValueError(f"REPAIR_OUTPUT_UNAVAILABLE: {module['id']}")
        result[f"repair.{types[module['typeId']]}_hp_s"] += float(reading["value"])
    return result
def drone_output(analysis, drones):
    result = {"dps.drone": 0.0, "volley.drone": 0.0}
    readings = analysis["metricReadouts"]["readings"]
    for drone in drones:
        # Legacy's per-drone readouts include stowed drones. Aggregate only the input's launched members.
        if not drone["deployed"] or drone["id"] not in analysis["drones"]:
            continue
        for kind, metric in (("dps", "nominalDps"), ("volley", "volleyDamage")):
            reading = readings[f"drones/{drone['id']}/{metric}"]
            if reading["state"] != "available":
                raise ValueError(f"DRONE_OUTPUT_UNAVAILABLE: {drone['id']}/{metric}")
            result[f"{kind}.drone"] += float(reading["value"])
    return result
def weapon_output(analysis, modules, types, kind):
    result = {f"dps.{kind}": 0.0, f"volley.{kind}": 0.0}
    readings = analysis["metricReadouts"]["readings"]
    for module in modules.values():
        # The frozen evaluator's per-weapon nominal output includes online inactive modules.
        # Use the actual input state to implement #58/#68's explicit active-output decision.
        if (module["typeId"] not in types or not module["active"] or not module["online"]
                or module.get("chargeTypeId") is None):
            continue
        for stat, metric in ((f"dps.{kind}", "nominalDps"), (f"volley.{kind}", "volleyDamage")):
            reading = readings[f"weapons/{module['id']}/{metric}"]
            if reading["state"] != "available":
                raise ValueError(f"{kind.upper()}_OUTPUT_UNAVAILABLE: {module['id']}/{metric}")
            result[stat] += float(reading["value"])
    return result
def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--data", type=Path)
    parser.add_argument("--cli", type=Path)
    parser.add_argument("--commit")
    parser.add_argument("--reuse-capture", type=Path)
    parser.add_argument("--work-root", type=Path, help="Parent directory for retained raw capture/build outputs")
    parser.add_argument("--assume-self-reception", action="store_true", help="Explicit native static area context")
    parser.add_argument("--output", type=Path, default=ROOT / "cases/ref/legacy")
    parser.add_argument("--preserve-stats-from", type=Path,
                        help="Verify old items/stats against this reference directory; add only sensor stats")
    parser.add_argument("--case", action="append", help="Case id without .json; repeat for a targeted batch")
    parser.add_argument("--warp-speed", action="store_true", help="Capture fitted maximumWarpAuPerSecond")
    parser.add_argument("--cargo-capacity", action="store_true", help="Capture fitted ordinary hold capacity in m3")
    parser.add_argument("--holds", action="store_true", help="Capture fitted specialized total capacities in m3")
    parser.add_argument("--lock-times", action="store_true", help="Capture actual frozen TargetLocking.Duration")
    parser.add_argument("--defense-mode", action="store_true", help="Select each tactical hull's real Defense Mode")
    parser.add_argument("--workers", type=int, default=4)
    args = parser.parse_args()
    previous = None
    if args.reuse_capture:
        args.reuse_capture = args.reuse_capture.resolve()
        previous = read(args.reuse_capture / "capture.json")
        args.cli = args.cli or args.reuse_capture / "build/bin/NEngine.Cli/release/NEngine.Cli.dll"
        args.commit = args.commit or previous["generator"]["version"]
    if (args.cli and not args.commit) or args.workers < 1:
        parser.error("--cli requires --commit; --workers must be positive")
    args.legacy_root = args.legacy_root.resolve()
    args.data = (args.data or args.legacy_root / "artifacts/sde-mutation-index-002").resolve()
    args.hold_definitions = holds.definitions(args.data) if args.holds else {}
    args.tactical_modes = defense_modes(args.data) if args.defense_mode else {}
    args.output = args.output.resolve()
    args.output.mkdir(parents=True, exist_ok=True)
    if any(args.output.iterdir()):
        parser.error("output directory must be empty; preserve earlier captures in a separate directory")
    work = Path(tempfile.mkdtemp(prefix="s2-legacy-", dir=args.work_root or args.legacy_root / "artifacts"))
    print(f"Raw capture: {work}", flush=True)
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    # Bound each child GC heap on shared Windows hosts; concurrency must not exhaust commit memory.
    env["DOTNET_GCHeapHardLimit"] = "30000000"
    cli, commit = build(args, dotnet, env, work)
    if args.lock_times:
        args.lock_adapter = locking.build_adapter(dotnet, env, work)
    manifest = read(args.data / "manifest.json")
    if manifest["source"]["buildNumber"] != 3503375:
        raise ValueError("SDE_BUILD: expected 3503375")
    generator = {"tool": "legacy", "version": commit, "data": "3503375",
                 "coreDllSha256": hashlib.sha256((cli.parent / "NEngine.Core.dll").read_bytes()).hexdigest(),
                 "sourceSha256": manifest["source"]["sha256"], "reactiveArmorMode": "initial"}
    if previous and generator != previous["generator"]:
        raise ValueError("CACHE_GENERATOR: commit, DLL or SDE differs from the previous capture")
    source_tables = tables(args.data)
    failures, successes = [], []
    files = (sorted((ROOT / "cases/fits").glob("*.json")) if not args.case
             else [ROOT / f"cases/fits/{case}.json" for case in args.case])
    with ThreadPoolExecutor(max_workers=args.workers) as pool:
        jobs = {pool.submit(capture, p, args, cli, dotnet, env, work, generator, source_tables): p
                for p in files}
        for job in as_completed(jobs):
            case = jobs[job].stem
            try:
                successes.append(job.result())
                print(f"OK {case} ({len(successes) + len(failures)}/{len(jobs)})", flush=True)
            except (ValueError, RuntimeError, subprocess.TimeoutExpired, OSError, KeyError) as error:
                failures.append({"case": case, "reason": str(error)})
                print(f"FAIL {case}: {error}", flush=True)
    save(work / "failures.json", sorted(failures, key=lambda f: f["case"]))
    save(work / "capture.json", {"generator": generator, "successes": sorted(successes), "failures": failures})
    print(f"成功数：{len(successes)}，失败数：{len(failures)}", flush=True)
if __name__ == "__main__":
    main()
