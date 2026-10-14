"""#591: unchanged native Citadel source controls for6682, not recipient or ne-check cases.

Run with Pyfa's venv Python and --sde/--pyfa/--db. --capture writes supporting evidence;
otherwise repeat real dispatch and compare without rewriting references or widening admission.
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

BEARERS = (35943, 47351)
PYFA_COMMIT = "075d5c4585b48de6401cb52f74c679c6f994cf19"
OUTPUT = ROOT / "cases/ref/pyfa/structure-web/source-controls.json"


def sde_audit(sde):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic, definitions = (table(n) for n in
            ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes", "dogmaAttributes"))
    effect = effects[6682]
    assert effect == {"_key": 6682, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "falloffAttributeID": 2044, "guid": "effects.Laser", "isAssistance": False,
        "isOffensive": True, "isWarpSafe": False, "name": "structureModuleEffectStasisWebifier",
        "propulsionChance": False, "published": False, "rangeAttributeID": 54, "rangeChance": False}
    # Unfiltered census includes every category, unpublished type and non-default reference.
    assert sorted(t for t, d in dogma.items() if any(e["effectID"] == 6682
                  for e in d.get("dogmaEffects", []))) == list(BEARERS)
    charge_groups = {a for a, d in definitions.items() if d["name"].startswith("chargeGroup")}
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1441
        assert groups[1441]["categoryID"] == 66
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6682} for e in (13, 16, 6682)]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert all(attrs[a] > 0 for a in (6, 73, 54)) and attrs[2044] == 0
        assert attrs[20] == (-70 if tid == 35943 else -75) and attrs[2138] == 2115
        assert not charge_groups.intersection(attrs)  # No native scripts/charges declared.
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    modifiers = {str(k): e for k, e in effects.items()
                 if any(m.get("groupID") == 1441 for m in e.get("modifierInfo", []))}
    assert set(modifiers) == {"6400", "7004"}
    modifier_bearers = {k: [t for t, d in dogma.items() if any(e["effectID"] == int(k)
                          for e in d.get("dogmaEffects", []))] for k in modifiers}
    return {"sdeSha256": lock["sha256"], "effect": effect,
            "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
            "independentGroupModifiers": modifiers, "modifierBearers": modifier_bearers,
            "scripts": [], "mutationMappings": []}


def legacy_boundary(legacy_root):
    def source(path):
        return subprocess.check_output(["git", "-C", str(legacy_root), "show",
                                        f"{COMMIT}:src/NEngine.Core/Dogma/{path}"])
    fitting, ewar = source("EveFitting.cs"), source("EveEwar.cs")
    assert b'ship.CategoryId != 6' in fitting and b'"EVE_SHIP_CATEGORY"' in fitting
    assert b'module.CategoryId != 7' in fitting and b'"EVE_MODULE_CATEGORY"' in fitting
    assert b'Recognized(int effectId)=>effectId is 6425 or 6426' in ewar
    matches = subprocess.run(["git", "-C", str(legacy_root), "grep", "-n", "-E",
                              "6682|structureModuleEffectStasisWebifier", COMMIT, "--", "src"], capture_output=True)
    assert matches.returncode == 1
    return {"commit": COMMIT, "sourceSha256": {
        "EveFitting.cs": hashlib.sha256(fitting).hexdigest(),
        "EveEwar.cs": hashlib.sha256(ewar).hexdigest()},
        "boundary": "Category65 hull / category66 module rejected; no6682 implementation. "
                    "Source inspection only, not successful legacy no-op controls or dual-reference agreement."}


def pyfa_controls(args):
    verify(args.pyfa)
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.const import FittingModuleState
    from eos.effects import Effect6682
    from eos.saveddata.character import Character
    from eos.saveddata.citadel import Citadel
    from eos.saveddata.fit import Fit
    from eos.saveddata.module import Module
    # Initialize saved character profiles before transient native fits enter the ORM session.
    characters = {"all0": Character.getAll0(), "all5": Character.getAll5()}
    calls = []

    def profile(frame, event, arg):
        if event == "call" and frame.f_code is Effect6682.handler.__code__:
            calls.append(list(frame.f_locals["context"]))

    controls = []
    for tid in BEARERS:
        for skills in ("all0", "all5"):
            pair = []
            for state in ("online", "active"):
                fit = Fit(Citadel(eos.db.getItem(35833)), "Structure web source")  # Fortizar
                fit.character = characters[skills]
                module = Module(eos.db.getItem(tid))
                module.state = {"online": FittingModuleState.ONLINE, "active": FittingModuleState.ACTIVE}[state]
                assert not fit.ignoreRestrictions and module.fits(fit) and module.isValidState(module.state)
                fit.modules.append(module)
                module.owner = fit  # Native service/port/eft.py binds ownership after appending.
                assert module in fit.modules and module.owner is fit and module.charge is None
                assert module.item.effects["structureModuleEffectStasisWebifier"].handler is Effect6682.handler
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
                hull_ids = {a.name: a.ID for a in fit.ship.item.attributes.values()}
                hull = pyfa.export_attrs(fit.ship.itemModifiedAttributes, hull_ids)
                controls.append({"hullTypeId": 35833, "typeId": tid, "state": state, "skills": skills,
                                 "handlerContexts": list(calls), "sourceAttributes": attributes,
                                 "hullAttributes": hull})
                pair.append((attributes, hull))
            assert pair[0] == pair[1], f"{tid}/{skills}: source or own-hull attribute changed on activation"
    print("Both native modules, all0/all5: four legal pairs / four real owned-context6682 calls")
    return controls


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    result = {"generator": {"tool": "structure_web.py", "version": "v2.68.0", "commit": PYFA_COMMIT,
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
        assert read(OUTPUT) == result, "Native6682 source controls differ from retained evidence"
    print("Complete6682 audit and source controls verified:", OUTPUT)


if __name__ == "__main__":
    main()
