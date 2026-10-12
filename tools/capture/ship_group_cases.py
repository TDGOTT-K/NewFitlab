"""Bounded S4 inputs and full pinned category-6 audit; unchanged captures supply answers.

Audit: ./ne.ps1 check --json .cache/check.json, then this script --audit .cache/check.json.
Generate: this script --inputs. Capture only the printed IDs with both capture.py scripts,
using --warp-speed --cargo-capacity --lock-times. Validate: --validate --legacy-raw <raw capture>.
For #163 the default supported batch is 1022,1305,4902,5087; --group selects diagnostic probes too.
963 retains subsystem-count drift. #237 settled the 1538/4594 advancedCapitalAgility representation.
#468 adds one complete paired 4594 representative; existing lancer passes exclude Pyfa total damage.
The audit counts complete pairs, not every passing group; current verdicts remain ne check's authority.
Confessor needs Pyfa --include-mode and legacy --defense-mode (actual hull-specific Defense Mode).
"""
import argparse
from collections import defaultdict
import hashlib
import json
from pathlib import Path
import re
import zipfile

ROOT = Path(__file__).resolve().parents[2]
LEGACY_COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
FITS = (
    (31, "Caldari Shuttle", (), {}),
    (237, "Reaper", ("Damage Control II", "1MN Afterburner II", "Small Shield Booster II",
                     "150mm Light AutoCannon II, Republic Fleet EMP S"),
     {"med:0": "active", "med:1": "active", "high:0": "active"}),
    (513, "Providence", ("Expanded Cargohold II",), {}),
    (833, "Falcon", ("Damage Control II", "10MN Afterburner II", "Large Shield Extender II",
                     "200mm Railgun II, Antimatter Charge M"), {"med:0": "active", "high:0": "active"}),
    (900, "Paladin", ("Damage Control II", "Large Armor Repairer II", "100MN Afterburner II",
                      "Mega Pulse Laser II, Multifrequency L"),
     {"low:1": "active", "med:0": "active", "high:0": "active"}),
    (902, "Rhea", ("Expanded Cargohold II",), {}),
)
BATCHES = {160: FITS, 163: (
    (963, "Tengu", ("Damage Control II", "10MN Afterburner II", "Large Shield Extender II",
                    "Heavy Missile Launcher II, Scourge Heavy Missile",
                    "Tengu Core - Electronic Efficiency Gate", "Tengu Defensive - Supplemental Screening",
                    "Tengu Offensive - Accelerated Ejection Bay", "Tengu Propulsion - Fuel Catalyst"),
     {"med:0": "active", "high:0": "active"}),
    (1022, "Zephyr", ("Prototype Iris Probe Launcher",), {}),
    (1305, "Confessor", ("Damage Control II", "Small Armor Repairer II", "1MN Afterburner II",
                        "Dual Light Beam Laser II, Multifrequency S"),
     {"low:1": "active", "med:0": "active", "high:0": "active"}),
    (1538, "Apostle", ("Damage Control II", "Capital Compact Pb-Acid Cap Battery",
                      "Capital Coaxial Compact Remote Armor Repairer"), {"high:0": "active"}),
    (4594, "Bane", ("Damage Control II", "Capital Compact Pb-Acid Cap Battery",
                   "XL Cruise Missile Launcher II, Mjolnir XL Cruise Missile"), {"high:0": "active"}),
    (4902, "Odysseus", ("Damage Control II", "100MN Afterburner II", "Large Shield Extender II",
                       "Drone Link Augmentor II"), {"med:0": "active"}),
    (5087, "Victorieux Luxury Yacht", ("Damage Control II", "10MN Afterburner II",
                                     "Covert Ops Cloaking Device II"), {"med:0": "active"}),
)}
SUPPORTED_163 = (1022, 1305, 4902, 5087)
BATCHES[468] = tuple(f for f in BATCHES[163] if f[0] == 4594)
# A promoted diagnostic keeps the same input provenance through either batch selector.
INPUT_ISSUES = {(4594, "Bane"): 468}


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def case_id(group, hull):
    return f"s4-g{group:03}-{hull.lower().replace(' ', '-')}"


