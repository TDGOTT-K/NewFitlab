"""#165 pinned effect1086 inventory and actual unsupported POS reference routes.

Run with the pinned Pyfa venv Python; pass --pyfa, --legacy-root and --data as needed.
No reference fits/values are generated. Rejections establish a capture limitation, not final attributes.
The whole-effect no-static boundary follows decision6071974091 and ARCHITECTURE12.1 step5.
"""
import argparse
import ast
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[2]
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
PYFA_SHA = "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
FAMILIES = {
    426: (16631, 16688, 16689, 17770, 17771, 17772, 27554, 27556, 27557, 27559,
          27644, 27646, 27647, 27649, 27650, 27652, 27653, 27655),
    449: (16690, 16691, 16692, 17402, 17403, 17404, 27542, 27544, 27545, 27547,
          27613, 27615, 27616, 27618, 27619, 27621, 27622, 27624),
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def sde_audit(path):
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    require(hashlib.sha256(path.read_bytes()).hexdigest() == lock["sha256"], "Pinned SDE identity")
    with zipfile.ZipFile(path) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma = (table(n) for n in ("dogmaEffects", "types", "groups", "typeDogma"))
    effect = effects[1086]
    require(not effect.get("modifierInfo") and not any("expression" in k.lower() for k in effect),
            "Unexpected effect1086 modifiers/expressions")
    require((effect["name"], effect["effectCategoryID"], effect["isOffensive"], effect["isAssistance"])
            == ("projectileFiredForEntities", 2, True, False), "Effect identity")
    require({k: v for k, v in effect.items() if k.endswith("AttributeID")} == {
        "dischargeAttributeID": 6, "durationAttributeID": 51, "rangeAttributeID": 54,
        "falloffAttributeID": 158, "trackingSpeedAttributeID": 160}, "Complete parameter bindings")
    # Scan all rows, without the published/category filters used by the S1 inventory.
    bearers = sorted(t for t, d in dogma.items() if any(e["effectID"] == 1086 for e in d.get("dogmaEffects", [])))
    require(bearers == sorted(t for family in FAMILIES.values() for t in family), "Complete 36-bearer set")
    for group, family in FAMILIES.items():
        for tid in family:
            row, d = types[tid], dogma[tid]
            require(row["published"] and row["groupID"] == group and groups[group]["categoryID"] == 23,
                    f"{tid}: published starbase family")
            require(d["dogmaEffects"] == [{"effectID": e, "isDefault": e == 1086}
                                         for e in (901, 1022, 1023, 1086)], f"{tid}: lifecycle signature")
            values = {a["attributeID"]: a["value"] for a in d["dogmaAttributes"]}
            require(values[182] == 11584 and all(a in values for a in (51, 54, 158, 160, 64))
                    and 6 not in values, f"{tid}: declared source parameters/Anchoring")
    print("Complete effect record:", json.dumps(effect, sort_keys=True))
    for group, family in FAMILIES.items():
        print("Published starbase family:", group, family)
    for eid, tower, group, source, target in ((1133, 16214, 426, 752, 54), (1134, 16214, 426, 753, 158),
                                            (1137, 16214, 426, 754, 51), (1152, 12236, 449, 766, 64)):
        require(any(e["effectID"] == eid for e in dogma[tower]["dogmaEffects"]), "Separate tower bearer")
        require(any(m.get("groupID") == group and m.get("modifyingAttributeID") == source
                    and m.get("modifiedAttributeID") == target for m in effects[eid]["modifierInfo"]),
                "Separate tower modifier")
        print("Independent tower effect:", eid, effects[eid]["modifierInfo"])
    for eid in (596, 804):
        require(effects[eid].get("modifierInfo"), "Separate ammunition modifier")
        print("Independent ammunition effect:", eid, effects[eid]["modifierInfo"])
    return bearers


def pyfa_audit(args, bearers):
    archive_path = args.pyfa.parent / "pyfa-v2.68.0.zip"
    require(hashlib.sha256(archive_path.read_bytes()).hexdigest() == PYFA_SHA, "Pinned Pyfa archive")
    with zipfile.ZipFile(archive_path) as archive:
        for entry in archive.infolist():
            if not entry.is_dir():
                relative = entry.filename.removeprefix("Pyfa-2.68.0/")
                require((args.pyfa / relative).read_bytes() == archive.read(entry), f"Modified Pyfa: {relative}")
    source = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    require(not any(isinstance(n, ast.ClassDef) and n.name == "Effect1086" for n in ast.parse(source).body),
            "Pyfa now implements Effect1086; reopen the static boundary")
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    import capture
    capture.DB = args.pyfa.parent / "pyfa-venv/eve.db"
    capture.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.effects import DummyEffect
    from eos.saveddata.module import Module
    from eos.saveddata.ship import Ship
    for tid in bearers:
        item = eos.db.getItem(tid)
        require(item.effects["projectileFiredForEntities"].handler is DummyEffect.handler,
                f"{tid}: actual Pyfa dispatch is not dummy")
        try:
            Module(item)
        except ValueError as error:
            require(str(error) == "Passed item is not a Module", "Unexpected Pyfa admission failure")
        else:
            raise ValueError(f"{tid}: Pyfa now admits POS batteries; reopen capture scope")
    for tid in (16214, 12236, 16631, 16690):
        try:
            Ship(eos.db.getItem(tid))
        except ValueError as error:
            print("Actual Pyfa Ship rejection:", tid, str(error))
        else:
            raise ValueError(f"{tid}: Pyfa now admits starbase hulls")
    print("Verified unchanged Pyfa: all 36 actual dummy dispatches and Module rejections")


def legacy_audit(args):
    spec = importlib.util.spec_from_file_location("legacy_capture", ROOT / "tools/capture/legacy/capture.py")
    legacy = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(legacy)
    fitting = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                      f"{COMMIT}:src/NEngine.Core/Dogma/EveFitting.cs"]).decode("utf-8")
    require('ship.CategoryId != 6' in fitting and 'module.CategoryId != 7' in fitting, "Legacy POS admission")
    matches = subprocess.run(["git", "-C", str(args.legacy_root), "grep", "-n", "-i", "-E",
                              "projectileFiredForEntities|Recognized.*1086|Effect1086", COMMIT, "--",
                              "src/NEngine.Core", "src/NEngine.Cli"], capture_output=True)
    require(matches.returncode == 1, "Frozen legacy effect1086 handler search changed")
    artifacts = ROOT / "artifacts"
    artifacts.mkdir(exist_ok=True)
    work = Path(tempfile.mkdtemp(prefix="projectile-entities-", dir=artifacts))
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    args.cli, args.commit = None, COMMIT
    cli, commit = legacy.build(args, dotnet, env, work)
    require(commit == COMMIT, "Frozen legacy commit")
    manifest = legacy.read(args.data / "manifest.json")
    lock = legacy.read(ROOT / "data/source-lock.json")
    require(manifest["source"]["buildNumber"] == lock["buildNumber"]
            and manifest["source"]["sha256"] == lock["sha256"], "Legacy pinned SDE index")
    # This is a rejected route probe, never a legal fitted control or a generated reference.
    probe = {"id": "effect1086-pos-route-probe", "buildNumber": 3503375, "shipTypeId": 16214,
             "omittedSkills": "untrained", "items": [{"id": "battery", "typeId": 16631,
                                                    "slotIndex": 0, "online": True}]}
    path = work / "route-probe.json"
    legacy.save(path, probe)
    result = subprocess.run([str(dotnet), str(cli), "sde-fit", "--data", str(args.data), "--fit", str(path)],
                            cwd=ROOT, env=env, capture_output=True)
    output = (result.stdout + result.stderr).decode("utf-8-sig")
    require("EVE_SHIP_CATEGORY" in output and "A ship hull is required." in output, "Actual legacy POS rejection")
    print("Actual unchanged frozen legacy rejection:", output.strip())
    print("No POS captures/final values claimed; separate tower and ammunition effects remain independent.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--legacy-root", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--data", type=Path)
    args = parser.parse_args()
    args.data = args.data or args.legacy_root / "artifacts/sde-mutation-index-002"
    bearers = sde_audit(args.sde)
    pyfa_audit(args, bearers)
    legacy_audit(args)


if __name__ == "__main__":
    main()
