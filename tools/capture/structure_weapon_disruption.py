"""#659: bounded native fitted-source audit for6686, not recipient or ne-check coverage.

Use pinned local --sde/--pyfa/--db/--legacy-root inputs. --capture writes supporting
evidence; otherwise repeat real dispatch and compare without rewriting references.
No rig/security controls:6672 belongs to#596, and6684 belongs to#595.
"""
import argparse
import ast
import hashlib
from pathlib import Path

from pyfa_source_audit import PYFA_SHA, verify
from structure_source_audit import NativeStructureAudit, legacy_sources, load_sde
from warp_disrupt_actions import COMMIT, ROOT, read, save

EFFECT = 6686
NAME = "structureModuleEffectWeaponDisruption"
BEARERS = (35945, 47364)
PYFA_COMMIT = "075d5c4585b48de6401cb52f74c679c6f994cf19"
OUTPUT = ROOT / "cases/ref/pyfa/structure-weapon-disruption/source-controls.json"


def sde_audit(sde):
    lock, (effects, types, groups, dogma, dynamic, definitions) = load_sde(sde,
        ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes", "dogmaAttributes"))
    effect = effects[EFFECT]
    assert effect == {"_key": EFFECT, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "falloffAttributeID": 2044, "guid": "effects.Laser", "isAssistance": False,
        "isOffensive": True, "isWarpSafe": False, "name": NAME, "propulsionChance": False,
        "published": False, "rangeAttributeID": 54, "rangeChance": False, "resistanceAttributeID": 2113}
    # Census first, without publication, category or default-effect filtering.
    assert sorted(t for t, d in dogma.items() if any(e["effectID"] == EFFECT
                  for e in d.get("dogmaEffects", []))) == list(BEARERS)
    charge_attributes = {a for a, d in definitions.items() if d["name"].startswith("chargeGroup")}
    skill_attributes = {a for a, d in definitions.items() if d["name"].startswith("requiredSkill")
                        and not d["name"].endswith("Level")}
    source_groups, source_skills, charge_groups = set(), set(), set()
    for tid in BEARERS:
        assert types[tid]["published"] and groups[types[tid]["groupID"]]["categoryID"] == 66
        assert types[tid]["groupID"] == 1719
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == EFFECT} for e in (13, 16, EFFECT)]
        source_groups.add(types[tid]["groupID"])
        attributes = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        source_skills.update(int(v) for a, v in attributes.items() if a in skill_attributes and v > 0)
        charge_groups.update(int(v) for a, v in attributes.items() if a in charge_attributes and v > 0)
    scripts = sorted(t for t, r in types.items() if r["groupID"] in charge_groups)
    independent = {e for t in BEARERS for e in (r["effectID"] for r in dogma[t]["dogmaEffects"])
                   if e != EFFECT}
    independent.update(e for t in scripts for e in (r["effectID"] for r in dogma[t]["dogmaEffects"]))
    independent.update(e for e, row in effects.items() if any(
        m.get("groupID") in source_groups or m.get("skillTypeID") in source_skills
        for m in row.get("modifierInfo", [])))
    assert not scripts and not charge_groups and not source_skills
    assert independent == {13, 16, 6406, 6407}
    mappings = {str(t): row for t, row in dynamic.items() if any(
        set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
        for m in row["inputOutputMapping"])}
    # A bound mutation needs its own real API control, never an unbound base-type replay.
    assert not mappings, "Review official mutation bindings before choosing native controls"
    return {"sdeSha256": lock["sha256"], "effect": effect,
            "bearers": {str(t): {"type": types[t], "group": groups[types[t]["groupID"]],
                                  "dogma": dogma[t]} for t in BEARERS},
            "scripts": {str(t): {"type": types[t], "dogma": dogma[t]} for t in scripts},
            "independentEffects": {str(e): effects[e] for e in sorted(independent)},
            "modifierBearers": {str(e): sorted(t for t, d in dogma.items() if any(
                r["effectID"] == e for r in d.get("dogmaEffects", []))) for e in sorted(independent)
                if effects[e].get("modifierInfo")},
            "mutationMappings": mappings}


def pyfa_sources(pyfa):
    verify(pyfa)
    source = (pyfa / "eos/effects.py").read_text(encoding="utf-8")
    handler = next(n for n in ast.parse(source).body
                   if isinstance(n, ast.ClassDef) and n.name == f"Effect{EFFECT}")
    return {"handler": ast.get_source_segment(source, handler),
            "sourceSha256": {p: hashlib.sha256((pyfa / p).read_bytes()).hexdigest() for p in
                             ("eos/effects.py", "eos/gamedata.py", "eos/saveddata/fit.py",
                              "eos/saveddata/module.py", "eos/saveddata/citadel.py", "service/port/eft.py")}}


def legacy_boundary(legacy_root):
    hashes = legacy_sources(legacy_root, "EveDisruption.cs", b"6424", f"{EFFECT}|{NAME}")
    return {"commit": COMMIT, "sourceSha256": hashes,
            "boundary": "Category65 hull/category66 module rejected; no6686 implementation found. "
                        "Source inspection only, not successful legacy no-op or dual-reference captures."}


def pyfa_controls(args, sde):
    audit = NativeStructureAudit(args, EFFECT, NAME, "Structure weapon disruption source", ("all0", "all5"))
    controls = []
    scripts = [None] + [int(t) for t, r in sde["scripts"].items() if r["type"]["published"]]
    for tid in BEARERS:
        for script in scripts:
            for skills in ("all0", "all5"):
                pair = []
                for state in ("online", "active"):
                    fit, module, calls = audit.control(tid, script, state, skills)
                    attributes, hull = audit.attributes(module), audit.attributes(fit.ship)
                    controls.append({"hullTypeId": 35833, "typeId": tid, "scriptTypeId": script,
                                     "state": state, "skills": skills, "handlerContexts": list(calls),
                                     "sourceAttributes": attributes, "hullAttributes": hull})
                    pair.append((attributes, hull))
                assert pair[0] == pair[1], f"{tid}/{script}/{skills}: source or own-hull activation delta"
    return controls


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    for name in ("sde", "pyfa", "db", "legacy-root"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    sde = sde_audit(args.sde)
    result = {"generator": {"tool": "structure_weapon_disruption.py", "version": "v2.68.0",
                            "commit": PYFA_COMMIT, "archiveSha256": PYFA_SHA, "data": "3503375"},
              "scope": "Supporting native fitted-source controls only; no recipient or ne-check coverage",
              "audit": sde, "pyfa": pyfa_sources(args.pyfa), "legacy": legacy_boundary(args.legacy_root),
              "controls": pyfa_controls(args, sde)}
    if args.capture:
        save(OUTPUT, result)
    else:
        assert read(OUTPUT) == result, "Native6686 source controls differ from retained evidence"
    print("Complete6686 audit and source controls verified:", OUTPUT)


if __name__ == "__main__":
    main()
