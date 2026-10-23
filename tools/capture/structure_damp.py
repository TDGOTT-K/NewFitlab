"""#595: pinned6684 native source controls; supporting evidence, not ne-check cases.

Use Pyfa's venv Python with --sde/--pyfa/--db. --capture retains actual outputs;
otherwise verify native dispatch and all outputs without rewriting references.
"""
import argparse
import hashlib
from pathlib import Path

from pyfa_source_audit import PYFA_SHA
from structure_source_audit import NativeStructureAudit, legacy_sources, load_sde
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, read, save

BEARERS = (35941, 47368)
OUTPUT = ROOT / "cases/ref/pyfa/structure-damp/source-controls.json"


def sde_audit(sde):
    lock, (effects, types, groups, dogma, dynamic, definitions) = load_sde(sde,
        ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes", "dogmaAttributes"))
    effect = effects[6684]
    assert effect == {"_key": 6684, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "distribution": 1, "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "falloffAttributeID": 2044, "guid": "effects.Laser", "isAssistance": False,
        "isOffensive": True, "isWarpSafe": False, "name": "structureModuleEffectRemoteSensorDampener",
        "propulsionChance": False, "published": False, "rangeAttributeID": 54, "rangeChance": False}
    # Complete census: no category, publication, or default-effect filter.
    assert sorted(t for t, d in dogma.items() if any(e["effectID"] == 6684
                  for e in d.get("dogmaEffects", []))) == list(BEARERS)
    charge_groups = {a for a, d in definitions.items() if d["name"].startswith("chargeGroup")}
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1719
        assert groups[1719]["categoryID"] == 66
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6684} for e in (13, 16, 6684)]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert all(attrs[a] > 0 for a in (6, 73, 54, 2044)) and attrs[2138] == 2112
        assert attrs[309] == attrs[566] == (-55 if tid == 35941 else -61)
        assert not charge_groups.intersection(attrs)
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    modifiers = {str(k): e for k, e in effects.items()
                 if any(m.get("groupID") == 1719 for m in e.get("modifierInfo", []))}
    assert set(modifiers) == {"6406", "6407"}
    modifier_bearers = {k: [t for t, d in dogma.items() if any(e["effectID"] == int(k)
                          for e in d.get("dogmaEffects", []))] for k in modifiers}
    assert modifier_bearers == {"6406": [37228, 37229, 37254, 37255, 37272, 37273],
                               "6407": [37230, 37231, 37254, 37255, 37272, 37273]}
    assert not any(m.get("groupID") == 1719 for m in effects[6400]["modifierInfo"])
    return {"sdeSha256": lock["sha256"], "effect": effect,
            "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
            "independentGroupModifiers": modifiers, "modifierBearers": modifier_bearers,
            "inapplicableSkill6400": effects[6400], "scripts": [], "mutationMappings": []}


def legacy_boundary(legacy_root):
    hashes = legacy_sources(legacy_root, "EveDisruption.cs",
                            b'Recognized(int id)=>id is 6422 or 6423 or 6424',
                            "6684|structureModuleEffectRemoteSensorDampener")
    return {"commit": COMMIT, "sourceSha256": hashes,
        "boundary": "Category65 hull/category66 module rejected; no6684 implementation. "
                    "Source inspection only, not legacy no-op controls or dual-reference agreement."}


def pyfa_controls(args):
    audit = NativeStructureAudit(args, 6684, "structureModuleEffectRemoteSensorDampener",
                                 "Structure damp source", ("all0", "all5"))
    controls = []
    for tid in BEARERS:
        configurations = (("all5", 37254),) if args.highsec else (("all0", None), ("all5", None), ("all5", 37254))
        for skills, rig in configurations:
            pair = []
            for state in ("online", "active"):
                fit, module, calls = audit.control(tid, None, state, skills, rig=rig,
                                                  security="HISEC" if args.highsec else None)
                assert module.charge is None
                attributes = audit.attributes(module)
                hull = audit.attributes(fit.ship)
                controls.append({"hullTypeId": 35833, "typeId": tid, "state": state, "skills": skills,
                    "rigTypeId": rig, "handlerContexts": list(calls), "sourceAttributes": attributes,
                    "hullAttributes": hull})
                pair.append((attributes, hull))
            assert pair[0] == pair[1], f"{tid}/{skills}/{rig}: source or own-hull changed on activation"
    print("Actual owned6684 calls:", sum(len(c["handlerContexts"]) for c in controls))
    return controls


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--highsec", action="store_true", help="Additional explicit high-security rig controls")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    result = {"generator": {"tool": "structure_damp.py", "version": "v2.68.0",
        "commit": "075d5c4585b48de6401cb52f74c679c6f994cf19", "archiveSha256": PYFA_SHA, "data": "3503375"},
        "scope": "Supporting native fitted-source controls only; no recipient or ne-check coverage",
        "audit": sde_audit(args.sde), "legacy": legacy_boundary(args.legacy_root),
        "controls": pyfa_controls(args),
        "pyfaSourceSha256": {p: hashlib.sha256((args.pyfa / p).read_bytes()).hexdigest() for p in
            ("eos/effects.py", "eos/saveddata/fit.py", "eos/saveddata/module.py",
             "eos/saveddata/citadel.py", "service/port/eft.py")}}
    output = OUTPUT.with_name("highsec-controls.json") if args.highsec else OUTPUT
    if args.highsec:
        result["systemSecurity"] = "HISEC"
    if args.capture:
        save(output, result)
    else:
        assert read(output) == result, "Native6684 source controls differ from retained evidence"
    print("Complete6684 audit and source controls verified:", output)


if __name__ == "__main__":
    main()
