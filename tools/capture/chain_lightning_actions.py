"""Pinned whole-effect8037 audit and loaded, legal online/active source controls (#177).

No chain/receiver/runtime answers are generated; existing damage exclusions remain in force.
"""
import argparse
import contextlib
import hashlib
import importlib.util
import io
import json
import math
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[2]
LEGACY = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45")
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
PYFA_SHA = "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
BEARERS = tuple(range(54739, 54744)) + tuple(range(54745, 54755))
PARAMS = (6, 51, 54, 64, 653, 654, 1353, 3036, 3037)


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def save(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, indent=2, allow_nan=False) + "\n", encoding="utf-8")


def name(tid, state):
    return f"inventory-chain-lightning-{tid}-{state}"


def collector(tool):
    directory = ROOT / f"tools/capture/{tool}"
    sys.path.insert(0, str(directory))
    spec = importlib.util.spec_from_file_location(f"chain_{tool}", directory / "capture.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        types, groups, dogma, effects = (table(n) for n in ("types", "groups", "typeDogma", "dogmaEffects"))
    uses = {tid: [e for e in d.get("dogmaEffects", []) if e["effectID"] == 8037]
            for tid, d in dogma.items() if any(e["effectID"] == 8037 for e in d.get("dogmaEffects", []))}
    assert tuple(sorted(uses)) == BEARERS
    assert effects[8037] == {
        "_key": 8037, "disallowAutoRepeat": False, "dischargeAttributeID": 6, "distribution": 2,
        "durationAttributeID": 51, "effectCategoryID": 2, "electronicChance": False,
        "guid": "effects.AttackMode", "isAssistance": False, "isOffensive": True,
        "isWarpSafe": False, "name": "ChainLightning", "propulsionChance": False,
        "published": False, "rangeAttributeID": 54, "rangeChance": False}
    for tid, refs in uses.items():
        row = types[tid]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert row["published"] and row["groupID"] == 4060 and groups[4060]["categoryID"] == 7
        assert refs == [{"effectID": 8037, "isDefault": True}]
        assert {e["effectID"] for e in dogma[tid]["dogmaEffects"]} == {12, 16, 42, 3001, 8037}
        assert all(a in attrs for a in PARAMS) and attrs[182] == 55033
        assert attrs[1302] in (54731, 54732, 54733)
        print(tid, row["name"]["en"], "default source", int(attrs[1302]))
    pyfa_zip = args.pyfa.parent / "pyfa-v2.68.0.zip"
    assert hashlib.sha256(pyfa_zip.read_bytes()).hexdigest() == PYFA_SHA
    with zipfile.ZipFile(pyfa_zip) as archive:
        for entry in archive.infolist():
            if not entry.is_dir():
                relative = entry.filename.removeprefix("Pyfa-2.68.0/")
                assert (args.pyfa / relative).read_bytes() == archive.read(entry)
    for file in ("EveVorton.cs", "EveFitting.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/Dogma/{file}"])
        print("Frozen source", file, hashlib.sha256(source).hexdigest())
    return types, dogma


def capture(args, types, dogma):
    for tid in BEARERS:
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        hull = types[int(attrs[1302])]["name"]["en"]
        size = {1: "S", 2: "M", 3: "L"}[attrs[128]]
        charge = f"GalvaSurge Condenser Pack {size}"
        for state in ("online", "active"):
            case_id = name(tid, state)
            case = {"id": case_id, "source": "issue #177 effect8037 loaded source control; no receiver",
                    "eft": f"[{hull}, ChainLightning source control]\n{types[tid]['name']['en']}, {charge}",
                    "skills": "all5"}
            if state == "active":
                case["states"] = {"high:0": "active"}
            save(ROOT / f"cases/fits/{case_id}.json", case)
    cases = [a for t in BEARERS for s in ("online", "active") for a in ("--case", name(t, s))]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *cases]
    assert pyfa.main() == 0
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="chain-lightning-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", *cases]
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue())
        raw = Path(next(line.removeprefix("Raw capture: ") for line in log.getvalue().splitlines()
                        if line.startswith("Raw capture: ")))
        assert not read(raw / "failures.json"), f"missing route: {raw}"
        for tid in BEARERS:
            for state in ("online", "active"):
                case_id = name(tid, state)
                ref = read(Path(tmp) / f"{case_id}.json")
                save(ROOT / f"cases/ref/legacy/{case_id}.json", ref)
                original = read(raw / case_id / "sde-fit.json")
                assert not any(s["effectId"] == 8037 for a in original["attributes"].values()
                               for s in a["steps"])
                proof = {"generator": ref["generator"], "input": read(raw / case_id / "fit-all5.json"),
                         "coverage": [e for e in original["coverage"] if e["effectId"] == 8037],
                         "errors": original["errors"], "warnings": original["warnings"],
                         "weapon": original["weapons"]["eft-2"],
                         "attributes": {k: v for k, v in original["attributes"].items()
                                        if k.startswith(("module.eft-2/", "charge.eft-2/"))}}
                save(ROOT / f"cases/ref/legacy/chain-lightning-source/{case_id}.json", proof)
        print("Raw source receipts:", raw)
    return pyfa


