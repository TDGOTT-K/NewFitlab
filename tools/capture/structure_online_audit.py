"""#152 effect901 complete pinned bearer/source audit; no reference values are generated.

Run with the pinned Pyfa venv Python, supplying --sde and --pyfa as needed.
Decision6071720495/current ARCHITECTURE12.1 step5 establishes no-static at medium confidence.
Rejected Starbase routes demonstrate unsupported captures, not measured attribute transitions.
"""
import argparse
from collections import Counter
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
GROUP_COUNTS = {311: 2, 363: 2, 365: 44, 397: 16, 413: 4, 414: 3, 417: 11, 418: 1,
                426: 18, 430: 31, 439: 12, 440: 3, 441: 3, 443: 6, 444: 4, 449: 18,
                471: 2, 473: 1, 480: 2, 709: 1, 837: 5, 840: 1, 877: 1, 1212: 1}
UNPUBLISHED = [4361, 16217, 16222, 16223, 16286, 16695, 16867, 17172, 17173, 17899,
               18586, 24652, 27676, 28191]


def require(condition, message):
    if not condition:
        raise ValueError(message)


def sde_audit(path):
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    require(hashlib.sha256(path.read_bytes()).hexdigest() == lock["sha256"], "Pinned complete SDE identity")
    with zipfile.ZipFile(path) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, categories, dogma = (table(n) for n in
            ("dogmaEffects", "types", "groups", "categories", "typeDogma"))
    effect = effects[901]
    require((effect["name"], effect["effectCategoryID"], effect["guid"])
            == ("onlineForStructures", 1, "effects.StructureOnline"), "Effect901 identity")
    require(not effect.get("modifierInfo") and not any(
        "attribute" in k.lower() or "expression" in k.lower() for k in effect), "901 static metadata changed")
    # Unfiltered scan: include unpublished types and every category, not just the S1 inventory scope.
    bearers = sorted(t for t, d in dogma.items() if any(e["effectID"] == 901 for e in d.get("dogmaEffects", [])))
    require(len(bearers) == 192, "Complete 192-bearer set")
    require(Counter(types[t]["groupID"] for t in bearers) == GROUP_COUNTS, "Complete bearer families")
    published = [t for t in bearers if types[t]["published"]]
    require(len(published) == 178, "Published 178-bearer set")
    require(sorted(set(bearers) - set(published)) == UNPUBLISHED, "Complete unpublished bearer set")
    for tid in bearers:
        category = groups[types[tid]["groupID"]]["categoryID"]
        require(category == 23 and categories[category]["name"]["en"] == "Starbase", "Starbase-only bearers")
        require([e for e in dogma[tid]["dogmaEffects"] if e["effectID"] == 901]
                == [{"effectID": 901, "isDefault": False}], f"{tid}: non-default online action")
    inventory = json.loads((ROOT / "data/effects-coverage.json").read_text(encoding="utf-8"))
    entry, = (e for e in inventory["effects"] if e["effectId"] == 901)
    require(entry["typeIds"] == published, "Inventory must preserve every published bearer")
    print("Complete effect901 record:", json.dumps(effect, sort_keys=True))
    print("All published bearers:", published)
    print("All unpublished bearers:", sorted(set(bearers) - set(published)))
    print("All category23 families:", json.dumps(GROUP_COUNTS, sort_keys=True))
    return bearers


def pyfa_audit(args, bearers):
    archive_path = args.pyfa.parent / "pyfa-v2.68.0.zip"
    require(hashlib.sha256(archive_path.read_bytes()).hexdigest() == PYFA_SHA, "Pinned Pyfa source archive")
    with zipfile.ZipFile(archive_path) as archive:
        expected = set()
        for entry in archive.infolist():
            if entry.is_dir():
                continue
            relative = entry.filename.removeprefix("Pyfa-2.68.0/")
            expected.add(relative)
            require((args.pyfa / relative).read_bytes() == archive.read(entry), f"Modified Pyfa: {relative}")
    actual = {p.relative_to(args.pyfa).as_posix() for p in args.pyfa.rglob("*") if p.is_file()
              and "__pycache__" not in p.parts}
    require(actual == expected, "Unexpected additional Pyfa source files")
    for path in args.pyfa.rglob("*.py"):
        text = path.read_text(encoding="utf-8-sig")
        require(not any(name in text for name in ("Effect901", "StructureOnline", "onlineForStructures")),
                f"Pyfa now implements 901: {path}")
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    import capture
    capture.DB = args.pyfa.parent / "pyfa-venv/eve.db"
    capture.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.effects import DummyEffect
    from eos.saveddata.module import Module
    from eos.saveddata.ship import Ship
    missing = []
    for tid in bearers:
        item = eos.db.getItem(tid)
        if item is None:
            missing.append(tid)
            continue
        require(item.category.name == "Starbase", f"{tid}: unchanged database category")
        require(item.effects["onlineForStructures"].handler is DummyEffect.handler,
                f"{tid}: actual Pyfa dispatch changed")
        for constructor, message in ((Ship, "not under Ship category"), (Module, "Passed item is not a Module")):
            try:
                constructor(item)
            except ValueError as error:
                require(message in str(error), f"{tid}: unexpected admission rejection")
            else:
                raise ValueError(f"{tid}: Pyfa now admits Starbase controls")
    require(missing == UNPUBLISHED, "Only unpublished bearers may be absent from the pinned Pyfa DB")
    print("Pyfa unsupported unpublished database entries:", missing)
    for eft, message in (("[Amarr Control Tower, 901 probe]", "not under Ship category"),
                         ("[Rifter, 901 probe]\nSmall Artillery Battery", "Unsupported EFT item category")):
        try:
            capture.parse_fit({"eft": eft, "skills": "all5"})
        except ValueError as error:
            require(message in str(error), "Capture parser admission changed")
            print("Actual unchanged Pyfa capture rejection:", str(error))
        else:
            raise ValueError("Capture parser now admits Starbases")
    print("Unchanged pinned Pyfa: all 178 published actual dummy dispatches and Ship/Module rejections")


