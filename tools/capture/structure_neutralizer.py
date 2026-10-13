"""#564: native Pyfa Citadel source controls for effect6216, without EFT admission changes.

Run with the Pyfa venv Python and --sde/--pyfa/--db/--legacy-root. --capture writes only
supporting source evidence; otherwise reproduce and compare it. No recipient or ne-check case.
"""
import argparse
import hashlib
from pathlib import Path
import json
import subprocess
import sys
import zipfile

from pyfa_source_audit import PYFA_SHA, verify
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

BEARERS = (35924, 35925, 46575, 47330, 47332)
PYFA_COMMIT = "075d5c4585b48de6401cb52f74c679c6f994cf19"
OUTPUT = ROOT / "cases/ref/pyfa/structure-neutralizer/source-controls.json"


def sde_audit(sde):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = (table(n) for n in
            ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    effect = effects[6216]
    assert effect == {"_key": 6216, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "falloffAttributeID": 2044, "guid": "effects.Laser", "isAssistance": False,
        "isOffensive": True, "isWarpSafe": False, "name": "structureEnergyNeutralizerFalloff",
        "propulsionChance": False, "published": False, "rangeAttributeID": 54,
        "rangeChance": False, "resistanceAttributeID": 2045}
    # Unfiltered census includes unpublished types and non-fitting categories.
    assert sorted(t for t, d in dogma.items() if any(e["effectID"] == 6216
                  for e in d.get("dogmaEffects", []))) == list(BEARERS)
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1329
        assert groups[1329]["categoryID"] == 66
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6216} for e in (12, 16, 6216)]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert all(attrs[a] > 0 for a in (6, 73, 97, 54, 2044))
        assert attrs.get(2451) == (15000 if tid in (35924, 47330) else None)
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    modifiers = {str(k): e for k, e in effects.items()
                 if any(m.get("groupID") == 1329 for m in e.get("modifierInfo", []))}
    assert set(modifiers) == {"6401", "6404", "6405", "7004"}
    return {"sdeSha256": lock["sha256"], "effect": effect,
            "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
            "independentGroupModifiers": modifiers, "mutationMappings": []}


def legacy_boundary(legacy_root):
    def source(path):
        return subprocess.check_output(["git", "-C", str(legacy_root), "show",
                                        f"{COMMIT}:src/NEngine.Core/Dogma/{path}"])
    fitting, energy = source("EveFitting.cs"), source("EveEnergy.cs")
    assert b'ship.CategoryId != 6' in fitting and b'"EVE_SHIP_CATEGORY"' in fitting
    assert b'module.CategoryId != 7' in fitting and b'"EVE_MODULE_CATEGORY"' in fitting
    assert b'id is 6184 or 6187 or 6197' in energy
    matches = subprocess.run(["git", "-C", str(legacy_root), "grep", "-n", "-E",
                              "6216|structureEnergyNeutralizer", COMMIT, "--", "src"], capture_output=True)
    assert matches.returncode == 1
    return {"commit": COMMIT, "sourceSha256": {
        "EveFitting.cs": hashlib.sha256(fitting).hexdigest(),
        "EveEnergy.cs": hashlib.sha256(energy).hexdigest()},
        "boundary": "Category65 hull / category66 module rejected; no6216 implementation. "
                    "Source inspection, not successful legacy fitting or no-op captures."}


def pyfa_controls(args):
    verify(args.pyfa)
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.const import FittingModuleState
    from eos.effects import Effect6216
    from eos.saveddata.character import Character
    from eos.saveddata.citadel import Citadel
    from eos.saveddata.fit import Fit
    from eos.saveddata.module import Module
    # Read actual upstream dispatch without replacing a handler or changing reference objects.
    calls = []

    def profile(frame, event, arg):
        if event == "call" and frame.f_code is Effect6216.handler.__code__:
            calls.append(list(frame.f_locals["context"]))

    controls = []
    for tid in BEARERS:
        pair = []
        for state in ("online", "active"):
            fit = Fit(Citadel(eos.db.getItem(35833)), "Structure neutralizer source")  # Fortizar
            fit.character = Character.getAll5()
            module = Module(eos.db.getItem(tid))
            module.state = {"online": FittingModuleState.ONLINE, "active": FittingModuleState.ACTIVE}[state]
            assert not fit.ignoreRestrictions and module.fits(fit) and module.isValidState(module.state)
            fit.modules.append(module)
            module.owner = fit  # Native service/port/eft.py binds ownership after appending.
            assert module in fit.modules and module.owner is fit
            assert module.item.effects["structureEnergyNeutralizerFalloff"].handler is Effect6216.handler
            calls.clear()
            previous_profile = sys.getprofile()
            try:
                sys.setprofile(profile)
                fit.calculateModifiedAttributes()
            finally:
                sys.setprofile(previous_profile)
            assert calls == ([["module"]] if state == "active" else [])
            assert not list(fit.iterDrains()) and not module.projected and module.fits(fit)
            ids = {a.name: a.ID for a in module.item.attributes.values()}
            attributes = pyfa.export_attrs(module.itemModifiedAttributes, ids)
            controls.append({"hullTypeId": 35833, "typeId": tid, "state": state, "skills": "all5",
                             "handlerContexts": list(calls), "sourceAttributes": attributes})
            pair.append(attributes)
        assert pair[0] == pair[1], f"{tid}: fitted source changed on activation"
    print("All five native Citadel modules: legal online/active pairs; five real owned-context6216 calls")
    return controls


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    result = {"generator": {"tool": "structure_neutralizer.py", "version": "v2.68.0",
                            "commit": PYFA_COMMIT, "archiveSha256": PYFA_SHA, "data": "3503375"},
              "scope": "Supporting fitted-source controls only; no recipient or ne-check coverage",
              "audit": sde_audit(args.sde), "legacy": legacy_boundary(args.legacy_root),
              "controls": pyfa_controls(args)}
    if args.capture:
        save(OUTPUT, result)
    else:
        assert read(OUTPUT) == result, "Native source controls differ from retained evidence"
    print("Complete6216 audit and source controls verified:", OUTPUT)


if __name__ == "__main__":
    main()
