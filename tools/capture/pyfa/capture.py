"""Headless Pyfa v2.68.0 capture. Run setup.ps1 first, then capture.py --all."""
import argparse
import builtins
from collections import defaultdict
from contextlib import closing
import importlib.util
import json
from pathlib import Path
import re
import sqlite3
import sys
import traceback
import types
import zipfile

from sde_data import DEFAULT_SDE, LOCK, convert, verify_sde
from effect_handlers import generate
from damage import damage_stats, total_exclusions
from repair import repair_stats
import mutations
from eft_cargo import cargo_lines
from fighter_projection import finish_fit
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import holds
spec = importlib.util.spec_from_file_location("pyfa_locking", Path(__file__).with_name("locking.py"))
locking = importlib.util.module_from_spec(spec)
spec.loader.exec_module(locking)

ROOT = Path(__file__).resolve().parents[3]
DEFAULT_PYFA = ROOT / ".tools/Pyfa-2.68.0"
DB = ROOT / ".tools/pyfa-venv/eve.db"

def bootstrap(source, build, sde, readonly=False):
    version = (source / "version.yml").read_text(encoding="utf-8").strip().split()[-1]
    if version != "v2.68.0":
        raise ValueError(f"Expected Pyfa v2.68.0, got {version}")
    sys.path.insert(0, str(source))
    # eos migration imports GUI config only for backup paths; in-memory saveddata needs neither.
    sys.modules["config"] = types.ModuleType("config")
    builtins._t = lambda text: text
    import eos.config
    uri = DB.resolve().as_uri() + "?mode=ro"
    eos.config.gamedata_connectionstring = (lambda: sqlite3.connect(uri, uri=True)) if readonly \
        else "sqlite:///" + DB.as_posix()
    eos.config.saveddata_connectionstring = "sqlite:///:memory:"
    if build and readonly:
        raise ValueError("A readonly capture cannot rebuild gamedata")
    if build:
        import db_update
        DB.parent.mkdir(parents=True, exist_ok=True)
        db_update.DB_PATH = str(DB)
        db_update.JSON_DIR = str(convert(sde, DB.parent / "sde-staticdata"))
        # Rebuild on setup so converter changes cannot leave a stale same-build database.
        db_update.update_db()
        return version
    if not DB.is_file():
        raise FileNotFoundError("Run tools/capture/pyfa/setup.ps1 first")
    verify_sde(sde)
    with closing(sqlite3.connect(uri, uri=True) if readonly else sqlite3.connect(DB)) as connection:
        metadata = dict(connection.execute("SELECT field_name, field_value FROM metadata"))
    if int(metadata["client_build"]) != LOCK["buildNumber"] or metadata.get("sde_sha256") != LOCK["sha256"]:
        raise ValueError("eve.db is not built from the pinned SDE; rerun tools/capture/pyfa/setup.ps1")
    import eos.db
    return version

def load_sde(path):
    attrs, known = {}, set()
    with zipfile.ZipFile(path) as archive:
        for raw in archive.open("typeDogma.jsonl"):
            row = json.loads(raw)
            attrs[row["_key"]] = {a["attributeID"]: a["value"] for a in row.get("dogmaAttributes", [])}
        # Pyfa merges these invtypes fields into its dogma attribute dictionary.
        for raw in archive.open("types.jsonl"):
            row = json.loads(raw)
            tid = row["_key"]
            known.add(tid)
            dest = attrs.setdefault(tid, {})
            for name, aid in (("mass", 4), ("capacity", 38), ("volume", 161), ("radius", 162)):
                if name in row:
                    dest.setdefault(aid, row[name])
    return attrs, known

