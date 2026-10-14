"""#584: pinned structure ECM source evidence, not new ne-check cases or recipient semantics.

Run with Pyfa's venv Python and --sde/--pyfa/--db; --capture generates supporting
evidence, otherwise repeat native calls and verify without rewriting answers.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import zipfile

from pyfa_source_audit import PYFA_SHA, verify
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

BEARERS = (35940, 46577, 47338)
SCRIPTS = (37821, 37822, 37823, 37824)
OUTPUT = ROOT / "cases/ref/pyfa/structure-ecm/source-controls.json"


def sde_audit(sde):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = (table(n) for n in
            ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    effect = effects[6685]
    assert effect == {"_key": 6685, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "distribution": 1, "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "falloffAttributeID": 2044, "guid": "effects.Laser", "isAssistance": False,
        "isOffensive": True, "isWarpSafe": False, "name": "structureModuleEffectECM",
        "propulsionChance": False, "published": False, "rangeAttributeID": 54,
        "rangeChance": False, "resistanceAttributeID": 2253}
    # No category/publication filter: retain every bearer, including any newly introduced one.
    assert sorted(t for t, d in dogma.items() if any(e["effectID"] == 6685
                  for e in d.get("dogmaEffects", []))) == list(BEARERS)
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1332
        assert groups[1332]["categoryID"] == 66
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6685} for e in (13, 16, 6685)]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert all(attrs[a] > 0 for a in (6, 73, 54, 2044, 238, 239, 240, 241))
        assert attrs[2138] == 2253 and attrs[604] == 1549
    assert sorted(t for t, r in types.items() if r["groupID"] == 1549) == list(SCRIPTS)
    for tid in SCRIPTS:
        assert types[tid]["published"] and groups[1549]["categoryID"] == 8
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": False} for e in (6322, 6323, 6324, 6325)]
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    modifiers = {str(k): e for k, e in effects.items()
                 if any(m.get("groupID") == 1332 for m in e.get("modifierInfo", []))}
    assert set(modifiers) == {"6400", "6406", "6407"}
    return {"sdeSha256": lock["sha256"], "effect": effect,
            "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
            "scripts": {str(t): {"type": types[t], "dogma": dogma[t]} for t in SCRIPTS},
            "scriptEffects": {str(e): effects[e] for e in (6322, 6323, 6324, 6325)},
            "independentGroupModifiers": modifiers, "mutationMappings": []}


def legacy_boundary(legacy_root):
    def source(path):
        return subprocess.check_output(["git", "-C", str(legacy_root), "show",
                                        f"{COMMIT}:src/NEngine.Core/Dogma/{path}"])
    fitting, ecm = source("EveFitting.cs"), source("EveEcm.cs")
    assert b'ship.CategoryId != 6' in fitting and b'"EVE_SHIP_CATEGORY"' in fitting
    assert b'module.CategoryId != 7' in fitting and b'"EVE_MODULE_CATEGORY"' in fitting
    assert b'Recognized(int id)=>id==6470' in ecm
    matches = subprocess.run(["git", "-C", str(legacy_root), "grep", "-n", "-E",
                              "6685|structureModuleEffectECM", COMMIT, "--", "src"], capture_output=True)
    assert matches.returncode == 1
    return {"commit": COMMIT, "sourceSha256": {
        "EveFitting.cs": hashlib.sha256(fitting).hexdigest(),
        "EveEcm.cs": hashlib.sha256(ecm).hexdigest()},
        "boundary": "Category65 hull / category66 module rejected; no6685 implementation. "
                    "Source inspection only, not successful no-op captures or dual-reference agreement."}


def pyfa_controls(args):
    verify(args.pyfa)
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.const import FittingModuleState
    from eos.effects import Effect6685
    from eos.saveddata.character import Character
    from eos.saveddata.citadel import Citadel
    from eos.saveddata.fit import Fit
    from eos.saveddata.module import Module
    calls = []

    def profile(frame, event, arg):
        if event == "call" and frame.f_code is Effect6685.handler.__code__:
            calls.append(list(frame.f_locals["context"]))

    controls = []
    for tid, script in [(t, None) for t in BEARERS] + [(47338, s) for s in SCRIPTS]:
        pair = []
        for state in ("online", "active"):
            fit = Fit(Citadel(eos.db.getItem(35833)), "Structure ECM source")  # Fortizar
            fit.character = Character.getAll5()
            module = Module(eos.db.getItem(tid))
            module.state = {"online": FittingModuleState.ONLINE, "active": FittingModuleState.ACTIVE}[state]
            if script is not None:
                charge = eos.db.getItem(script)
                assert module.isValidCharge(charge)
                module.charge = charge
            assert not fit.ignoreRestrictions and module.fits(fit) and module.isValidState(module.state)
            fit.modules.append(module)
            module.owner = fit  # Native service/port/eft.py binds ownership after appending.
            assert module in fit.modules and module.owner is fit
            assert module.item.effects["structureModuleEffectECM"].handler is Effect6685.handler
            calls.clear()
            previous_profile = sys.getprofile()
            try:
                sys.setprofile(profile)
                fit.calculateModifiedAttributes()
            finally:
                sys.setprofile(previous_profile)
            assert calls == ([["module"]] if state == "active" else [])
            assert not module.projected and module.fits(fit)
            ids = {a.name: a.ID for a in module.item.attributes.values()}
            attributes = pyfa.export_attrs(module.itemModifiedAttributes, ids)
            controls.append({"hullTypeId": 35833, "typeId": tid, "scriptTypeId": script,
                             "state": state, "skills": "all5", "handlerContexts": list(calls),
                             "sourceAttributes": attributes})
            pair.append(attributes)
        assert pair[0] == pair[1], f"{tid}/{script}: fitted source changed on activation"
    print("All three native modules and four scripts: seven legal pairs / seven owned-context6685 calls")
    return controls


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    result = {"generator": {"tool": "structure_ecm.py", "version": "v2.68.0",
                            "commit": "075d5c4585b48de6401cb52f74c679c6f994cf19",
                            "archiveSha256": PYFA_SHA, "data": "3503375"},
              "scope": "Supporting fitted-source controls only; no recipient or ne-check coverage",
              "audit": sde_audit(args.sde), "legacy": legacy_boundary(args.legacy_root),
              "controls": pyfa_controls(args)}
    if args.capture:
        save(OUTPUT, result)
    else:
        assert read(OUTPUT) == result, "Native source controls differ from retained evidence"
    print("Complete6685 audit and source controls verified:", OUTPUT)


if __name__ == "__main__":
    main()
