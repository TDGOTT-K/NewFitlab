"""#156: complete pinned SDE/reference audit and paired source-fit controls for 6188/6186.

No recipient projection or C8 combat is captured. References come from unchanged upstream APIs.
--inputs writes only this batch's inputs; --validate checks captures without rewriting references.
"""
import argparse
import ast
import hashlib
import json
import os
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
    ("remote-armor-small", 6188, "Rifter", "Small Remote Armor Repairer II", 84),
    ("remote-shield-small", 6186, "Rifter", "Small Remote Shield Booster II", 68),
    ("remote-armor-bonused", 6188, "Augoror", "Medium Remote Armor Repairer II", 84),
    ("remote-shield-bonused", 6186, "Osprey", "Medium Remote Shield Booster II", 68),
)


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def case_id(family, state):
    return f"inventory-{family}-{state}"


def inputs():
    for family, effect, hull, item, _ in FAMILIES:
        for state in ("online", "active"):
            name = case_id(family, state)
            case = {"id": name, "source": f"issue #156 effect {effect} paired source static control; no recipient",
                    "eft": f"[{hull}, Remote repair static control]\n{item}", "skills": "all5"}
            if state == "active":
                case["states"] = {"high:0": "active"}
            (ROOT / f"cases/fits/{name}.json").write_text(json.dumps(case, indent=2) + "\n", encoding="utf-8")


def evidence(sde, pyfa, legacy):
    lock = read(ROOT / "data/source-lock.json")
    if hashlib.sha256(sde.read_bytes()).hexdigest() != lock["sha256"]:
        raise ValueError("SDE SHA256 does not match the source lock")
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, dogma = table("dogmaEffects"), table("types"), table("typeDogma")
        attributes = table("dogmaAttributes")
    bindings = {"dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54,
                "falloffAttributeID": 2044, "resistanceAttributeID": 2116}
    for effect, count, group, amount in ((6188, 45, 325, 84), (6186, 44, 41, 68)):
        row = effects[effect]
        actual = {k: v for k, v in row.items() if k.endswith("AttributeID")}
        if (row.get("modifierInfo") or any("expression" in k.lower() for k in row)
                or row["effectCategoryID"] != 2 or not row["isAssistance"] or row["isOffensive"]
                or actual != bindings):
            raise ValueError(f"Effect {effect} differs from the audited source-parameter record")
        used = [(t, e) for t, d in dogma.items() if t in types and types[t].get("published")
                for e in d.get("dogmaEffects", []) if e["effectID"] == effect]
        if len(used) != count or any(types[t]["groupID"] != group or not e["isDefault"] for t, e in used):
            raise ValueError(f"Effect {effect} published usage changed")
        for tid, _ in used:
            attrs = {a["attributeID"]: a["value"] for a in dogma[tid].get("dogmaAttributes", [])}
            if any(a not in attrs for a in (amount, 6, 73, 54, 2044)):
                raise ValueError(f"Type {tid} lacks explicit source repair parameters")
        print(f"Complete SDE effect {effect}: {json.dumps(row, sort_keys=True)}; published types={count}")
    for aid, name in ((6, "capacitorNeed"), (73, "duration"), (54, "maxRange"),
                      (2044, "falloffEffectiveness"), (2116, "remoteRepairImpedance"),
                      (84, "armorDamageAmount"), (68, "shieldBonus")):
        if attributes[aid]["name"] != name:
            raise ValueError(f"Parameter attribute {aid} changed")
    if attributes[763]["defaultValue"] != 0:
        raise ValueError("Legacy maxGroupActive default changed")
    names = {t["name"]["en"]: t["_key"] for t in types.values()}
    for _, effect, _, item, _ in FAMILIES:
        if not any(e["effectID"] == effect and e["isDefault"] for e in dogma[names[item]]["dogmaEffects"]):
            raise ValueError(f"Control {item} does not carry effect {effect}")
    source_zip = pyfa.parent / "pyfa-v2.68.0.zip"
    if hashlib.sha256(source_zip.read_bytes()).hexdigest() != PYFA_SHA256:
        raise ValueError("Pyfa archive is not pinned v2.68.0")
    with zipfile.ZipFile(source_zip) as archive:
        for relative in ("eos/effects.py", "eos/gamedata.py", "eos/saveddata/module.py"):
            if (pyfa / relative).read_bytes() != archive.read("Pyfa-2.68.0/" + relative):
                raise ValueError(f"Modified upstream Pyfa source: {relative}")
    tree = ast.parse((pyfa / "eos/effects.py").read_text(encoding="utf-8"))
    for effect in (6188, 6186):
        handler = next(n for n in tree.body if isinstance(n, ast.ClassDef) and n.name == f"Effect{effect}")
        print(ast.get_source_segment((pyfa / "eos/effects.py").read_text(encoding="utf-8"), handler))
    # Read actual frozen dispatch/projector, not the legacy checkout's moving HEAD.
    for name in ("EveRepairs.cs", "EveFitting.cs"):
        result = subprocess.run(["git", "-C", str(legacy), "show",
                                 f"{LEGACY_COMMIT}:src/NEngine.Core/Dogma/{name}"],
                                check=True, capture_output=True, text=True, encoding="utf-8")
        if name == "EveRepairs.cs":
            print(result.stdout)
        else:
            lines = result.stdout.splitlines()
            start = next(i for i, line in enumerate(lines) if "if(item.CategoryId==7&&EveRepairs.Recognized" in line)
            print("\n".join(lines[start:start + 9]))


