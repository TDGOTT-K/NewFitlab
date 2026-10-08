"""Capture #142 controls using the existing pinned Pyfa/legacy paths; validate attribute-free actions.

Run with --inputs to generate only the eight inputs, or --validate to verify committed references.
Otherwise supply --python, --pyfa and --sde as needed after the normal Pyfa setup.
No existing unrelated input or reference is refreshed. Legacy raw outputs stay in its artifacts directory.
"""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[2]
LEGACY_COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
FAMILIES = (
    ("projectile", 34, 55, "Rifter", "125mm Gatling AutoCannon I,EMP S"),
    ("hybrid", 34, 74, "Merlin", "125mm Railgun I,Antimatter Charge S"),
    ("energy", 10, 53, "Punisher", "Dual Light Pulse Laser I,Multifrequency S"),
    ("drone", 10, 100, "Vexor", "Hobgoblin I x1"),
)


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def case_id(family, state):
    return f"inventory-{family}-{state}"


def inputs():
    for family, effect, _, hull, item in FAMILIES:
        for state in ("online", "active"):
            name = case_id(family, state)
            case = {"id": name, "source": f"issue #142 effect {effect} paired static attribute control",
                    "eft": f"[{hull}, inventory action control]\n{item}", "skills": "all5"}
            if family == "drone":
                case["droneActive"] = {"drone:0": int(state == "active")}
            elif state == "active":
                case["states"] = {"high:0": "active"}
            path = ROOT / "cases/fits" / f"{name}.json"
            path.write_text(json.dumps(case, indent=2) + "\n", encoding="utf-8")


def evidence(sde):
    lock = read(ROOT / "data/source-lock.json")
    if hashlib.sha256(sde.read_bytes()).hexdigest() != lock["sha256"]:
        raise ValueError("SDE SHA256 does not match the source lock")
    with zipfile.ZipFile(sde) as archive:
        effects = {r["_key"]: r for r in map(json.loads, archive.open("dogmaEffects.jsonl"))}
        attributes = {r["_key"]: r for r in map(json.loads, archive.open("dogmaAttributes.jsonl"))}
        types = {r["name"]["en"]: r for r in map(json.loads, archive.open("types.jsonl"))}
        dogma = {r["_key"]: r for r in map(json.loads, archive.open("typeDogma.jsonl"))}
    for effect in (10, 34):
        row = effects[effect]
        bindings = {"effectCategoryID": 2, "dischargeAttributeID": 6, "durationAttributeID": 51,
                    "rangeAttributeID": 54, "falloffAttributeID": 158, "trackingSpeedAttributeID": 160}
        if row.get("modifierInfo") or any(row.get(k) != v for k, v in bindings.items()):
            raise ValueError(f"Effect {effect} no longer matches the inspected action-only data")
        print(f"Complete pinned SDE effect {effect}: {json.dumps(row, sort_keys=True)}")
    for family, effect, group, _, item in FAMILIES:
        name = item.split(",")[0].removesuffix(" x1")
        row = types[name]
        if row["groupID"] != group or not any(e["effectID"] == effect and e["isDefault"]
                                             for e in dogma[row["_key"]]["dogmaEffects"]):
            raise ValueError(f"{family} control does not exercise its declared default effect")
    if attributes[763]["name"] != "maxGroupActive" or attributes[763]["defaultValue"] != 0:
        raise ValueError("Legacy active-group admission default no longer matches the inspected SDE")


def validate():
    for source in ("pyfa", "legacy"):
        for family, _, _, _, _ in FAMILIES:
            pair = [read(ROOT / f"cases/ref/{source}/{case_id(family, s)}.json")
                    for s in ("online", "active")]
            for state, ref in zip(("online", "active"), pair):
                if ref["case"] != case_id(family, state) or ref["generator"]["data"] != "3503375":
                    raise ValueError(f"{source}/{family}: incorrect capture provenance")
                version = "v2.68.0" if source == "pyfa" else LEGACY_COMMIT
                if ref["generator"]["tool"] != source or ref["generator"]["version"] != version:
                    raise ValueError(f"{source}/{family}: incorrect reference engine version")
                if source == "legacy":
                    lock = read(ROOT / "data/source-lock.json")
                    if ref["generator"]["sourceSha256"] != lock["sha256"]:
                        raise ValueError(f"{source}/{family}: incorrect SDE fingerprint")
                if ref.get("dataMismatch") or ref.get("comparisonExclusions"):
                    raise ValueError(f"{source}/{family}: control has drift or exclusions")
            # Frozen EveFitting active-group admission reads 763 only when active. It has no write.
            # Retain the captured field; establish its exact default separately from numerical changes.
            if source == "legacy" and family != "drone":
                online = pair[0]["items"]["high:0"]
                active = pair[1]["items"]["high:0"]
                if "763" in online or active.get("763") != 0:
                    raise ValueError(f"{source}/{family}: unexpected active-group admission readout")
                pair[0]["items"]["high:0"] = dict(online, **{"763": 0})
            if pair[0]["items"] != pair[1]["items"]:
                raise ValueError(f"{source}/{family}: activation changed static attributes")
            component = "drone" if family == "drone" else "turret"
            derived = {f"{kind}.{part}" for kind in ("dps", "volley") for part in (component, "total")}
            stable = [{k: v for k, v in ref["stats"].items() if k not in derived} for ref in pair]
            if stable[0] != stable[1]:
                raise ValueError(f"{source}/{family}: activation changed other static statistics")
            for key in derived:
                if pair[0]["stats"][key] != 0 or pair[1]["stats"][key] <= 0:
                    raise ValueError(f"{source}/{family}: expected existing active damage readout at {key}")
            print(f"{source}/{family}: unchanged static attribute values and non-damage statistics")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--inputs", action="store_true")
    mode.add_argument("--validate", action="store_true")
    parser.add_argument("--python", type=Path, default=ROOT / ".tools/pyfa-venv/Scripts/python.exe")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--sde", type=Path,
                        default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    args = parser.parse_args()
    if args.inputs:
        inputs()
        return
    evidence(args.sde)
    if args.validate:
        validate()
        return
    inputs()
    cases = [arg for family, _, _, _, _ in FAMILIES for state in ("online", "active")
             for arg in ("--case", case_id(family, state))]
    flags = ["--warp-speed", "--cargo-capacity", "--lock-times"]
    subprocess.run([str(args.python), str(ROOT / "tools/capture/pyfa/capture.py"),
                    "--pyfa", str(args.pyfa), "--sde", str(args.sde), *flags, *cases], check=True)
    (ROOT / ".cache").mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="inventory-actions-", dir=ROOT / ".cache") as output:
        subprocess.run([sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                        "--output", output, "--workers", "2", *flags, *cases], check=True)
        for family, _, _, _, _ in FAMILIES:
            for state in ("online", "active"):
                name = case_id(family, state) + ".json"
                shutil.copyfile(Path(output) / name, ROOT / "cases/ref/legacy" / name)
    validate()


if __name__ == "__main__":
    main()
