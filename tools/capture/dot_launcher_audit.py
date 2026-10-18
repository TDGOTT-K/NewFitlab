"""#661: reproducible pinned-source audit, not a numerical reference capture or runtime test."""
import argparse
import ast
import hashlib
import json
from pathlib import Path
import zipfile

from pyfa_source_audit import verify

ROOT = Path(__file__).resolve().parents[2]
LEGACY_SHA = "e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16"
SOURCE_EFFECTS = {12217: (5749, 5737), 12218: (5750, 5736), 12219: (20, 37),
                  12220: (293, 51), 12221: (66, 5735)}


def audit(sde, pyfa):
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    assert hashlib.sha256(sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = (table(n) for n in
            ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    assert effects[12174] == {"_key": 12174, "disallowAutoRepeat": False, "effectCategoryID": 2,
        "electronicChance": False, "guid": "effects.MissileDeployment", "isAssistance": False,
        "isOffensive": True, "isWarpSafe": False, "name": "dotMissileLaunching",
        "propulsionChance": False, "published": False, "rangeChance": False}
    bearers = sorted(t for t, d in dogma.items()
                     if any(e["effectID"] == 12174 for e in d.get("dogmaEffects", [])))
    assert bearers == [85088, 85089]
    for tid in bearers:
        assert types[tid]["published"] and types[tid]["groupID"] == 4808
        assert groups[4808]["categoryID"] == 8
        assert dogma[tid]["dogmaEffects"] == [{"effectID": 12174, "isDefault": True}]
        print("Charge description:", tid, types[tid]["description"]["en"])
    launchers = sorted(t for t, d in types.items() if d["groupID"] == 4807)
    assert launchers == [85084, 85085] and groups[4807]["categoryID"] == 7
    for tid in launchers:
        assert types[tid]["published"]
        assert dogma[tid]["dogmaEffects"] == [{"effectID": e, "isDefault": e == 101} for e in (12, 16, 101)]
        print("Launcher description:", tid, types[tid]["description"]["en"])
    source_ids = set(bearers + launchers)
    assert not any(m["resultingType"] in source_ids or source_ids.intersection(m["applicableTypes"])
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    independent = {eid for eid, e in effects.items() if any(
        m.get("skillTypeID") == 86260 or m.get("groupID") in (4807, 4808)
        for m in e.get("modifierInfo", []))}
    assert independent == SOURCE_EFFECTS.keys()
    assert {eid for eid, e in effects.items() if any(m.get("modifiedAttributeID") in (5735, 5736, 5737)
            for m in e.get("modifierInfo", []))} == {12217, 12218, 12221}
    for eid, (source, target) in SOURCE_EFFECTS.items():
        func, domain = ("LocationRequiredSkillModifier", "shipID") if eid == 12220 else (
            "OwnerRequiredSkillModifier", "charID")
        assert effects[eid]["modifierInfo"] == [{"domain": domain, "func": func, "skillTypeID": 86260,
            "modifiedAttributeID": target, "modifyingAttributeID": source, "operation": 6}]
        print("Independent modifier:", eid, effects[eid]["modifierInfo"])
    for eid, target in ((12215, 5749), (12216, 5750)):
        assert effects[eid]["modifierInfo"] == [{"domain": "itemID", "func": "ItemModifier",
            "modifiedAttributeID": target, "modifyingAttributeID": 280, "operation": 0}]
    verify(pyfa)
    classes = {n.name: n for n in ast.parse((pyfa / "eos/effects.py").read_text(encoding="utf-8")).body
               if isinstance(n, ast.ClassDef)}
    assert "Effect12174" not in classes
    assert all(f"Effect{eid}" in classes for eid in SOURCE_EFFECTS)
    assert isinstance(classes["DummyEffect"].body[0], ast.Pass)
    handler = next(n for n in classes["BaseEffect"].body if isinstance(n, ast.FunctionDef))
    assert isinstance(handler.body[0], ast.Pass)
    dispatch = (pyfa / "eos/gamedata.py").read_text(encoding="utf-8")
    assert 'effectDefName = "Effect{}".format(self.ID)' in dispatch
    assert "self.__handler = eos.effects.DummyEffect.handler" in dispatch
    module = (pyfa / "eos/saveddata/module.py").read_text(encoding="utf-8")
    assert "'dotMissileLaunching' in self.charge.effects" in module
    for attr in ("dotDuration", "dotMaxDamagePerTick", "dotMaxHPPercentagePerTick"):
        assert f'self.getModifiedChargeAttr("{attr}", 0)' in module
    receipt = json.loads((ROOT / "cases/ref/legacy/sensor-damp-source/audit.json").read_text(encoding="utf-8"))
    assert receipt["legacyCommit"] == "53ac75391ce1673a2fb591e676a351d10ef51c26"
    source = receipt["legacySources"]["EveFitting.cs"]
    assert source["sha256"] == hashlib.sha256(source["source"].encode()).hexdigest() == LEGACY_SHA
    code = source["source"]
    branch = code.index("item.CategoryId==8&&item.GroupId==4808&&eid==12174")
    assert 'Status(item.Online?"outside_static_projection":"inactive_state",' in code[branch:branch + 250]
    assert "EveBreacherPodLoading.OutputUnavailable);continue;" in code[branch:branch + 250]
    assert "m.Node.GroupId is not(481 or 589 or 4807)" in code
    print("Complete effect:", effects[12174])
    print("All bearers:", bearers, "separate launchers:", launchers, "mutation mappings: none")
    print("Pinned Pyfa empty fallback; Breacher volley/DPS readouts are derived, not source attributes.")
    print("Frozen legacy source SHA256:", LEGACY_SHA, "explicit12174 exclusion; no new capture.")
    print("Decision #661 / 6223875928: ARCHITECTURE12.1(5), medium confidence, fitted-source no-static only.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sde", type=Path,
                        default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    args = parser.parse_args()
    audit(args.sde, args.pyfa)
