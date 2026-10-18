"""#660: native fitted-source6222 controls, not recipient semantics or ne-check cases.

Run with Pyfa's venv Python and --sde/--pyfa/--db. --capture writes supporting evidence;
otherwise repeat unchanged native dispatch and compare without rewriting references.
"""
import argparse
import hashlib
from pathlib import Path

from pyfa_source_audit import PYFA_SHA
from structure_source_audit import NativeStructureAudit, legacy_sources, load_sde
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, read, save

BEARERS = (35949, 47334)
SCRIPT = 47336
PYFA_COMMIT = "075d5c4585b48de6401cb52f74c679c6f994cf19"
OUTPUT = ROOT / "cases/ref/pyfa/structure-scramble/source-controls.json"


def sde_audit(sde):
    lock, (effects, types, groups, dogma, dynamic, definitions) = load_sde(sde,
        ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes", "dogmaAttributes"))
    effect = effects[6222]
    assert effect == {"_key": 6222, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "distribution": 1, "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "guid": "effects.Laser", "isAssistance": False, "isOffensive": True, "isWarpSafe": False,
        "name": "structureWarpScrambleBlockMWDWithNPCEffect", "propulsionChance": False,
        "published": False, "rangeAttributeID": 54, "rangeChance": False, "modifierInfo": [
            {"domain": "targetID", "func": "ItemModifier", "modifiedAttributeID": 104,
             "modifyingAttributeID": 105, "operation": 2},
            {"domain": "targetID", "func": "LocationRequiredSkillModifier", "modifiedAttributeID": 1349,
             "modifyingAttributeID": 1350, "operation": 2, "skillTypeID": 3454},
            {"domain": "targetID", "func": "ItemModifier", "modifiedAttributeID": 1470,
             "modifyingAttributeID": 1470, "operation": 7}]}
    # Complete census: no category, publication or default-effect filter.
    assert sorted(t for t, d in dogma.items() if any(e["effectID"] == 6222
                  for e in d.get("dogmaEffects", []))) == list(BEARERS)
    charge_groups = {a for a, d in definitions.items() if d["name"].startswith("chargeGroup")}
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1442
        assert groups[1442]["categoryID"] == 66
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6222} for e in (13, 16, 6222)]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert all(attrs[a] > 0 for a in (6, 73, 54, 105)) and attrs[1350] == 0 and attrs[1470] == 1
        assert {a: attrs[a] for a in charge_groups.intersection(attrs)} == {604: 1551}
    assert sorted(t for t, r in types.items() if r["groupID"] == 1551) == [SCRIPT]
    assert types[SCRIPT]["published"] and groups[1551]["categoryID"] == 8
    assert dogma[SCRIPT]["dogmaEffects"] == [{"effectID": 7026, "isDefault": False}]
    assert effects[7026]["modifierInfo"] == [
        {"domain": "otherID", "func": "ItemModifier", "modifiedAttributeID": 54,
         "modifyingAttributeID": 1327, "operation": 6},
        {"domain": "otherID", "func": "ItemModifier", "modifiedAttributeID": 1350,
         "modifyingAttributeID": 1350, "operation": 7}]
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    modifiers = {str(k): e for k, e in effects.items()
                 if any(m.get("groupID") == 1442 for m in e.get("modifierInfo", []))}
    assert set(modifiers) == {"6400"}
    modifier_bearers = {k: [t for t, d in dogma.items() if any(e["effectID"] == int(k)
                          for e in d.get("dogmaEffects", []))] for k in modifiers}
    assert modifier_bearers == {"6400": [37798]}
    return {"sdeSha256": lock["sha256"], "effect": effect,
            "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
            "scripts": {str(SCRIPT): {"type": types[SCRIPT], "dogma": dogma[SCRIPT]}},
            "scriptEffects": {"7026": effects[7026]}, "independentGroupModifiers": modifiers,
            "modifierBearers": modifier_bearers, "mutationMappings": []}


def legacy_boundary(legacy_root):
    hashes = legacy_sources(legacy_root, "EveWarpDisruption.cs", b'effect is 39 or 5934',
                            "6222|structureWarpScrambleBlockMWDWithNPCEffect")
    return {"commit": COMMIT, "sourceSha256": hashes,
        "boundary": "Category65 hull / category66 module rejected; no6222 implementation. "
                    "Source inspection only, not successful legacy no-op controls or dual-reference agreement."}


def pyfa_controls(args):
    audit = NativeStructureAudit(args, 6222, "structureWarpScrambleBlockMWDWithNPCEffect",
                                 "Structure scramble source", ("all0", "all5"))
    assert audit.effect.runTime == "early" and audit.effect.type == ("projected", "active")
    controls = []
    for tid in BEARERS:
        for script in (None, SCRIPT):
            for skills in ("all0", "all5"):
                pair = []
                for state in ("online", "active"):
                    fit, module, calls = audit.control(tid, script, state, skills)
                    attributes, hull = audit.attributes(module), audit.attributes(fit.ship)
                    assert (module.charge.ID if module.charge else None) == script
                    controls.append({"hullTypeId": 35833, "typeId": tid, "scriptTypeId": script,
                                     "state": state, "skills": skills, "handlerContexts": list(calls),
                                     "sourceAttributes": attributes, "hullAttributes": hull})
                    pair.append((attributes, hull))
                assert pair[0] == pair[1], f"{tid}/{script}/{skills}: source or own-hull changed on activation"
    print("Both modules, bare/scripted, all0/all5: eight legal pairs / eight owned-context6222 calls")
    return controls


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    result = {"generator": {"tool": "structure_scramble.py", "version": "v2.68.0", "commit": PYFA_COMMIT,
                            "archiveSha256": PYFA_SHA, "data": "3503375"},
              "scope": "Supporting native fitted-source controls only; no recipient or ne-check coverage",
              "audit": sde_audit(args.sde), "legacy": legacy_boundary(args.legacy_root),
              "controls": pyfa_controls(args),
              "pyfaSourceSha256": {p: hashlib.sha256((args.pyfa / p).read_bytes()).hexdigest() for p in
                                   ("eos/effects.py", "eos/saveddata/fit.py", "eos/saveddata/module.py",
                                    "eos/saveddata/citadel.py", "service/port/eft.py")}}
    if args.capture:
        save(OUTPUT, result)
    else:
        assert read(OUTPUT) == result, "Native6222 source controls differ from retained evidence"
    print("Complete6222 audit and source controls verified:", OUTPUT)


if __name__ == "__main__":
    main()