def legacy_audit(args):
    def source(path):
        return subprocess.check_output(["git", "-C", str(args.legacy_root), "show", f"{COMMIT}:{path}"]
                                       ).decode("utf-8")
    fitting = source("src/NEngine.Core/Dogma/EveFitting.cs")
    eft = source("src/NEngine.Core/Dogma/EveEft.cs")
    require('ship.CategoryId != 6' in fitting and 'module.CategoryId != 7' in fitting, "Native admission")
    require('Category(ship)==6' in eft and 'category==7' in eft, "Unchanged legacy EFT admission")
    matches = subprocess.run(["git", "-C", str(args.legacy_root), "grep", "-n", "-i", "-E",
                              "onlineForStructures|StructureOnline|Effect901|Recognized.*901", COMMIT, "--", "src"],
                             capture_output=True)
    require(matches.returncode == 1, "Frozen legacy 901 implementation search changed")
    spec = importlib.util.spec_from_file_location("legacy_capture", ROOT / "tools/capture/legacy/capture.py")
    legacy = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(legacy)
    artifacts = ROOT / "artifacts"
    artifacts.mkdir(exist_ok=True)
    work = Path(tempfile.mkdtemp(prefix="structure-online-", dir=artifacts))
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    args.cli, args.commit = None, COMMIT
    cli, commit = legacy.build(args, dotnet, env, work)
    require(commit == COMMIT, "Frozen legacy commit")
    lock, manifest = legacy.read(ROOT / "data/source-lock.json"), legacy.read(args.data / "manifest.json")
    require(manifest["source"]["buildNumber"] == lock["buildNumber"]
            and manifest["source"]["sha256"] == lock["sha256"], "Legacy pinned SDE index")
    for hull, code in ((12235, "EVE_SHIP_CATEGORY"), (587, "EVE_MODULE_CATEGORY")):
        probe = {"id": "effect901-route-probe", "buildNumber": 3503375, "shipTypeId": hull,
                 "omittedSkills": "untrained", "items": [{"id": "battery", "typeId": 16631,
                                                        "slotIndex": 0, "online": True}]}
        path = work / f"native-{hull}.json"
        legacy.save(path, probe)
        result = subprocess.run([str(dotnet), str(cli), "sde-fit", "--data", str(args.data), "--fit", str(path)],
                                cwd=ROOT, env=env, capture_output=True)
        output = (result.stdout + result.stderr).decode("utf-8-sig")
        require(code in output, "Actual frozen native Starbase rejection changed")
        print("Actual frozen native rejection:", output.strip())
    for index, (eft, code) in enumerate((("[Amarr Control Tower, 901 probe]", "EFT_HEADER"),
                                       ("[Rifter, 901 probe]\nSmall Artillery Battery", "EFT_TYPE"))):
        path = work / f"eft-{index}.txt"
        path.write_text(eft, encoding="utf-8")
        result = subprocess.run([str(dotnet), str(cli), "sde-eft-import", "--data", str(args.data),
                                 "--id", "effect901-route-probe", "--text", str(path)], cwd=ROOT, env=env,
                                capture_output=True)
        output = (result.stdout + result.stderr).decode("utf-8-sig")
        require(code in output, "Actual frozen EFT Starbase rejection changed")
        print("Actual frozen EFT rejection:", output.strip())
    print("No static values/captures certified; CPU/PG, fuel, reinforcement and online state remain runtime.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--legacy-root", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--data", type=Path)
    args = parser.parse_args()
    args.data = args.data or args.legacy_root / "artifacts/sde-mutation-index-002"
    pyfa_audit(args, sde_audit(args.sde))
    legacy_audit(args)


if __name__ == "__main__":
    main()
