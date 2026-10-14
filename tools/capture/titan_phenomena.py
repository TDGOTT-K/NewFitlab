"""#577: unchanged pinned Pyfa single-source static self-reception, not area/runtime coverage.

Use pinned Pyfa venv with --pyfa/--db/--sde; --capture writes only this batch. Without it,
repeat the full census, source integrity audit and native calls against retained references.
Legacy default active is unsupported; its explicit self-reception code is audited, not recaptured.
"""
import argparse
import ast
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

from pyfa_source_audit import PYFA_SHA, verify
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

BEARERS = (43658, 43660, 43662, 43664)
DIRECTORY = "titan-phenomena-self"
FITS = (
    ("amarr", "Avatar", 43658, "Multispectrum Energized Membrane II\nCap Recharger II"),
    ("caldari", "Leviathan", 43660,
     "Small Remote Armor Repairer II\nSmall Remote Armor Repairer II /offline\n"
     "Small Remote Shield Booster II\nSmall Armor Repairer II"),
    ("gallente", "Erebus", 43662,
     "Small Remote Shield Booster II\nSmall Remote Shield Booster II /offline\n"
     "Small Remote Armor Repairer II\nSmall Shield Booster II"),
    ("minmatar", "Ragnarok", 43664,
     "Dual Light Pulse Laser II\n125mm Railgun II /offline\n125mm Gatling AutoCannon II\n"
     "Tracking Computer II, Optimal Range Script"),
)


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic = (table(n) for n in
            ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes"))
    bearers = sorted(t for t, d in dogma.items()
                     if any(e["effectID"] == 6753 for e in d.get("dogmaEffects", [])))
    assert bearers == [*BEARERS, 47374]
    effect = effects[6753]
    assert effect["effectCategoryID"] == 1
    assert not any(effect.get(k) for k in ("modifierInfo", "preExpression", "postExpression"))
    assert {k: v for k, v in effect.items() if k.endswith("AttributeID")} == {
        "dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54}
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1815
        assert groups[1815]["categoryID"] == 7
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6753} for e in (12, 16, 6753)]
    assert not types[47374]["published"] and groups[types[47374]["groupID"]]["categoryID"] == 2
    assert dogma[47374]["dogmaEffects"] == [{"effectID": 6753, "isDefault": False}]
    mappings = [m for d in dynamic.values() for m in d["inputOutputMapping"]
                if set(m["applicableTypes"]) & set(bearers) or m["resultingType"] in bearers]
    assert not mappings
    independent = {str(k): e for k, e in effects.items() if any(
        m.get("groupID") == 1815 or m.get("skillTypeID") == 43728 for m in e.get("modifierInfo", []))}
    assert set(independent) == {"6765"}
    # Buff IDs are dispatch keys in the locked data; values remain final attribute-program inputs.
    id_writes = [(e["_key"], m["domain"]) for e in effects.values() for m in e.get("modifierInfo", [])
                 if m.get("modifiedAttributeID") in (2468, 2470, 2472, 2536)]
    assert id_writes == [(6737, "otherID")] * 4  # command charges only; generators admit no charge
    assert all(not any(a["attributeID"] in (604, 605, 606, 609, 610)
                       for a in dogma[t]["dogmaAttributes"]) for t in BEARERS)
    for effect_id, source, target, operation in ((208, 280, 66, 0), (6765, 66, 2535, 6)):
        modifier, = effects[effect_id]["modifierInfo"]
        assert (modifier["modifyingAttributeID"], modifier["modifiedAttributeID"], modifier["operation"]) == (
            source, target, operation)
    verify(args.pyfa)
    source = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    handler = next(n for n in ast.parse(source).body if isinstance(n, ast.ClassDef) and n.name == "Effect6753")
    fit_source = (args.pyfa / "eos/saveddata/fit.py").read_text(encoding="utf-8")
    receiver = fit_source[fit_source.index("                # Titan effects"):
                          fit_source.index("                # Localized environment effects")]
    frozen = {}
    for file in ("EveFitting.cs", "EveStaticPhenomena.cs", "EveStaticCommandBurst.cs"):
        content = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
            f"{COMMIT}:src/NEngine.Core/Dogma/{file}"])
        frozen[file] = hashlib.sha256(content).hexdigest()
    return types, {"sdeSha256": lock["sha256"], "pyfaArchiveSha256": PYFA_SHA, "legacyCommit": COMMIT,
        "decision": "#577 / 6159205359 / 6159969818; Pyfa static self-reception, medium confidence",
        "scope": "one published source; local static only, no external/multiple-source or runtime support",
        "effect": effect, "bearers": {str(t): {"type": types[t], "dogma": dogma[t],
            "group": groups[types[t]["groupID"]]} for t in bearers},
        "mutationMappings": mappings, "independentModifiers": independent, "skill208": effects[208],
        "skill43728": dogma[43728], "legacySourceSha256": frozen,
        "pyfaHandler": ast.get_source_segment(source, handler), "pyfaReceiver": receiver}


