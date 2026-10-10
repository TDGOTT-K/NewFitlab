"""Generate synthetic mutation EFT inputs from pinned SDE endpoints; optionally capture genuine Pyfa answers."""
import argparse
import json
from pathlib import Path
import subprocess
import sys
import zipfile

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).with_name("pyfa")))
from sde_data import DEFAULT_SDE, verify_sde

# Family, realistic hull, base item, mutaplasmid, ordinary fitted support, requested module/drone states.
FAMILIES = (
    ("damage-control", "Rifter", "Damage Control II", "Unstable Damage Control Mutaplasmid",
     ["200mm AutoCannon II, Republic Fleet EMP S"], {"high:0": "active"}),
    ("shield-booster", "Merlin", "Small Shield Booster II", "Unstable Small Shield Booster Mutaplasmid",
     ["Damage Control II", "Light Ion Blaster II, Federation Navy Antimatter Charge S"],
     {"med:0": "overload", "high:0": "active"}),
    ("armor-repairer", "Incursus", "Small Armor Repairer II", "Unstable Small Armor Repairer Mutaplasmid",
     ["Light Ion Blaster II, Federation Navy Antimatter Charge S"], {"low:0": "overload", "high:0": "active"}),
    ("armor-plate", "Punisher", "400mm Steel Plates II", "Unstable Medium Armor Plate Mutaplasmid",
     ["Damage Control II", "Gatling Pulse Laser II, Imperial Navy Multifrequency S"], {"high:0": "active"}),
    ("shield-extender", "Merlin", "Medium Shield Extender II", "Unstable Medium Shield Extender Mutaplasmid",
     ["Damage Control II", "Light Ion Blaster II, Federation Navy Antimatter Charge S"], {"high:0": "active"}),
    ("warp-scrambler", "Rifter", "Warp Scrambler II", "Unstable Warp Scrambler Mutaplasmid",
     ["Damage Control II", "200mm AutoCannon II, Republic Fleet EMP S"], {"med:0": "active", "high:0": "active"}),
    ("warp-disruptor", "Stabber", "Warp Disruptor II", "Unstable Warp Disruptor Mutaplasmid",
     ["Damage Control II", "220mm Vulcan AutoCannon II, Republic Fleet EMP M"],
     {"med:0": "overload", "high:0": "active"}),
    ("webifier", "Rifter", "Stasis Webifier II", "Unstable Stasis Webifier Mutaplasmid",
     ["Damage Control II", "200mm AutoCannon II, Republic Fleet EMP S"], {"med:0": "overload", "high:0": "active"}),
    ("mwd", "Stabber", "50MN Microwarpdrive II", "Unstable 50MN Microwarpdrive Mutaplasmid",
     ["Damage Control II", "220mm Vulcan AutoCannon II, Republic Fleet EMP M"],
     {"med:0": "active", "high:0": "active"}),
    ("afterburner", "Rifter", "1MN Afterburner II", "Unstable 1MN Afterburner Mutaplasmid",
     ["Damage Control II", "200mm AutoCannon II, Republic Fleet EMP S"], {"med:0": "active", "high:0": "active"}),
    ("heat-sink", "Punisher", "Heat Sink II", "Unstable Heat Sink Mutaplasmid",
     ["Gatling Pulse Laser II, Imperial Navy Multifrequency S"], {"high:0": "active"}),
    ("gyrostabilizer", "Rifter", "Gyrostabilizer II", "Unstable Gyrostabilizer Mutaplasmid",
     ["200mm AutoCannon II, Republic Fleet EMP S"], {"high:0": "active"}),
    ("magnetic-stabilizer", "Incursus", "Magnetic Field Stabilizer II",
     "Unstable Magnetic Field Stabilizer Mutaplasmid",
     ["Light Ion Blaster II, Federation Navy Antimatter Charge S"], {"high:0": "active"}),
    ("ballistic-control", "Kestrel", "Ballistic Control System II", "Unstable Ballistic Control System Mutaplasmid",
     ["Rocket Launcher II, Caldari Navy Scourge Rocket"], {"high:0": "active"}),
    ("entropic-sink", "Kikimora", "Entropic Radiation Sink II", "Unstable Entropic Radiation Sink Mutaplasmid",
     ["Light Entropic Disintegrator II, Meson Exotic Plasma S"], {"high:0": "active"}),
    ("cap-battery", "Vexor", "Large Cap Battery II", "Unstable Large Cap Battery Mutaplasmid",
     ["Damage Control II", "Hobgoblin II x5"], {}),
    ("light-drone", "Vexor", "Hobgoblin II", "Exigent Light Drone Firepower Mutaplasmid",
     ["Drone Damage Amplifier II"], {"drone:0": 5}),
    ("medium-drone", "Gila", "Hammerhead II", "Exigent Medium Drone Navigation Mutaplasmid",
     ["Drone Damage Amplifier II"], {"drone:0": 2}),
    ("heavy-drone", "Dominix", "Ogre II", "Exigent Heavy Drone Durability Mutaplasmid",
     ["Drone Damage Amplifier II"], {"drone:0": 5}),
    ("sentry-drone", "Dominix", "Garde II", "Exigent Sentry Drone Projection Mutaplasmid",
     ["Drone Damage Amplifier II"], {"drone:0": 5}),
)


