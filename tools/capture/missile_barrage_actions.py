"""#151: audit the complete pinned SDE and capture bounded static controls for effects 9/263.

--inputs generates only new inputs; --validate checks committed paired captures without writing references.
Normal capture uses unchanged Pyfa and frozen legacy APIs; raw legacy results remain in its printed artifacts path.
This does not capture or decide flight timing, acceleration, arrival or expiry (#147).
"""
import argparse
import ast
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
PYFA_SHA256 = "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
FAMILIES = (
    ("missile-light", 9, "Kestrel", "Light Missile Launcher I,Mjolnir Light Missile", "missile"),
    ("missile-heavy", 9, "Caracal", "Heavy Missile Launcher I,Scourge Heavy Missile", "missile"),
    ("barrage-projectile", 263, "Rifter", "125mm Gatling AutoCannon I,EMP S", "turret"),
    ("barrage-energy", 263, "Punisher", "Dual Afocal Light Laser I,Multifrequency S", "turret"),
)


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def case_id(family, state):
    return f"inventory-{family}-{state}"


def inputs():
    for family, effect, hull, item, _ in FAMILIES:
        for state in ("online", "active"):
            name = case_id(family, state)
            case = {"id": name, "source": f"issue #151 effect {effect} paired static attribute control",
                    "eft": f"[{hull}, static action control]\n{item}", "skills": "all5"}
            if state == "active":
                case["states"] = {"high:0": "active"}
            (ROOT / f"cases/fits/{name}.json").write_text(json.dumps(case, indent=2) + "\n", encoding="utf-8")


def evidence(sde, pyfa):
    lock = read(ROOT / "data/source-lock.json")
    if hashlib.sha256(sde.read_bytes()).hexdigest() != lock["sha256"]:
        raise ValueError("SDE SHA256 does not match the source lock")
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, dogma = table("dogmaEffects"), table("types"), table("typeDogma")
        attributes = table("dogmaAttributes")
    for aid, name in ((6, "capacitorNeed"), (763, "maxGroupActive")):
        if attributes[aid]["name"] != name or attributes[aid]["defaultValue"] != 0:
            raise ValueError(f"Legacy additional default read {aid} changed")
    bindings = {9: {}, 263: {"dischargeAttributeID": 6, "durationAttributeID": 51,
                           "rangeAttributeID": 54, "falloffAttributeID": 328, "trackingSpeedAttributeID": 160}}
    for effect, expected in bindings.items():
        row = effects[effect]
        actual = {k: v for k, v in row.items() if k.endswith("AttributeID")}
        if (row.get("modifierInfo") or any("expression" in k.lower() for k in row)
                or row["effectCategoryID"] != 2 or not row["isOffensive"] or actual != expected):
            raise ValueError(f"Effect {effect} differs from the inspected action-only record")
        used = [(t, e) for t, d in dogma.items() if t in types and types[t].get("published")
                for e in d.get("dogmaEffects", []) if e["effectID"] == effect]
        if len(used) != (184 if effect == 9 else 168):
            raise ValueError(f"Effect {effect} published references changed")
        if effect == 263:
            groups = [types[t]["groupID"] for t, _ in used]
            if any(e["isDefault"] for _, e in used) or groups.count(55) != 167 or groups.count(53) != 1:
                raise ValueError("Barrage non-default weapon usage changed")
        print(f"Complete pinned SDE effect {effect}: {json.dumps(row, sort_keys=True)}")
    names = {t["name"]["en"]: t["_key"] for t in types.values()}
    for _, effect, _, item, _ in FAMILIES:
        module, charge = item.split(",")
        tid = names[charge if effect == 9 else module]
        if not any(e["effectID"] == effect and e["isDefault"] == (effect == 9)
                   for e in dogma[tid]["dogmaEffects"]):
            raise ValueError(f"{item} does not carry its declared effect")
    # Verify actual upstream dispatch sources against the pinned source archive, without modifying Pyfa.
    source_zip = pyfa.parent / "pyfa-v2.68.0.zip"
    if hashlib.sha256(source_zip.read_bytes()).hexdigest() != PYFA_SHA256:
        raise ValueError("Pyfa source archive is not pinned v2.68.0")
    with zipfile.ZipFile(source_zip) as archive:
        for relative in ("eos/effects.py", "eos/gamedata.py", "eos/saveddata/module.py"):
            if (pyfa / relative).read_bytes() != archive.read("Pyfa-2.68.0/" + relative):
                raise ValueError(f"Modified upstream Pyfa source: {relative}")
    classes = {n.name for n in ast.parse((pyfa / "eos/effects.py").read_text(encoding="utf-8")).body
               if isinstance(n, ast.ClassDef)}
    if "Effect9" in classes or "Effect263" in classes:
        raise ValueError("Pyfa effect dispatch changed; re-audit handlers")
    print("Pinned Pyfa has no Effect9/Effect263; gamedata dispatches both to DummyEffect.handler")