def _parse_fit(case, sde=DEFAULT_SDE):
    import eos.db
    from eos.const import FittingModuleState, FittingSlot
    from eos.saveddata.booster import Booster
    from eos.saveddata.character import Character
    from eos.saveddata.citadel import Citadel
    from eos.saveddata.cargo import Cargo
    from eos.saveddata.drone import Drone
    from eos.saveddata.fighter import Fighter
    from eos.saveddata.fit import Fit
    from eos.saveddata.implant import Implant
    from eos.saveddata.module import Module
    from eos.saveddata.ship import Ship
    if not case.get("eft"):
        raise ValueError("missing EFT (eft is null or empty)")
    lines = case["eft"].strip().splitlines()
    header = re.fullmatch(r"\[([^,]+),\s*(.*)\]", lines[0].strip())
    if header is None:
        raise ValueError("Invalid EFT header")
    input_types = {}
    def item(name):
        # Bypass the name cache: its abyssal object may have been expunged and merged by a preceding fit.
        result = eos.db.getItem(name.strip(), useCache=False)
        if result is None:
            raise ValueError(f"Unknown Pyfa item: {name.strip()}")
        # Snapshot original declarations: eos later merges base attributes into the mutated result object.
        input_types[result.ID] = types.SimpleNamespace(ID=result.ID, name=result.name,
            category=result.category, attributes=dict(result.attributes))
        return result

    hull = item(header[1])
    # Native v2.68.0 service/fit.py uses Citadel for category65, without altering the item or its effects.
    fit = Fit(Citadel(hull) if hull.category.name == "Structure" else Ship(hull), header[2])
    if case["skills"] == "all5":
        fit.character = Character.getAll5()
    else:
        profile = case["skills"]
        levels = [profile["default"], *profile["levels"].values()]
        if any(type(level) is not int or not 0 <= level <= 5 for level in levels):
            raise ValueError("Skill level must be 0..5")
        fit.character = Character(case["id"], profile["default"])
        for skill, level in profile["levels"].items():
            fit.character.getSkill(int(skill)).setLevel(level, ignoreRestrict=True)
    paths, counters, fighter_amounts = {"ship": fit.ship}, defaultdict(int), {}
    slots = {FittingSlot.LOW: "low", FittingSlot.MED: "med", FittingSlot.HIGH: "high",
             FittingSlot.RIG: "rig", FittingSlot.SUBSYSTEM: "sub"}
    states = {"offline": FittingModuleState.OFFLINE, "online": FittingModuleState.ONLINE,
              "active": FittingModuleState.ACTIVE, "overload": FittingModuleState.OVERHEATED}
    used_states = set()
    lines, mutation_blocks = mutations.blocks(lines, item, sde)
    cargo = cargo_lines(lines, lambda name: item(name).category.name)
    used_mutations = set()
    for n, raw in enumerate(lines[1:], 1):
        line = raw.strip()
        if not line or line.lower() == "[cargo]":
            continue
        empty = re.fullmatch(r"\[Empty (Low|Med|High|Rig|Subsystem) slot\]", line, re.I)
        if empty:
            counters[{"subsystem": "sub"}.get(empty[1].lower(), empty[1].lower())] += 1
            continue
        line, mutation = mutations.bind(line, mutation_blocks, used_mutations)
        # EFT suffix is honored unless the explicit case.states overrides it.
        offline = line.lower().endswith(" /offline")
        if offline:
            line = line[:-9].rstrip()
        quantity = re.fullmatch(r"(.+) x(\d+)", line)
        if quantity:
            name, count = quantity[1], int(quantity[2])
        else:
            name, count = line, 1
        parts = name.split(",", 1)
        base = item(parts[0])
        kwargs = {}
        if mutation is not None:
            basis, mutaplasmid, result_type, _ = mutation
            if base.ID not in (basis.ID, result_type):
                raise ValueError("MUTATION_PAIR: item does not match block base/result")
            base = eos.db.getItem(result_type)
            item(base.name)  # include the unmodified result type in the static-data audit
            kwargs = {"baseItem": basis, "mutaplasmid": mutaplasmid}
        category = base.category.name
        if n in cargo:
            stack = Cargo(base)
            stack.amount = count
            fit.cargo.append(stack)
            continue  # Carried items are audited, but never get dogma paths or module/drone states.
        if base.isAbyssal and mutation is None:
            raise ValueError(f"Mutated item lacks base type and mutation values: {base.name}")
        if category == "Drone":
            active = case.get("droneActive", {}).get(f"drone:{counters['drone']}", 0)
            if type(active) is not int or not 0 <= active <= count:
                raise ValueError(f"DRONE_STATE: invalid active count at drone:{counters['drone']}")
            entity, rack, collection = Drone(base, **kwargs), "drone", fit.drones
            entity.amount = count
            entity.amountActive = active
        elif category == "Fighter":
            entity, rack, collection = Fighter(base), "drone", fit.fighters
            entity.owner = fit
        elif category == "Implant":
            is_booster = base.group.name == "Booster"
            entity = Booster(base) if is_booster else Implant(base)
            rack, collection = ("booster", fit.boosters) if is_booster else ("implant", fit.implants)
        elif category in ("Module", "Subsystem"):
            entity = Module(base, **kwargs)
            rack, collection = slots[entity.slot], fit.modules
        else:
            raise ValueError(f"Unsupported EFT item category: {base.name} ({category})")
        path = f"{rack}:{counters[rack]}"
        if category == "Fighter":
            fighter_amounts[path] = count
        mutations.apply(entity, mutation)
        counters[rack] += 1
        if isinstance(entity, Module):
            # Static fitting captures the initial RAH distribution, without simulating damage history.
            if base.group.ID == 1150:
                entity.rahPatternOverride = "disable"
            state_name = case.get("states", {}).get(path, "offline" if offline else "online")
            state = states[state_name]
            if not entity.isValidState(state):
                raise ValueError(f"Invalid state {state_name} for {path}: {base.name}")
            entity.state = state
            if path in case.get("states", {}):
                used_states.add(path)
            if len(parts) == 2:
                charge = item(parts[1])
                if not entity.isValidCharge(charge):
                    raise ValueError(f"Incompatible charge at {path}: {charge.name}")
                entity.charge = charge
        elif len(parts) != 1:
            raise ValueError(f"Unexpected charge on {path}")
        collection.append(entity)
        if entity not in collection:
            raise ValueError(f"Pyfa rejected {path}: {base.name}")
        paths[path] = entity
    if set(mutation_blocks) != used_mutations:
        raise ValueError("MUTATION_REFERENCE: unused block")
    unused = set(case.get("states", {})) - used_states
    if unused:
        raise ValueError(f"Unresolved module states: {sorted(unused)}")
    unused = set(case.get("droneActive", {})) - {p for p in paths if p.startswith("drone:")}
    if unused:
        raise ValueError(f"Unresolved droneActive paths: {sorted(unused)}")
    return fit, paths, input_types, fighter_amounts

