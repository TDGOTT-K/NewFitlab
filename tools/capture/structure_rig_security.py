"""#596: audit6672 security selection with unchanged native Pyfa; no new ne-check inputs.

Run with Pyfa's venv and --sde/--pyfa/--db. --capture writes this audit's new supporting
reference only; otherwise recompute and compare without rewriting any answers.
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

OUTPUT = ROOT / "cases/ref/pyfa/structure-rig-security/source-controls.json"
BEARERS = (37216, 37217, 37218, 37219, 37220, 37221, 37222, 37223,
           37228, 37229, 37230, 37231, 37234, 37235, 37248, 37249,
           37250, 37251, 37254, 37255, 37256, 37257, 37258, 37259,
           37260, 37261, 37268, 37269, 37272, 37273, 37274, 37275)
BONUSES = (2278, 2435, 2436, 2437, 2438, 2439, 2440, 2441, 2442, 2449, 2748)


def sde_audit(sde):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = (table(n) for n in
            ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    effect = effects[6672]
    assert effect["effectCategoryID"] == 0
    assert effect["modifierInfo"] == [{"domain": "itemID", "func": "ItemModifier",
        "modifiedAttributeID": a, "modifyingAttributeID": 2358, "operation": 4} for a in BONUSES]
    # Complete census precedes publication/category/default filtering.
    assert sorted(t for t, d in dogma.items() if any(e["effectID"] == 6672
                  for e in d.get("dogmaEffects", []))) == list(BEARERS)
    for tid in BEARERS:
        assert types[tid]["published"] and groups[types[tid]["groupID"]]["categoryID"] == 66
        assert {"effectID": 6672, "isDefault": False} in dogma[tid]["dogmaEffects"]
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    attrs = {a["attributeID"]: a["value"] for a in dogma[37254]["dogmaAttributes"]}
    assert [attrs[a] for a in (2356, 2357, 2358, 2440, 2441, 2442)] == [1.2, 1.2, 1, 30, 30, -30]
    return {"sdeSha256": lock["sha256"], "effect": effect,
        "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
        "independentEffects": {str(e): effects[e] for e in (6565, 6406, 6407)}, "mutationMappings": []}


def legacy_boundary(root):
    fitting = subprocess.check_output(["git", "-C", str(root), "show",
        f"{COMMIT}:src/NEngine.Core/Dogma/EveFitting.cs"])
    assert b'ship.CategoryId != 6' in fitting and b'module.CategoryId != 7' in fitting
    return {"commit": COMMIT, "EveFittingSha256": hashlib.sha256(fitting).hexdigest(),
        "boundary": "Native structure hull/module fitting rejected; not a successful legacy control."}


def pyfa_controls(args):
    verify(args.pyfa)
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.const import FittingModuleState, FitSystemSecurity
    from eos.effects import Effect6672
    from eos.saveddata.character import Character
    from eos.saveddata.citadel import Citadel
    from eos.saveddata.fit import Fit
    from eos.saveddata.module import Module
    calls, controls = [], []

    def profile(frame, event, arg):
        if event == "call" and frame.f_code is Effect6672.handler.__code__:
            calls.append(list(frame.f_locals["context"]))

    for tid in (35941, 47368):
        for security in (None, "HISEC", "LOWSEC", "NULLSEC", "WSPACE"):
            for state in ("online", "active"):
                fit = Fit(Citadel(eos.db.getItem(35833)), "Structure rig security audit")
                fit.character = Character.getAll5()
                if security is not None:
                    fit.systemSecurity = getattr(FitSystemSecurity, security)
                module, rig = (Module(eos.db.getItem(t)) for t in (tid, 37254))
                module.state = getattr(FittingModuleState, state.upper())
                for fitted in (module, rig):
                    assert not fit.ignoreRestrictions and fitted.fits(fit)
                    fit.modules.append(fitted)
                    fitted.owner = fit
                assert rig.item.effects["structureCombatRigSecurityModification"].handler is Effect6672.handler
                calls.clear()
                previous = sys.getprofile()
                try:
                    sys.setprofile(profile)
                    fit.calculateModifiedAttributes()
                finally:
                    sys.setprofile(previous)
                assert calls == [["module"]]
                items = {name: pyfa.export_attrs(item.itemModifiedAttributes,
                    {a.name: a.ID for a in item.item.attributes.values()})
                    for name, item in (("source", module), ("rig", rig), ("hull", fit.ship))}
                controls.append({"typeId": tid, "hullTypeId": 35833, "rigTypeId": 37254,
                    "skills": "all5", "state": state, "requestedSecurity": security,
                    "actualSecurity": fit.getSystemSecurity().name, "handlerContexts": list(calls), "items": items})
    for i in range(0, len(controls), 2):
        assert controls[i]["items"] == controls[i + 1]["items"]
    for tid in (35941, 47368):
        pairs = {c["requestedSecurity"]: c["items"] for c in controls if c["typeId"] == tid}
        assert pairs[None] == pairs["NULLSEC"] == pairs["WSPACE"] == pairs["LOWSEC"]
        assert pairs[None]["source"]["6"] == (220.00000000000003 if tid == 35941 else 264)
        assert pairs["HISEC"]["source"]["6"] == (250 if tid == 35941 else 300)
    return controls


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    for name in ("sde", "pyfa", "db"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    result = {"generator": {"tool": "structure_rig_security.py", "version": "v2.68.0",
        "commit": "075d5c4585b48de6401cb52f74c679c6f994cf19", "archiveSha256": PYFA_SHA, "data": "3503375"},
        "scope": "Supporting security applicability audit; no new FitInput, ne-check or runtime coverage",
        "audit": sde_audit(args.sde), "legacy": legacy_boundary(args.legacy_root),
        "controls": pyfa_controls(args), "pyfaSourceSha256": {p: hashlib.sha256(
            (args.pyfa / p).read_bytes()).hexdigest() for p in ("eos/effects.py", "eos/saveddata/fit.py")}}
    if args.capture:
        save(OUTPUT, result)
    else:
        assert read(OUTPUT) == result, "Native6672 security controls differ from retained evidence"
    print("Complete6672 census and20 native security controls verified:", OUTPUT)


if __name__ == "__main__":
    main()