def validate(raw=None):
    lock = read(ROOT / "data/source-lock.json")
    for source in ("pyfa", "legacy"):
        for family, _, _, _, component in FAMILIES:
            pair = [read(ROOT / f"cases/ref/{source}/{case_id(family, s)}.json") for s in ("online", "active")]
            for state, ref in zip(("online", "active"), pair):
                gen = ref["generator"]
                version = "v2.68.0" if source == "pyfa" else LEGACY_COMMIT
                if (ref["case"] != case_id(family, state) or gen["tool"] != source
                        or gen["data"] != "3503375" or gen["version"] != version):
                    raise ValueError(f"{source}/{family}: incorrect capture provenance")
                if source == "legacy" and gen["sourceSha256"] != lock["sha256"]:
                    raise ValueError(f"{source}/{family}: incorrect SDE fingerprint")
                if ref.get("dataMismatch") or ref.get("comparisonExclusions"):
                    raise ValueError(f"{source}/{family}: control has drift or exclusions")
            # Active legacy admission additionally reads 763's declared default (0), without writing it.
            items = [dict(ref["items"]) for ref in pair]
            if source == "legacy":
                online, active = (item["high:0"] for item in items)
                defaults = (6, 763) if component == "missile" else (763,)
                for aid in defaults:
                    if str(aid) in online or active.get(str(aid)) != 0:
                        raise ValueError(f"{source}/{family}: unexpected additional default read {aid}")
                items[0]["high:0"] = dict(online, **{str(aid): 0 for aid in defaults})
                if raw:
                    captured = read(raw / case_id(family, "active") / "sde-fit.json")
                    for aid in defaults:
                        trace = captured["attributes"][f"module.eft-2/{aid}"]
                        if (trace["origin"] != "declared_dogma_default" or trace["baseValue"] != 0
                                or trace["value"] != 0 or trace["dependencies"] or trace["steps"]):
                            raise ValueError(f"{family}: additional read {aid} is not an unchanged default")
                    eid = 9 if component == "missile" else 263
                    for state in ("online", "active"):
                        status = "outside_static_projection" if eid == 9 and state == "active" else "inactive_state"
                        captured = read(raw / case_id(family, state) / "sde-fit.json")
                        entries = [e for e in captured["coverage"] if e["effectId"] == eid]
                        if len(entries) != 1 or entries[0]["status"] != status:
                            raise ValueError(f"{family}/{state}: effect {eid} dispatch changed")
            if items[0] != items[1]:
                raise ValueError(f"{source}/{family}: activation changed static attributes")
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
    parser.add_argument("--legacy-raw", type=Path, help="Also validate raw legacy dispatch and extra default traces")
    args = parser.parse_args()
    if args.inputs:
        inputs()
        return
    evidence(args.sde, args.pyfa)
    if not args.validate:
        inputs()
        cases = [arg for family, _, _, _, _ in FAMILIES for state in ("online", "active")
                 for arg in ("--case", case_id(family, state))]
        flags = ["--warp-speed", "--cargo-capacity", "--lock-times"]
        subprocess.run([str(args.python), str(ROOT / "tools/capture/pyfa/capture.py"),
                        "--pyfa", str(args.pyfa), "--sde", str(args.sde), *flags, *cases], check=True)
        (ROOT / ".cache").mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(prefix="missile-barrage-", dir=ROOT / ".cache") as output:
            subprocess.run([sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                            "--output", output, "--workers", "2", *flags, *cases], check=True)
            for family, _, _, _, _ in FAMILIES:
                for state in ("online", "active"):
                    name = case_id(family, state) + ".json"
                    shutil.copyfile(Path(output) / name, ROOT / "cases/ref/legacy" / name)
    validate(args.legacy_raw)


if __name__ == "__main__":
    main()