def parse_fit(case, sde=DEFAULT_SDE):
    return finish_fit(*_parse_fit(case, sde))
def export_attrs(values, ids):
    # ModifiedAttributeDict.__iter__ includes original and modified, but misses intermediary keys.
    names = set(values) | set(values._ModifiedAttributeDict__intermediary)
    return {str(ids[name]): float(values[name]) for name in sorted(names, key=lambda n: ids.get(n, -1))
            if name in ids and values[name] is not None}

def stats(fit):
    get = fit.ship.getModifiedItemAttr
    result = {"cpu.used": fit.getItemAttrOnlineSum(fit.modules, "cpu"), "cpu.total": get("cpuOutput"),
              "pg.used": fit.getItemAttrOnlineSum(fit.modules, "power"), "pg.total": get("powerOutput"),
              "calibration.used": fit.calibrationUsed, "calibration.total": get("upgradeCapacity"),
              "cap.capacity": get("capacitorCapacity"), "cap.recharge_s": get("rechargeRate") / 1000,
              "cap.recharge_peak_gj_s": fit.calculateCapRecharge(),
              "shield.recharge_peak_hp_s": fit.calculateShieldRecharge(),
              "drone.bay_m3": get("droneCapacity"),
              "drone.bandwidth_total_mbit_s": get("droneBandwidth"),
              "speed.max": fit.maxSpeed, "align_s": fit.alignTime, "signature": get("signatureRadius"),
              "lock.range": fit.maxTargetRange, "lock.scanres": get("scanResolution"),
              "lock.max_targets": fit.maxTargets}
    for channel, attr in (("radar", "scanRadarStrength"), ("ladar", "scanLadarStrength"),
                          ("magnetometric", "scanMagnetometricStrength"), ("gravimetric", "scanGravimetricStrength")):
        result[f"sensor.{channel}"] = get(attr)
    result.update(damage_stats(fit))
    for layer, hp in fit.hp.items():
        result[f"hp.{layer}"] = hp
        prefix = "" if layer == "hull" else layer
        for label, suffix in (("em", "Em"), ("thermal", "Thermal"),
                              ("kinetic", "Kinetic"), ("explosive", "Explosive")):
            attr = prefix + suffix + "DamageResonance" if prefix else suffix[0].lower() + suffix[1:] + "DamageResonance"
            result[f"resist.{layer}.{label}"] = 1 - get(attr)
    from eos.saveddata.damagePattern import DamagePattern
    fit.damagePattern = DamagePattern.getBuiltinById(-1)  # four equal damage weights
    result["ehp.omni"] = sum(fit.ehp.values())
    # v2.68.0 damagePattern.py BUILTINS -2..-5 are pure EM/thermal/kinetic/explosive.
    # Fit.damagePattern invalidates its EHP cache; fit.ehp calls calculateEhp(ship).
    for damage, profile in (("em", -2), ("thermal", -3), ("kinetic", -4), ("explosive", -5)):
        fit.damagePattern = DamagePattern.getBuiltinById(profile)
        result[f"ehp.{damage}"] = sum(fit.ehp.values())
    fit.damagePattern = DamagePattern.getBuiltinById(-1)
    return {key: float(value) for key, value in result.items() if value is not None}