def tables(sde):
    lock = read(ROOT / "data/source-lock.json")
    if hashlib.sha256(sde.read_bytes()).hexdigest() != lock["sha256"]:
        raise ValueError("SDE differs from the complete pinned source")
    with zipfile.ZipFile(sde) as archive:
        return [{r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
                for n in ("groups", "types")]


def paired(case):
    for source in ("pyfa", "legacy"):
        path = ROOT / f"cases/ref/{source}/{case}.json"
        if not path.is_file():
            return False
        ref = read(path)
        if (not ref["items"].get("ship") or ref.get("comparisonExclusions")
                or any(d["attribute"] != 162 for d in ref.get("dataMismatch", []))):
            return False
    return True


def audit(sde, verdicts):
    groups, types = tables(sde)
    published = defaultdict(list)
    names = {r["name"]["en"]: tid for tid, r in types.items()}
    for tid, row in types.items():
        group = groups[row["groupID"]]
        if row.get("published") and group.get("published") and group["categoryID"] == 6:
            published[row["groupID"]].append(tid)
    covered, other = defaultdict(list), defaultdict(list)
    for path in sorted((ROOT / "cases/fits").glob("*.json")):
        case = read(path)
        if case["id"] not in verdicts:
            continue  # A baseline audit describes only the cases actually evaluated in that run.
        header = re.match(r"\[([^,]+),", case.get("eft") or "")
        tid = names.get(header[1]) if header else None
        if tid is None or types[tid]["groupID"] not in published:
            continue
        complete = verdicts.get(case["id"]) == "pass" and paired(case["id"])
        (covered if complete else other)[types[tid]["groupID"]].append(case["id"])
    for gid in sorted(published):
        print(f"{gid}: {groups[gid]['name']['en']}; published hulls={len(published[gid])}; "
              f"evaluated paired={len(covered[gid])}; other={len(other[gid])}")
        if not covered[gid]:
            print("  MISSING; hulls=" + ", ".join(types[t]["name"]["en"] for t in sorted(published[gid])))
            print("  existing incomplete=" + ", ".join(other[gid]))
            for name in other[gid]:
                path = ROOT / f"cases/ref/pyfa/{name}.json"
                if path.is_file() and read(path).get("dataMismatch"):
                    print(f"  {name}: dataMismatch=" + json.dumps(read(path)["dataMismatch"]))
    print(f"Published groups={len(published)}; evaluated paired groups="
          f"{sum(bool(covered[g]) for g in published)}")
    print("#160 skipped 29: both published capsules lack explicit capacity; frozen legacy with "
          "inventory={} rejects complete cargo capture (FIT_INVENTORY_CAPACITY). No reference fabricated.")


def inputs(fits, issue):
    for group, hull, modules, states in fits:
        name = case_id(group, hull)
        source_issue = INPUT_ISSUES.get((group, hull), issue)
        case = {"id": name, "source": f"issue #{source_issue} partial S4 published ship group {group} representative",
                "eft": "\n".join((f"[{hull}, S4 group {group} representative]", *modules)), "skills": "all5"}
        if states:
            case["states"] = states
        path = ROOT / f"cases/fits/{name}.json"
        if path.exists() and read(path) != case:
            raise ValueError(f"Refusing to overwrite different input {name}")
        path.write_text(json.dumps(case, indent=2) + "\n", encoding="utf-8")
        print(name)


def validate(sde, raw, fits):
    groups, types = tables(sde)
    names = {r["name"]["en"]: r for r in types.values()}
    for group, hull, modules, _ in fits:
        name = case_id(group, hull)
        row = names[hull]
        if not row.get("published") or row["groupID"] != group or groups[group]["categoryID"] != 6:
            raise ValueError(f"{name}: hull is not in the pinned published group")
        for source in ("pyfa", "legacy"):
            ref = read(ROOT / f"cases/ref/{source}/{name}.json")
            gen, stats = ref["generator"], ref["stats"]
            version = "v2.68.0" if source == "pyfa" else LEGACY_COMMIT
            if (ref["case"] != name or gen["tool"] != source or gen["version"] != version
                    or gen["data"] != "3503375" or not paired(name)):
                raise ValueError(f"{source}/{name}: incomplete or incorrect provenance")
            if source == "legacy" and gen["sourceSha256"] != read(ROOT / "data/source-lock.json")["sha256"]:
                raise ValueError(f"{source}/{name}: wrong SDE fingerprint")
            # Keep raw carrier874 differences; ne check applies the already-landed #237 decision.
            if modules and group not in (513, 902, 1022) and (stats["cpu.used"] <= 0 or stats["pg.used"] <= 0):
                raise ValueError(f"{source}/{name}: ordinary modules have no resource use")
            # Freighter-compatible expanders use no CPU/PG; their ordinary cargo modification is nonzero.
            if group in (513, 902) and ref["items"]["low:0"]["149"] <= 1:
                raise ValueError(f"{source}/{name}: expander has no cargo modification")
            # Zephyr's only slot accepts the resource-free Iris probe launcher (pinned type 2083).
            if group == 1022 and (modules != ("Prototype Iris Probe Launcher",) or not ref["items"].get("high:0")):
                raise ValueError(f"{source}/{name}: missing legitimate probe launcher")
            if group == 1305 and not ref["items"].get("mode"):
                raise ValueError(f"{source}/{name}: missing evaluated Defense Mode")
            for resource in ("cpu", "pg", "calibration"):
                if stats[f"{resource}.used"] > stats[f"{resource}.total"]:
                    raise ValueError(f"{source}/{name}: {resource} exceeds fitted capacity")
            fitted = [p for p in ref["items"] if p.startswith(("low:", "med:", "high:", "sub:"))
                      and "/" not in p]
            if len(fitted) != len(modules):
                raise ValueError(f"{source}/{name}: missing fitted module attributes")
            required = ("cargo.capacity_m3", "warp.speed_au_s", "dps.total", "volley.total", "ehp.omni")
            if any(k not in stats for k in required):
                raise ValueError(f"{source}/{name}: missing complete statistics")
        if raw:
            directory = next(p for p in raw if (p / name / "sde-fit.json").is_file())
            capture = read(directory / name / "sde-fit.json")
            if (not capture["staticCoverageComplete"] or not capture["validity"]["isValid"]
                    or capture["errors"] or capture["warnings"]):
                raise ValueError(f"{name}: frozen capture incomplete or invalid")
        print(f"{group}/{hull}: complete paired all5 representative; modules={len(modules)}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--inputs", action="store_true")
    mode.add_argument("--audit", type=Path, help="Actual ne check --json output, not inferred verdicts")
    mode.add_argument("--validate", action="store_true")
    parser.add_argument("--sde", type=Path,
                        default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--legacy-raw", type=Path, action="append", help="Repeat for separate capture batches")
    parser.add_argument("--batch", type=int, choices=tuple(BATCHES), default=160)
    parser.add_argument("--group", type=int, action="append", help="Select candidates; repeat for supported batch")
    args = parser.parse_args()
    selected = args.group or (SUPPORTED_163 if args.batch == 163 else tuple(f[0] for f in BATCHES[args.batch]))
    fits = tuple(f for f in BATCHES[args.batch] if f[0] in selected)
    if args.group and set(args.group) != {f[0] for f in fits}:
        parser.error("group is not a candidate in this batch")
    if args.inputs:
        inputs(fits, args.batch)
    elif args.audit:
        audit(args.sde, read(args.audit)["cases"])
    else:
        validate(args.sde, args.legacy_raw, fits)


if __name__ == "__main__":
    main()
