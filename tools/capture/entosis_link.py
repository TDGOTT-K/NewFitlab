"""#549: unchanged Pyfa sensor controls; impedance is tested from the owner ruling, not these answers.

Use the pinned Pyfa venv with --pyfa/--db/--sde. --capture writes only new subcapital references;
otherwise repeat the source audit and real fitting calls, comparing retained outputs exactly.
Legacy explicitly leaves assistance unknown, so active legacy captures are not claimed as passing.
"""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

from pyfa_source_audit import verify
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

PUBLISHED = (34593, 34595, 40307, 40308, 40309, 40310)


def audit(args):
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == read(ROOT / "data/source-lock.json")["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, dogma, dynamic = (table(n) for n in
            ("dogmaEffects", "types", "typeDogma", "dynamicItemAttributes"))
    bearers = sorted(t for t, d in dogma.items() if any(e["effectID"] == 6063
                     for e in d.get("dogmaEffects", [])))
    assert bearers == sorted((*PUBLISHED, 34826))
    assert tuple(t for t in bearers if types[t]["published"]) == PUBLISHED
    effect = effects[6063]
    assert effect["effectCategoryID"] == 2 and effect["guid"] == "effects.EntosisBeam"
    assert not any(effect.get(k) for k in ("modifierInfo", "preExpression", "postExpression"))
    assert {k: v for k, v in effect.items() if k.endswith("AttributeID")} == {
        "dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54}
    for tid in bearers:
        assert types[tid]["groupID"] == 1313
        assert [e for e in dogma[tid]["dogmaEffects"] if e["effectID"] == 6063] == [
            {"effectID": 6063, "isDefault": True}]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert [attrs[a] for a in (1027, 1028, 1029, 1030, 2754)] == [100, 100, 100, 100, 1]
        assert 854 not in attrs
    assert not any(set(m["applicableTypes"]) & set(bearers) or m["resultingType"] in bearers
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    verify(args.pyfa)
    sources = {}
    for name in ("EveStaticEntosis.cs", "EveStaticIsolation.cs", "EveFitting.cs"):
        content = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
            f"{COMMIT}:src/NEngine.Core/Dogma/{name}"])
        sources[name] = hashlib.sha256(content).hexdigest()
    return types, {"sdeEffect": effect, "capitalInputTransfer": effects[6104], "allBearers": bearers,
                   "legacyCommit": COMMIT, "legacySourceHashes": sources,
                   "pyfaEffectsSha256": hashlib.sha256((args.pyfa / "eos/effects.py").read_bytes()).hexdigest(),
                   "boundary": "Pyfa sensors only; legacy active unsupported; owner impedance regression separate"}


def inputs(types):
    variants = [(str(t), "Raven", types[t]["name"]["en"], "") for t in PUBLISHED]
    variants += [(h.lower(), h, "Entosis Link I", "") for h in ("Punisher", "Rifter", "Vexor")]
    variants += [("stacking", "Raven", "Entosis Link II", "\nSensor Booster II, ECCM Script")]
    for name, hull, module, extra in variants:
        for state in ("online", "active"):
            states = {"high:0": state}
            if extra:
                states["med:0"] = "active"
            yield {"id": f"entosis-{name}-{state}", "skills": "all5", "states": states,
                   "source": "#549 unchanged Pyfa self-sensor control, not impedance authority or combat",
                   "eft": f"[{hull}, Entosis sensor control]\n{module}{extra}"}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("pyfa", "db", "sde"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--capture", action="store_true")
    args = parser.parse_args()
    types, evidence = audit(args)
    cases = list(inputs(types))
    with tempfile.TemporaryDirectory(prefix="entosis-pyfa-") as temporary:
        stage = Path(temporary)
        pyfa = collector("pyfa")
        pyfa.ROOT, pyfa.DB = stage, stage / "eve.db"
        shutil.copyfile(args.db, pyfa.DB)
        for case in cases:
            save(stage / f"cases/fits/{case['id']}.json", case)
        sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde),
                    *(part for c in cases for part in ("--case", c["id"]))]
        assert pyfa.main() == 0
        for case in cases:
            cid = case["id"]
            result = stage / f"cases/ref/pyfa/{cid}.json"
            target = ROOT / f"cases/ref/pyfa/{cid}.json"
            if args.capture:
                save(ROOT / f"cases/fits/{cid}.json", case)
                shutil.copyfile(result, target)
            else:
                assert read(ROOT / f"cases/fits/{cid}.json") == case
                assert read(result) == read(target), cid
        path = ROOT / "cases/ref/pyfa/entosis-source/audit.json"
        if args.capture:
            save(path, evidence)
        else:
            assert read(path) == evidence
        import eos.db
        eos.db.GamedataSession.remove()
        eos.db.gamedata_engine.dispose()
    print(f"Verified #549 full census, pinned sources and {len(cases)} native Pyfa fitting controls")


if __name__ == "__main__":
    main()