def mismatch(input_types, sde, known, defaults):
    result = []
    for tid, base in sorted(input_types.items()):
        if tid not in known:
            raise ValueError(f"Type {tid} ({base.name}) missing in SDE")
        pyfa = {a.ID: a.value for a in base.attributes.values()}
        other = sde[tid]
        # Absent attributes use their own database's dogma default, never invented zeroes.
        for aid in sorted(pyfa.keys() | other.keys()):
            x = pyfa.get(aid, defaults[0].get(aid))
            y = other.get(aid, defaults[1].get(aid))
            if x != y:
                result.append({"type": tid, "attribute": aid, "pyfa": x, "sde": y})
    return result

def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pyfa", type=Path, default=Path(DEFAULT_PYFA))
    parser.add_argument("--sde", type=Path, default=Path(DEFAULT_SDE))
    parser.add_argument("--warp-speed", action="store_true", help="Capture Fit.warpSpeed in AU/s")
    parser.add_argument("--cargo-capacity", action="store_true", help="Capture fitted ordinary hold capacity in m3")
    parser.add_argument("--holds", action="store_true", help="Capture fitted specialized total capacities in m3")
    parser.add_argument("--lock-times", action="store_true", help="Capture genuine fixed-signature lock times")
    parser.add_argument("--include-mode", action="store_true", help="Capture Pyfa's actual default tactical mode")
    parser.add_argument("--preserve-stats-from", type=Path,
                        help="Verify old items/stats against this reference directory; add only sensor stats")
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--all", action="store_true")
    mode.add_argument("--case", action="append", help="Case id without .json; repeat for a targeted batch")
    mode.add_argument("--build-db", action="store_true")
    args = parser.parse_args()
    version = bootstrap(args.pyfa, args.build_db, args.sde)
    if args.build_db:
        return 0
    if args.all:
        generate(args.pyfa, version)
    from logbook import FileHandler
    # Preserve upstream missing-handler diagnostics; eos itself treats such effects as dummy handlers.
    log = FileHandler(str(DB.parent / "capture-eos.log"), mode="w", level="ERROR", encoding="utf-8")
    log.push_application()
    import eos.config
    import eos.db
    from eos.gamedata import AttributeInfo
    definitions = eos.db.get_gamedata_session().query(AttributeInfo).all()
    ids = {a.name: a.ID for a in definitions}
    pyfa_defaults = {a.ID: a.defaultValue for a in definitions}
    sde, known = load_sde(args.sde)
    hold_definitions = holds.definitions(args.sde) if args.holds else {}
    with zipfile.ZipFile(args.sde) as archive:
        sde_defaults = {r["_key"]: r.get("defaultValue")
                        for r in map(json.loads, archive.open("dogmaAttributes.jsonl"))}
        metadata = json.loads(archive.open("_sde.jsonl").readline())
    if metadata.get("buildNumber") != 3503375:
        raise ValueError(f"Expected SDE build 3503375, got {metadata}")
    files = (sorted((ROOT / "cases/fits").glob("*.json")) if args.all
             else [ROOT / f"cases/fits/{case}.json" for case in args.case])
    output = ROOT / "cases/ref/pyfa"
    output.mkdir(parents=True, exist_ok=True)
    success = failed = different = 0
    for path in files:
        dest = output / path.name
        try:
            case = json.loads(path.read_text(encoding="utf-8"))
            if case["id"] != path.stem:
                raise ValueError("Case id does not match filename")
            fit, entities, input_types = parse_fit(case, args.sde)
            if args.include_mode and fit.mode is not None:
                entities["mode"] = fit.mode
                input_types[fit.mode.item.ID] = fit.mode.item
            derived = stats(fit)
            if args.warp_speed:
                derived["warp.speed_au_s"] = float(fit.warpSpeed)
            if args.cargo_capacity:
                derived["cargo.capacity_m3"] = float(fit.ship.getModifiedItemAttr("capacity"))
            if args.holds:
                derived.update(holds.pyfa_stats(fit, hold_definitions))
            if args.lock_times:
                derived.update(locking.lock_times(fit))
            repair, repair_excluded = repair_stats(fit)
            derived.update(repair)
            items = {p: export_attrs(e.itemModifiedAttributes, ids) for p, e in entities.items()}
            items["char"] = {}  # eos has no standalone character attribute dictionary.
            for p, entity in entities.items():
                if getattr(entity, "charge", None) is not None and p.startswith(("low:", "med:", "high:")):
                    items[p + "/charge"] = export_attrs(entity.chargeModifiedAttributes, ids)
            differences = mismatch(input_types, sde, known, (pyfa_defaults, sde_defaults))
            data = {"case": case["id"],
                    "generator": {"tool": "pyfa", "version": version, "data": str(eos.config.gamedata_version),
                                  "reactiveArmorMode": "initial"},
                    "items": items, "stats": derived}
            receipts = {p: mutations.receipt(e) for p, e in entities.items() if getattr(e, "isMutated", False)}
            if receipts:
                data["mutations"] = receipts
            excluded = total_exclusions(fit, input_types)
            excluded.update(repair_excluded)
            if excluded:
                data["comparisonExclusions"] = excluded
                for name in excluded:
                    derived.pop(name, None)
            if differences:
                data["dataMismatch"] = differences
            if args.preserve_stats_from:
                previous_path = args.preserve_stats_from / path.name
                if previous_path.is_file():
                    previous = json.loads(previous_path.read_text(encoding="utf-8"))
                    if items != previous["items"] or any(derived.get(k) != v for k, v in previous["stats"].items()):
                        raise ValueError("REFRESH_CHANGED: existing attributes or statistics changed")
                    # Values all come from this eos run; the old reference selects the existing statistic names.
                    data["stats"] = {k: derived[k] for k in derived
                                     if k in previous["stats"] or k.startswith("sensor.")}
            # Reject NaN/Infinity instead of writing non-JSON or silently clamping reference values.
            text = json.dumps(data, ensure_ascii=False, indent=2, allow_nan=False) + "\n"
            with dest.open("w", encoding="utf-8", newline="\n") as stream:
                stream.write(text)
            success += 1
            different += bool(differences)
            print(f"OK {path.stem} dataMismatch={len(differences)}", flush=True)
        except Exception as error:
            # Per-case failures continue the batch and leave no stale reference from an earlier run.
            dest.unlink(missing_ok=True)
            failed += 1
            print(f"FAIL {path.stem}: {type(error).__name__}: {error}", flush=True)
            traceback.print_exc(file=sys.stdout)
    log.pop_application()
    log.close()
    print(f"成功数={success} 失败数={failed} 有 dataMismatch 的案例数={different}", flush=True)
    return 1 if failed else 0

if __name__ == "__main__":
    sys.exit(main())
