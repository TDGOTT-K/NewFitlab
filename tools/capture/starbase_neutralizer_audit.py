"""#565: reproduce the pinned 6696 census and unsupported native reference routes.

Run with the pinned Pyfa venv Python and --sde/--pyfa/--legacy-root paths.
This audit generates no reference answers; admission rejection is not a numerical no-op.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import zipfile

from pyfa_source_audit import verify

ROOT = Path(__file__).resolve().parents[2]
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
BEARERS = [27672, 27855, 27856, 27857, 27858]
NAME = "starbaseEnergyNeutralizerFalloff"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def sde_audit(path):
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    require(hashlib.sha256(path.read_bytes()).hexdigest() == lock["sha256"], "Pinned SDE identity")
    with zipfile.ZipFile(path) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = map(table, (
            "dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    effect = effects[6696]
    require((effect["name"], effect["effectCategoryID"], effect["guid"], effect["distribution"])
            == (NAME, 2, "effects.EnergyDestabilization", 2), "Effect identity")
    require(effect["isOffensive"] and not effect["isAssistance"], "Offensive Target signature")
    require(not effect.get("modifierInfo") and not any("expression" in k.lower() for k in effect),
            "No static modifiers or expressions")
    require({k: v for k, v in effect.items() if k.endswith("AttributeID")} == {
        "durationAttributeID": 73, "rangeAttributeID": 98, "resistanceAttributeID": 2045},
        "Bindings: no discharge or falloff attribute")
    bearers = sorted(t for t, d in dogma.items() if any(
        e["effectID"] == 6696 for e in d.get("dogmaEffects", [])))
    require(bearers == BEARERS, "Complete unfiltered bearer set")
    print("SDE", lock["buildNumber"], lock["sha256"], effect)
    for tid, amount in zip(BEARERS, (1000, 1100, 1200, 1100, 1200)):
        row, data = types[tid], dogma[tid]
        require(row["published"] and row["groupID"] == 837
                and groups[row["groupID"]]["categoryID"] == 23, "Published Starbase battery")
        require(data["dogmaEffects"] == [{"effectID": e, "isDefault": e == 6696}
                                         for e in (901, 1022, 1023, 6696)], "Default and sibling effects")
        attrs = {a["attributeID"]: a["value"] for a in data["dogmaAttributes"]}
        require({a: attrs[a] for a in (73, 97, 98, 2451, 2452)}
                == {73: 10000, 97: amount, 98: 250000, 2451: 0, 2452: 0}, "Declared source parameters")
        require(all(a not in attrs for a in (6, 54, 2044)), "No inferred cost/module range/falloff")
        print(tid, row["name"]["en"], row["description"]["en"], "amount97", amount)
    mappings = [k for k, r in dynamic.items() if any(m["resultingType"] in BEARERS
                or set(m["applicableTypes"]).intersection(BEARERS) for m in r["inputOutputMapping"])]
    require(not mappings, "No official input/result mutation mapping")
    inventory = json.loads((ROOT / "data/effects-coverage.json").read_text(encoding="utf-8"))
    entry, = (e for e in inventory["effects"] if e["effectId"] == 6696)
    require(entry["typeIds"] == BEARERS, "Inventory retains every bearer")


def pyfa_audit(args):
    verify(args.pyfa)
    for path in args.pyfa.rglob("*.py"):
        source = path.read_text(encoding="utf-8-sig")
        require("Effect6696" not in source and NAME not in source, f"New Pyfa implementation: {path}")
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    import capture
    capture.DB = args.pyfa.parent / "pyfa-venv/eve.db"
    capture.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.effects import DummyEffect
    from eos.saveddata.citadel import Citadel
    from eos.saveddata.module import Module
    from eos.saveddata.ship import Ship
    for tid in BEARERS:
        item = eos.db.getItem(tid)
        require(item.category.name == "Starbase", "Actual pinned database category")
        effect = item.effects[NAME]
        require(effect.handler is DummyEffect.handler and effect.type is None, "Actual fallback dispatch")
        for constructor, expected in ((Ship, "not under Ship category"),
                                      (Module, "Passed item is not a Module"),
                                      (Citadel, "not under Structure category")):
            try:
                constructor(item)
            except ValueError as error:
                require(expected in str(error), "Native reference rejection changed")
                print("Pyfa", tid, constructor.__name__, str(error))
            else:
                raise ValueError(f"Pyfa now admits Starbase {tid}")


def legacy_audit(root):
    matches = subprocess.run(["git", "-C", str(root), "grep", "-n", "-i", "-E",
                              "6696|starbaseEnergyNeutralizer", COMMIT, "--", "src"], capture_output=True)
    require(matches.returncode == 1, "Frozen legacy implementation search changed")
    for name in ("EveFitting.cs", "EveEft.cs", "EveEnergy.cs"):
        source = subprocess.check_output(["git", "-C", str(root), "show",
                                          f"{COMMIT}:src/NEngine.Core/Dogma/{name}"])
        text = source.decode("utf-8")
        if name == "EveFitting.cs":
            require('ship.CategoryId != 6' in text and 'module.CategoryId != 7' in text,
                    "Native category rejection")
        elif name == "EveEft.cs":
            require('Category(ship)==6' in text and 'category==7' in text, "EFT category rejection")
        else:
            require('Recognized(int id)=>id is 6184 or 6187 or 6197' in text, "Energy source boundary")
        print("Legacy", COMMIT, name, "sha256", hashlib.sha256(source).hexdigest())
    print("Legacy source-inspected rejection only; neither reference provides a fitted numerical control.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, required=True)
    args = parser.parse_args()
    sde_audit(args.sde)
    pyfa_audit(args)
    legacy_audit(args.legacy_root)


if __name__ == "__main__":
    main()