def tables(sde):
    verify_sde(sde)
    with zipfile.ZipFile(sde) as archive:
        def load(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        return tuple(load(n) for n in ("types", "typeDogma", "dogmaAttributes", "dynamicItemAttributes"))


def generate(sde):
    types, dogma, attrs, rules = tables(sde)
    ids = {r["name"]["en"]: t for t, r in types.items() if r.get("published")}
    cases = []
    for family, hull, base, muta, support, states in FAMILIES:
        rule = rules[ids[muta]]
        result = next(m["resultingType"] for m in rule["inputOutputMapping"] if ids[base] in m["applicableTypes"])
        basis = {a["attributeID"]: a["value"] for a in dogma[ids[base]]["dogmaAttributes"]}
        drone = "drone:0" in states
        for mode in ("min", "max", "mixed"):
            cid = f"mut-{family}-{mode}"
            values = []
            for n, row in enumerate(sorted(rule["attributeIDs"], key=lambda r: r["_key"])):
                a, b = sorted((basis[row["_key"]] * row["min"], basis[row["_key"]] * row["max"]))
                value = a if mode == "min" else b if mode == "max" else (a, (a + b) / 2, b)[n % 3]
                values.append(f"{attrs[row['_key']]['name']} {value!r}")
            # Alternate native Pyfa base-name and explicit result-name inputs; suffix follows quantity.
            item = base if mode != "max" else types[result]["name"]["en"]
            line = f"{item} x{states['drone:0']} [1]" if drone else f"{item} [1]"
            eft = "\n".join([f"[{hull}, {cid}]", *support, line, "", f"[1] {base}", muta, ", ".join(values)])
            case = {"id": cid, "source": "synthetic mutation", "eft": eft, "skills": "all5"}
            case["droneActive" if drone else "states"] = states
            path = ROOT / f"cases/fits/{cid}.json"
            with path.open("w", encoding="utf-8", newline="\n") as stream:
                stream.write(json.dumps(case, indent=2, allow_nan=False) + "\n")
            cases.append(cid)
    return cases


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sde", type=Path, default=DEFAULT_SDE)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--python", type=Path, default=ROOT / ".tools/pyfa-venv/Scripts/python.exe")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    args = parser.parse_args()
    cases = generate(args.sde)
    print(f"Generated {len(cases)} explicit synthetic mutation inputs", flush=True)
    if args.capture:
        subprocess.run([str(args.python), str(ROOT / "tools/capture/pyfa/capture.py"),
                        "--sde", str(args.sde), "--pyfa", str(args.pyfa), "--warp-speed", "--cargo-capacity",
                        "--lock-times", *[arg for case in cases for arg in ("--case", case)]], check=True)


if __name__ == "__main__":
    main()