def validate(raw=None):
    for family, _, hull, item, _ in FAMILIES:
        online, active = (read(ROOT / f"cases/fits/{case_id(family, s)}.json") for s in ("online", "active"))
        if (online["eft"] != f"[{hull}, Remote repair static control]\n{item}"
                or online["skills"] != "all5" or "states" in online
                or active != dict(online, id=case_id(family, "active"), states={"high:0": "active"})):
            raise ValueError(f"{family}: inputs are not the audited identical-fit state pair")
    for source in ("pyfa", "legacy"):
        for family, effect, _, _, amount in FAMILIES:
            pair = [read(ROOT / f"cases/ref/{source}/{case_id(family, s)}.json") for s in ("online", "active")]
            for state, ref in zip(("online", "active"), pair):
                gen = ref["generator"]
                version = "v2.68.0" if source == "pyfa" else LEGACY_COMMIT
                if (ref["case"] != case_id(family, state) or gen["tool"] != source
                        or gen["version"] != version or gen["data"] != "3503375"):
                    raise ValueError(f"{source}/{family}: incorrect capture provenance")
                if source == "legacy" and gen["sourceSha256"] != read(ROOT / "data/source-lock.json")["sha256"]:
                    raise ValueError(f"{source}/{family}: incorrect SDE fingerprint")
                if ref.get("dataMismatch") or ref.get("comparisonExclusions"):
                    raise ValueError(f"{source}/{family}: drift or excluded comparison")
                if any(ref["stats"][f"repair.{layer}_hp_s"] != 0 for layer in ("armor", "shield")):
                    raise ValueError(f"{source}/{family}: remote repair leaked into local output")
                module = ref["items"]["high:0"]
                if any(module[str(a)] <= 0 for a in (amount, 6, 73, 54, 2044)):
                    raise ValueError(f"{source}/{family}: missing final source parameters")
            if pair[0]["stats"] != pair[1]["stats"]:
                raise ValueError(f"{source}/{family}: activation changed source-fit statistics")
            items = [dict(ref["items"]) for ref in pair]
            if source == "legacy":
                # Active admission reads maxGroupActive's declared default; it does not write an attribute.
                online, active = (item["high:0"] for item in items)
                if "763" in online or active.get("763") != 0:
                    raise ValueError(f"{source}/{family}: unexpected activation-only read")
                items[0]["high:0"] = dict(online, **{"763": 0})
                if raw:
                    capture = read(raw / case_id(family, "active") / "sde-fit.json")
                    trace = capture["attributes"]["module.eft-2/763"]
                    if (trace["origin"] != "declared_dogma_default" or trace["baseValue"] != 0
                            or trace["value"] != 0 or trace["dependencies"] or trace["steps"]):
                        raise ValueError(f"{family}: activation read is not an unchanged default")
            if items[0] != items[1]:
                raise ValueError(f"{source}/{family}: activation changed source-fit attribute readouts")
            if raw and source == "legacy":
                for state in ("online", "active"):
                    capture = read(raw / case_id(family, state) / "sde-fit.json")
                    entries = [e for e in capture["coverage"] if e["effectId"] == effect]
                    if len(entries) != 1 or entries[0]["status"] != "outside_static_projection":
                        raise ValueError(f"{family}/{state}: frozen legacy dispatch changed")
                    projection = capture["repairs"]["eft-2"]
                    module = pair[0]["items"]["high:0"]
                    if (projection["active"] != (state == "active")
                            or projection["payload"]["targeting"] != "remote"
                            or projection["payload"]["amount"] != module[str(amount)]
                            or projection["cycleSeconds"] != module["73"] / 1000
                            or projection["capacitorPerCycle"] != module["6"]
                            or projection["remoteRange"]["optimalMeters"] != module["54"]
                            or projection["remoteRange"]["falloffMeters"] != module["2044"]):
                        raise ValueError(f"{family}/{state}: projection does not read final source attributes")
                    for aid in (amount, 6, 73, 54, 2044):
                        steps = capture["attributes"][f"module.eft-2/{aid}"]["steps"]
                        if any(step["effectId"] in (6188, 6186) for step in steps):
                            raise ValueError(f"{family}/{state}: repair action wrote a source attribute")
                        print(f"{family}/{state}/{aid}: source modifier effects {[s['effectId'] for s in steps]}")
            print(f"{source}/{family}: stable static attributes/stats; source parameters present; local repair zero")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--inputs", action="store_true")
    mode.add_argument("--validate", action="store_true")
    parser.add_argument("--python", type=Path, default=ROOT / ".tools/pyfa-venv/Scripts/python.exe")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--sde", type=Path,
                        default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--legacy-root", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--legacy-raw", type=Path, help="Verify raw frozen dispatch and attribute traces")
    args = parser.parse_args()
    if args.inputs:
        inputs()
        return
    evidence(args.sde, args.pyfa, args.legacy_root)
    if not args.validate:
        inputs()
        cases = [arg for family, _, _, _, _ in FAMILIES for state in ("online", "active")
                 for arg in ("--case", case_id(family, state))]
        flags = ["--warp-speed", "--cargo-capacity", "--lock-times"]
        subprocess.run([str(args.python), str(ROOT / "tools/capture/pyfa/capture.py"),
                        "--pyfa", str(args.pyfa), "--sde", str(args.sde), *flags, *cases], check=True)
        (ROOT / ".cache").mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(prefix="remote-repair-", dir=ROOT / ".cache") as output:
            capture = subprocess.run([sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                                      "--legacy-root", str(args.legacy_root), "--output", output,
                                      "--workers", "2", *flags, *cases], check=True, capture_output=True,
                                     text=True, encoding="utf-8", env=dict(os.environ, PYTHONIOENCODING="utf-8"))
            print(capture.stdout)
            print(capture.stderr, file=sys.stderr)
            args.legacy_raw = Path(next(line.removeprefix("Raw capture: ") for line in capture.stdout.splitlines()
                                        if line.startswith("Raw capture: ")))
            for family, _, _, _, _ in FAMILIES:
                for state in ("online", "active"):
                    name = case_id(family, state) + ".json"
                    shutil.copyfile(Path(output) / name, ROOT / "cases/ref/legacy" / name)
    validate(args.legacy_raw)


if __name__ == "__main__":
    main()
