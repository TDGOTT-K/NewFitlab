"""#149 complete pinned 1022/1023 audit and actual unsupported Starbase reference routes.

Run with the pinned Pyfa venv Python, supplying --sde and --pyfa as needed.
Auto-decision #150/6071719407 (current ARCHITECTURE12.1 step5) establishes no-static, medium confidence.
No reference values are generated: admission failures do not measure attribute transitions.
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
EFFECTS = {1022: ("anchorDropForStructures", "effects.AnchorDrop"),
           1023: ("anchorLiftForStructures", "effects.AnchorLift")}
GROUP_COUNTS = {311: 2, 363: 2, 365: 44, 397: 16, 404: 13, 413: 4, 414: 3, 416: 1,
                417: 11, 418: 1, 426: 18, 430: 31, 438: 8, 439: 12, 440: 3, 441: 3,
                443: 6, 444: 4, 449: 18, 471: 2, 473: 1, 480: 2, 707: 2, 709: 1,
                837: 5, 838: 1, 839: 1, 840: 1, 877: 1, 1212: 1, 1282: 1}
UNPUBLISHED = [4359, 4361, 16217, 16222, 16223, 16286, 16695, 16867, 17172, 17173,
               17764, 17899, 18586, 20176, 24652, 27676, 28191, 28314, 28315, 28316,
               28317, 28318, 28319, 28884]


def require(condition, message):
    if not condition:
        raise ValueError(message)


def sde_audit(path):
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    require(hashlib.sha256(path.read_bytes()).hexdigest() == lock["sha256"], "Pinned complete SDE identity")
    with zipfile.ZipFile(path) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma = (table(n) for n in ("dogmaEffects", "types", "groups", "typeDogma"))
    inventory = json.loads((ROOT / "data/effects-coverage.json").read_text(encoding="utf-8"))
    previous = None
    for eid, (name, guid) in EFFECTS.items():
        effect = effects[eid]
        require((effect["name"], effect["effectCategoryID"], effect["guid"]) == (name, 1, guid), "Effect identity")
        require(not effect.get("modifierInfo") and not any(
            "attribute" in k.lower() or "expression" in k.lower() for k in effect), "Static metadata changed")
        # Scan every typeDogma row, without published/category/default inventory filters.
        bearers = sorted(t for t, d in dogma.items() if any(
            e["effectID"] == eid for e in d.get("dogmaEffects", [])))
        require(len(bearers) == 219, "Complete 219-bearer set")
        require(previous is None or previous == bearers, "Drop and lift must retain identical bearer sets")
        previous = bearers
        require(Counter(types[t]["groupID"] for t in bearers) == GROUP_COUNTS, "Complete bearer families")
        published = [t for t in bearers if types[t]["published"]]
        require(len(published) == 195, "Published 195-bearer set")
        require(sorted(set(bearers) - set(published)) == UNPUBLISHED, "Complete unpublished bearer set")
        for tid in bearers:
            require(groups[types[tid]["groupID"]]["categoryID"] == 23, "Starbase-only bearer set")
            require([e for e in dogma[tid]["dogmaEffects"] if e["effectID"] == eid]
                    == [{"effectID": eid, "isDefault": False}], f"{tid}: non-default anchoring action")
        entry, = (e for e in inventory["effects"] if e["effectId"] == eid)
        require(entry["typeIds"] == published, "Inventory retains every published bearer")
        print("Complete effect record:", json.dumps(effect, sort_keys=True))
        print(eid, "published bearers:", published)
        print(eid, "unpublished bearers:", UNPUBLISHED)
    print("All category23 families:", json.dumps(GROUP_COUNTS, sort_keys=True))
    return published


def pyfa_audit(args, bearers):
    sys.path.insert(0, str(ROOT / "tools/capture"))
    import pyfa_source_audit
    pyfa_source_audit.verify(args.pyfa)
    for path in args.pyfa.rglob("*.py"):
        source = path.read_text(encoding="utf-8-sig")
        require(not any(token in source for token in ("Effect1022", "Effect1023", "AnchorDrop", "AnchorLift",
                                                       "anchorDropForStructures", "anchorLiftForStructures")),
                f"Pyfa now implements anchoring: {path}")
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    import capture
    capture.DB = args.pyfa.parent / "pyfa-venv/eve.db"
    capture.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.effects import DummyEffect
    from eos.saveddata.citadel import Citadel
    from eos.saveddata.module import Module
    from eos.saveddata.ship import Ship
    for tid in bearers:
        item = eos.db.getItem(tid)
        require(item is not None and item.category.name == "Starbase", f"{tid}: actual Starbase database item")
        for name, _ in EFFECTS.values():
            require(item.effects[name].handler is DummyEffect.handler, f"{tid}: actual dummy dispatch")
        for constructor, message in ((Ship, "not under Ship category"), (Module, "Passed item is not a Module"),
                                     (Citadel, "not under Structure category")):
            try:
                constructor(item)
            except ValueError as error:
                require(message in str(error), f"{tid}: unchanged reference rejection")
            else:
                raise ValueError(f"{tid}: Pyfa now admits Starbase controls")
    for eft, message in (("[Amarr Control Tower, anchoring probe]", "not under Ship category"),
                         ("[Rifter, anchoring probe]\nSmall Artillery Battery", "Unsupported EFT item category")):
        try:
            capture.parse_fit({"eft": eft, "skills": "all5"})
        except ValueError as error:
            require(message in str(error), "Actual capture parser rejection changed")
            print("Actual Pyfa capture rejection:", str(error))
        else:
            raise ValueError("Pyfa capture now admits Starbases")
    print("Pyfa: 195 published actual dummy dispatches for each action; Ship/Module/Citadel reject all bearers")


def legacy_audit(args):
    def source(path):
        return subprocess.check_output(["git", "-C", str(args.legacy_root), "show", f"{COMMIT}:{path}"]
                                       ).decode("utf-8")
    fitting, eft = (source("src/NEngine.Core/Dogma/" + name) for name in ("EveFitting.cs", "EveEft.cs"))
    require('ship.CategoryId != 6' in fitting and 'module.CategoryId != 7' in fitting, "Native admission")
    require('Category(ship)==6' in eft and 'category==7' in eft, "Legacy EFT admission")
    matches = subprocess.run(["git", "-C", str(args.legacy_root), "grep", "-n", "-i", "-E",
                              "anchorDropForStructures|anchorLiftForStructures|AnchorDrop|AnchorLift|Effect102[23]",
                              COMMIT, "--", "src"], capture_output=True)
    require(matches.returncode == 1, "Frozen legacy anchoring implementation search changed")
    spec = importlib.util.spec_from_file_location("legacy_capture", ROOT / "tools/capture/legacy/capture.py")
    legacy = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(legacy)
    artifacts = ROOT / "artifacts"
    artifacts.mkdir(exist_ok=True)
    work = Path(tempfile.mkdtemp(prefix="starbase-anchoring-", dir=artifacts))
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_NOLOGO="1", DOTNET_CLI_TELEMETRY_OPTOUT="1")
    args.cli, args.commit = None, COMMIT
    cli, commit = legacy.build(args, dotnet, env, work)
    require(commit == COMMIT, "Frozen legacy commit")
    manifest, lock = legacy.read(args.data / "manifest.json"), legacy.read(ROOT / "data/source-lock.json")
    require((manifest["source"]["buildNumber"], manifest["source"]["sha256"])
            == (lock["buildNumber"], lock["sha256"]), "Pinned legacy SDE index")
    for hull, code in ((12235, "EVE_SHIP_CATEGORY"), (587, "EVE_MODULE_CATEGORY")):
        probe = {"id": "anchoring-route-probe", "buildNumber": 3503375, "shipTypeId": hull,
                 "omittedSkills": "untrained", "items": [{"id": "battery", "typeId": 16631,
                                                        "slotIndex": 0, "online": True}]}
        path = work / f"native-{hull}.json"
        legacy.save(path, probe)
        result = subprocess.run([str(dotnet), str(cli), "sde-fit", "--data", str(args.data), "--fit", str(path)],
                                cwd=ROOT, env=env, capture_output=True)
        output = (result.stdout + result.stderr).decode("utf-8-sig")
        require(code in output, "Actual native Starbase rejection changed")
        print("Actual frozen native rejection:", output.strip())
    for index, (eft, code) in enumerate((("[Amarr Control Tower, anchoring probe]", "EFT_HEADER"),
                                       ("[Rifter, anchoring probe]\nSmall Artillery Battery", "EFT_TYPE"))):
        path = work / f"eft-{index}.txt"
        path.write_text(eft, encoding="utf-8")
        result = subprocess.run([str(dotnet), str(cli), "sde-eft-import", "--data", str(args.data),
                                 "--id", "anchoring-route-probe", "--text", str(path)], cwd=ROOT, env=env,
                                capture_output=True)
        output = (result.stdout + result.stderr).decode("utf-8-sig")
        require(code in output, "Actual frozen EFT Starbase rejection changed")
        print("Actual frozen EFT rejection:", output.strip())
    print("No fitted values certified; runtime anchoring is unimplemented; online/tower effects remain separate.")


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