def inputs(types):
    for race, hull, tid, recipients in FITS:
        for state in ("online", "active"):
            name = f"inventory-phenomena-self-{race}-{state}"
            states = {"high:0": state}
            if race == "minmatar":
                states["med:0"] = "active"
            yield {"id": name, "source": "issue #577 single-source static self-reception; pinned Pyfa only",
                "eft": f"[{hull}, Static phenomena]\nDamage Control II\n{types[tid]['name']['en']}\n{recipients}",
                "skills": "all5", "states": states}


def observed(pyfa, case, sde):
    from eos.effects import Effect6753
    from eos.gamedata import AttributeInfo
    import eos.db
    calls = []

    def trace(frame, event, _):
        if event == "call" and frame.f_code is Effect6753.handler.__code__:
            calls.append(list(frame.f_locals["context"]))

    previous = sys.getprofile()
    try:
        sys.setprofile(trace)
        fit, entities, _ = pyfa.parse_fit(case, sde)
    finally:
        sys.setprofile(previous)
    assert not fit.ignoreRestrictions and all(m.fits(fit) for m in fit.modules)
    assert sum(m.item.ID in BEARERS for m in fit.modules) == 1
    ids = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    # Read actual native attributes, never substitute a formula or source amount for a receiver answer.
    items = {p: pyfa.export_attrs(e.itemModifiedAttributes, ids) for p, e in entities.items()}
    return {"input": case, "handlerContexts": calls, "items": items}


def capture(args, cases, pyfa):
    for case in cases:
        save(ROOT / f"cases/fits/{case['id']}.json", case)
    batch = [a for c in cases for a in ("--case", c["id"])]
    with tempfile.TemporaryDirectory(prefix="phenomena-self-pyfa-") as staging:
        pyfa.ROOT = Path(staging)
        for case in cases:
            save(pyfa.ROOT / f"cases/fits/{case['id']}.json", case)
        sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *batch]
        assert pyfa.main() == 0
        for case in cases:
            shutil.copyfile(pyfa.ROOT / f"cases/ref/pyfa/{case['id']}.json",
                            ROOT / f"cases/ref/pyfa/{case['id']}.json")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    types, evidence = audit(args)
    path = ROOT / f"cases/ref/pyfa/{DIRECTORY}/audit.json"
    if args.capture:
        save(path, evidence)
    assert read(path) == evidence
    cases, pyfa = list(inputs(types)), collector("pyfa")
    pyfa.DB = args.db
    if args.capture:
        capture(args, cases, pyfa)
    else:
        pyfa.bootstrap(args.pyfa, False, args.sde)
    for case in cases:
        observation = observed(pyfa, case, args.sde)
        path = ROOT / f"cases/ref/pyfa/{DIRECTORY}/{case['id']}.json"
        if args.capture:
            save(path, observation)
        assert read(path) == observation
        active = case["states"]["high:0"] == "active"
        assert len(observation["handlerContexts"]) == int(active)
        ref = read(ROOT / f"cases/ref/pyfa/{case['id']}.json")
        assert ref["generator"]["version"] == "v2.68.0" and ref["generator"]["data"] == "3503375"
        for item, attrs in observation["items"].items():
            assert ref["items"][item] == attrs
        assert ref["items"]["high:0"]["73"] == 300000
        assert ref["items"]["high:0"]["2535"] == 450000
        print(case["id"], "native self-reception" if active else "no 6753 dispatch")
    for race, _, _, _ in FITS:
        pair = [read(ROOT / f"cases/ref/pyfa/inventory-phenomena-self-{race}-{s}.json")["items"]
                for s in ("online", "active")]
        assert pair[0]["high:0"] == pair[1]["high:0"]  # generic208/6765, not receiver writes
        hull = {"amarr": (55, 37, 269, 273, 109, 267, 271, 113),
                "caldari": (263, 267, 271, 113, 269, 273, 109),
                "gallente": (265, 268, 272, 111, 270, 274, 110),
                "minmatar": (552, 270, 274, 110, 268, 272, 111)}[race]
        assert all(pair[0]["ship"][str(a)] != pair[1]["ship"][str(a)] for a in hull)
        if race != "amarr":
            attribute = str({"caldari": 84, "gallente": 68, "minmatar": 54}[race])
            for path in ("high:1", "high:2"):  # online and offline receivers both qualify
                assert pair[0][path][attribute] != pair[1][path][attribute]
            assert pair[0]["high:3"] == pair[1]["high:3"]  # other skill/group does not qualify
            for path in ("low:1", "med:0"):
                if path in pair[0]:
                    assert pair[0][path] == pair[1][path]  # local repair / targeting control


if __name__ == "__main__":
    main()
