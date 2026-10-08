"""#159: complete pinned SDE/handler audit and paired source controls for effect 6184.

No recipient or C8 simulation. Answers come from the unchanged reference engines.
--validate checks committed captures; --legacy-raw additionally checks source traces.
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

from remote_repair_actions import LEGACY_COMMIT, PYFA_SHA256, ROOT, read

FAMILIES = (
    ("small", "Rifter", "Small Remote Capacitor Transmitter II", {6: {5607}}),
    ("amount", "Augoror", "Medium Remote Capacitor Transmitter II", {6: {5607}, 90: {5121}, 54: {2133}}),
    ("guardian", "Guardian", "Large Remote Capacitor Transmitter II", {6: {5607, 1181}, 54: {1182}}),
    ("basilisk", "Basilisk", "Large Remote Capacitor Transmitter II", {6: {5607, 1183}, 54: {1184}}),
)
PARAMETERS = (90, 6, 73, 54, 2044, 2138)


def case_id(family, state):
    return f"inventory-remote-cap-{family}-{state}"


def inputs():
    for family, hull, item, _ in FAMILIES:
        for state in ("online", "active"):
            name = case_id(family, state)
            case = {"id": name, "source": "issue #159 effect 6184 paired source static control; no recipient",
                    "eft": f"[{hull}, Remote capacitor static control]\n{item}", "skills": "all5"}
            if state == "active":
                case["states"] = {"high:0": "active"}
            (ROOT / f"cases/fits/{name}.json").write_text(json.dumps(case, indent=2) + "\n", encoding="utf-8")


def evidence(sde, pyfa, legacy):
    lock = read(ROOT / "data/source-lock.json")
    if hashlib.sha256(sde.read_bytes()).hexdigest() != lock["sha256"]:
        raise ValueError("SDE fingerprint differs from source lock")
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, dogma, attributes = (table(n) for n in
                                             ("dogmaEffects", "types", "typeDogma", "dogmaAttributes"))
    row = effects[6184]
    bindings = {"dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54,
                "falloffAttributeID": 2044, "resistanceAttributeID": 2116}
    if (row.get("modifierInfo") or any("expression" in k.lower() for k in row)
            or row["effectCategoryID"] != 2 or not row["isAssistance"] or row["isOffensive"]
            or {k: v for k, v in row.items() if k.endswith("AttributeID")} != bindings):
        raise ValueError("Effect differs from audited source-parameter record")
    uses = [(tid, e) for tid, d in dogma.items() for e in d.get("dogmaEffects", []) if e["effectID"] == 6184]
    published = [(tid, e) for tid, e in uses if types[tid].get("published")]
    if len(uses) != 45 or len(published) != 37:
        raise ValueError("Complete/published effect usage changed")
    for tid, effect in published:
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        if (types[tid]["groupID"] != 67 or not effect["isDefault"] or attrs.get(2138) != 2116
                or 3423 not in {attrs.get(a) for a in (182, 183, 184, 1285, 1289, 1290)}
                or any(a not in attrs for a in (90, 6, 73, 54))
                or (2044 not in attrs and attributes[2044]["defaultValue"] != 0)):
            raise ValueError(f"Type {tid} differs from admitted source binding")
    print(f"Complete effect: {json.dumps(row, sort_keys=True)}; all uses=45; published=37")
    print("Published type IDs:", [tid for tid, _ in published])
    for aid, name, unit in ((90, "powerTransferAmount", 120), (6, "capacitorNeed", 114),
                            (73, "duration", 101), (54, "maxRange", 1), (2044, "falloffEffectiveness", 1),
                            (2116, "remoteRepairImpedance", 108), (2138, "remoteResistanceID", 119)):
        if attributes[aid]["name"] != name or attributes[aid]["unitID"] != unit:
            raise ValueError(f"Source attribute {aid} changed")
    names = {t["name"]["en"]: t["_key"] for t in types.values()}
    for _, hull, item, bonuses in FAMILIES:
        if not any(e["effectID"] == 6184 and e["isDefault"] for e in dogma[names[item]]["dogmaEffects"]):
            raise ValueError(f"{item}: control action changed")
        hull_effects = {e["effectID"] for e in dogma[names[hull]]["dogmaEffects"]}
        skill_effects = {e["effectID"] for e in dogma[3423]["dogmaEffects"]}
        for aid, ids in bonuses.items():
            if not ids <= hull_effects | skill_effects:
                raise ValueError(f"{hull}: source bonus binding changed")
            for eid in sorted(ids):
                if not any(m["modifiedAttributeID"] == aid for m in effects[eid]["modifierInfo"]):
                    raise ValueError(f"{eid}: bonus target changed")
                print(f"{hull}/{aid}: {json.dumps(effects[eid], sort_keys=True)}")
    archive_path = pyfa.parent / "pyfa-v2.68.0.zip"
    if hashlib.sha256(archive_path.read_bytes()).hexdigest() != PYFA_SHA256:
        raise ValueError("Pyfa archive is not pinned v2.68.0")
    with zipfile.ZipFile(archive_path) as archive:
        for relative in ("eos/effects.py", "eos/gamedata.py", "eos/saveddata/module.py", "eos/saveddata/fit.py"):
            if (pyfa / relative).read_bytes() != archive.read("Pyfa-2.68.0/" + relative):
                raise ValueError(f"Modified Pyfa source: {relative}")
    source = (pyfa / "eos/effects.py").read_text(encoding="utf-8")
    handler = next(n for n in ast.parse(source).body if isinstance(n, ast.ClassDef) and n.name == "Effect6184")
    print(ast.get_source_segment(source, handler))
    source = (pyfa / "eos/saveddata/fit.py").read_text(encoding="utf-8")
    fit = next(n for n in ast.parse(source).body if isinstance(n, ast.ClassDef) and n.name == "Fit")
    drain = next(n for n in fit.body if isinstance(n, ast.FunctionDef) and n.name == "addDrain")
    print(ast.get_source_segment(source, drain))
    for name in ("EveEnergy.cs", "EveFitting.cs"):
        result = subprocess.run(["git", "-C", str(legacy), "show",
                                 f"{LEGACY_COMMIT}:src/NEngine.Core/Dogma/{name}"],
                                check=True, capture_output=True, text=True, encoding="utf-8")
        if name == "EveEnergy.cs":
            print(result.stdout)
        else:
            lines = result.stdout.splitlines()
            for marker in ("if(item.CategoryId==7&&EveEnergy.Recognized", "var energyEffects=effects.Where"):
                start = next(i for i, line in enumerate(lines) if marker in line)
                print("\n".join(lines[start:start + 7]))


def validate(raw=None):
    for family, hull, item, bonuses in FAMILIES:
        online, active = (read(ROOT / f"cases/fits/{case_id(family, s)}.json") for s in ("online", "active"))
        if (online["eft"] != f"[{hull}, Remote capacitor static control]\n{item}"
                or online["skills"] != "all5" or "states" in online
                or active != dict(online, id=case_id(family, "active"), states={"high:0": "active"})):
            raise ValueError(f"{family}: controls are not identical-fit state pairs")
        refs = {}
        for source in ("pyfa", "legacy"):
            refs[source] = [read(ROOT / f"cases/ref/{source}/{case_id(family, s)}.json")
                            for s in ("online", "active")]
            for state, ref in zip(("online", "active"), refs[source]):
                gen = ref["generator"]
                if (ref["case"] != case_id(family, state) or gen["tool"] != source or gen["data"] != "3503375"
                        or gen["version"] != ("v2.68.0" if source == "pyfa" else LEGACY_COMMIT)
                        or ref.get("dataMismatch") or ref.get("comparisonExclusions")):
                    raise ValueError(f"{source}/{family}: provenance, drift or exclusion")
                if source == "legacy" and gen["sourceSha256"] != read(ROOT / "data/source-lock.json")["sha256"]:
                    raise ValueError("Legacy SDE fingerprint differs")
                if any(str(a) not in ref["items"]["high:0"] for a in PARAMETERS if a != 2044):
                    raise ValueError("Missing final source parameter")
            pair = refs[source]
            items = [dict(r["items"]) for r in pair]
            if source == "legacy":
                if "763" in items[0]["high:0"] or items[1]["high:0"].get("763") != 0:
                    raise ValueError("Unexpected activation-only read")
                items[0]["high:0"] = dict(items[0]["high:0"], **{"763": 0})
            if items[0] != items[1] or pair[0]["stats"] != pair[1]["stats"]:
                raise ValueError(f"{source}/{family}: activation changed source attributes or statistics")
            print(f"{source}/{family}: stable source attributes and statistics")
        for aid in PARAMETERS:
            values = [refs[s][0]["items"]["high:0"].get(str(aid), 0) for s in ("pyfa", "legacy")]
            if values[0] != values[1]:
                raise ValueError(f"{family}/{aid}: reference disagreement {values}")
        if raw:
            for state in ("online", "active"):
                capture = read(raw / case_id(family, state) / "sde-fit.json")
                entry = [e for e in capture["coverage"] if e["effectId"] == 6184]
                if len(entry) != 1 or entry[0]["status"] != "outside_static_projection":
                    raise ValueError("Frozen legacy dispatch changed")
                projection = capture["energy"]["eft-2"]
                module = refs["legacy"][0]["items"]["high:0"]
                fields = {"amountGj": 90, "capacitorPerCycle": 6, "optimalMeters": 54,
                          "falloffMeters": 2044, "targetResistanceAttributeId": 2138}
                if (projection["active"] != (state == "active") or projection["operation"] != "transmit"
                        or projection["cycleSeconds"] != module["73"] / 1000
                        or any(projection[k] != module[str(a)] for k, a in fields.items())):
                    raise ValueError("Energy projection differs from final source attributes")
                for aid in PARAMETERS:
                    steps = capture["attributes"][f"module.eft-2/{aid}"]["steps"]
                    effects = {s["effectId"] for s in steps}
                    if 6184 in effects or not bonuses.get(aid, set()) <= effects:
                        raise ValueError(f"{family}/{aid}: missing bonus or action wrote a source attribute")
                    print(f"{family}/{state}/{aid}: source modifier effects {sorted(effects)}")
                if state == "active":
                    trace = capture["attributes"]["module.eft-2/763"]
                    if (trace["origin"] != "declared_dogma_default" or trace["baseValue"] != 0
                            or trace["value"] != 0 or trace["dependencies"] or trace["steps"]):
                        raise ValueError("Activation-only read is not an unchanged declared default")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--python", type=Path, default=ROOT / ".tools/pyfa-venv/Scripts/python.exe")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--sde", type=Path,
                        default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--legacy-root", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--legacy-raw", type=Path)
    args = parser.parse_args()
    evidence(args.sde, args.pyfa, args.legacy_root)
    if not args.validate:
        inputs()
        cases = [arg for family, _, _, _ in FAMILIES for state in ("online", "active")
                 for arg in ("--case", case_id(family, state))]
        flags = ["--warp-speed", "--cargo-capacity", "--lock-times"]
        subprocess.run([str(args.python), str(ROOT / "tools/capture/pyfa/capture.py"),
                        "--pyfa", str(args.pyfa), "--sde", str(args.sde), *flags, *cases], check=True)
        (ROOT / ".cache").mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(prefix="remote-cap-", dir=ROOT / ".cache") as output:
            capture = subprocess.run([sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                                      "--legacy-root", str(args.legacy_root), "--output", output,
                                      "--workers", "2", *flags, *cases], check=True, capture_output=True,
                                     text=True, encoding="utf-8", env=dict(os.environ, PYTHONIOENCODING="utf-8"))
            print(capture.stdout)
            print(capture.stderr, file=sys.stderr)
            args.legacy_raw = Path(next(line.removeprefix("Raw capture: ") for line in capture.stdout.splitlines()
                                        if line.startswith("Raw capture: ")))
            for family, _, _, _ in FAMILIES:
                for state in ("online", "active"):
                    name = case_id(family, state) + ".json"
                    shutil.copyfile(Path(output) / name, ROOT / "cases/ref/legacy" / name)
    validate(args.legacy_raw)


if __name__ == "__main__":
    main()