def validate():
    import eos.db
    for tid in BEARERS:
        effect = eos.db.getItem(tid).effects["ChainLightning"]
        assert effect.ID == 8037 and effect.isType("active") and effect.activeByDefault
        assert effect.handler.__qualname__ == "BaseEffect.handler"
        print(tid, "actual handler", effect.handler.__qualname__)
        online, active = [read(ROOT / f"cases/fits/{name(tid, s)}.json") for s in ("online", "active")]
        assert "states" not in online
        assert active == dict(online, id=name(tid, "active"), states={"high:0": "active"})
        refs = {}
        for source in ("pyfa", "legacy"):
            refs[source] = [read(ROOT / f"cases/ref/{source}/{name(tid, s)}.json")
                            for s in ("online", "active")]
            pair = refs[source]
            assert pair[0]["stats"] == pair[1]["stats"]
            for path, attrs in pair[0]["items"].items():
                changed = pair[1]["items"][path]
                assert all(changed[k] == v for k, v in attrs.items())
                assert set(changed) - set(attrs) <= {"763"}
            for ref in pair:
                assert not ref.get("dataMismatch")
                assert ref["generator"]["version"] == ("v2.68.0" if source == "pyfa" else COMMIT)
                assert ref["generator"]["data"] == "3503375"
                assert set(ref["comparisonExclusions"]) == {"dps.total", "volley.total"}
        for aid in PARAMS:
            assert math.isclose(refs["pyfa"][0]["items"]["high:0"][str(aid)],
                                refs["legacy"][0]["items"]["high:0"][str(aid)], rel_tol=1e-9)
        for state_index in (0, 1):
            for path in ("high:0", "high:0/charge"):
                p = refs["pyfa"][state_index]["items"][path]
                l = refs["legacy"][state_index]["items"][path]
                assert all(math.isclose(p[k], l[k], rel_tol=1e-9, abs_tol=1e-12) for k in p.keys() & l.keys())
        proofs = [read(ROOT / f"cases/ref/legacy/chain-lightning-source/{name(tid, s)}.json")
                  for s in ("online", "active")]
        assert proofs[0]["weapon"] == proofs[1]["weapon"]
        for state in ("online", "active"):
            proof = read(ROOT / f"cases/ref/legacy/chain-lightning-source/{name(tid, state)}.json")
            assert proof["generator"] == refs["legacy"][int(state == "active")]["generator"]
            assert proof["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
            assert not proof["errors"] and not proof["warnings"]
            assert len(proof["coverage"]) == 1 and proof["coverage"][0]["status"] == "outside_static_projection"
            assert proof["weapon"]["vorton"]["ruleVersion"] == "native-vorton-input-v2"
            for attr in proof["attributes"].values():
                assert not any(s["effectId"] == 8037 for s in attr["steps"])
            default = proof["attributes"].get("module.eft-2/763")
            if default:
                assert default["origin"] == "declared_dogma_default" and default["value"] == 0
                assert not default["steps"] and not default["dependencies"]
            steps = {s["effectId"] for a in proof["attributes"].values() for s in a["steps"]}
            assert {596, 804, 8039, 8041, 8042, 8065} <= steps
            size = 1 if tid < 54745 else 2 if tid < 54750 else 3
            assert {1: 8034, 2: 8035, 3: 8036}[size] in steps
            assert {1: 8048, 2: 8053, 3: 8056}[size] in steps
            if size == 3:
                assert 8054 in steps
            if tid in (54742, 54748, 54753):
                assert {1: 8044, 2: 8045, 3: 8046}[size] in steps
        print(tid, "genuine loaded legal paired source controls agree")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--db", type=Path, default=ROOT / ".tools/pyfa-venv/eve.db")
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    types, dogma = audit(args)
    if args.capture:
        capture(args, types, dogma)
    else:
        pyfa = collector("pyfa")
        pyfa.DB = args.db
        pyfa.bootstrap(args.pyfa, False, args.sde)
    validate()


if __name__ == "__main__":
    main()
