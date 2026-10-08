"""Pinned effect1738 audit and legitimate paired fitted analyzer controls (#180).

Capture actual unchanged reference engines; no hacking boards, outcomes or formulas.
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
BEARERS = (3581, 22175, 22177, *range(22325, 22340, 2), 27014, 27019, 30832, 30834,
           33375, 41533, 41534, 48781, 49791, 72879, 85750, 93912)
PUBLISHED = (3581, 22175, 22177, 30832, 30834, 41533, 41534, 49791, 85750, 93912)
PARAMS = (6, 54, 73, 902, 1909, 1910, 1911)


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def save(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, indent=2, allow_nan=False) + "\n", encoding="utf-8")


def name(tid, state):
    return f"inventory-hacking-{tid}-{state}"


def collector(tool):
    directory = ROOT / f"tools/capture/{tool}"
    sys.path.insert(0, str(directory))
    spec = importlib.util.spec_from_file_location(f"hacking_{tool}", directory / "capture.py")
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
    uses = {tid: [e for e in d.get("dogmaEffects", []) if e["effectID"] == 1738]
            for tid, d in dogma.items() if any(e["effectID"] == 1738 for e in d.get("dogmaEffects", []))}
    assert tuple(sorted(uses)) == BEARERS
    assert tuple(t for t in sorted(uses) if types[t]["published"]) == PUBLISHED
    assert effects[1738] == {
        "_key": 1738, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "guid": "effects.TargetScan", "isAssistance": False, "isOffensive": False,
        "isWarpSafe": False, "name": "doHacking", "propulsionChance": False,
        "published": False, "rangeAttributeID": 54, "rangeChance": False}
    for tid, refs in uses.items():
        row = types[tid]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert groups[row["groupID"]]["categoryID"] == 7
        assert refs == [{"effectID": 1738, "isDefault": True}]
        assert {e["effectID"] for e in dogma[tid]["dogmaEffects"]} == {13, 16, 1738}
        if tid in PUBLISHED:
            assert row["groupID"] == 538 and all(a in attrs for a in PARAMS)
            assert attrs.get(1302) == (3532 if tid == 3581 else None)
            assert {attrs.get(182), attrs.get(183)} - {None} <= {13278, 21718}
        print(tid, row["name"]["en"], "published" if row["published"] else "unpublished", row["groupID"])
    pyfa_zip = args.pyfa.parent / "pyfa-v2.68.0.zip"
    assert hashlib.sha256(pyfa_zip.read_bytes()).hexdigest() == PYFA_SHA
    with zipfile.ZipFile(pyfa_zip) as archive:
        for entry in archive.infolist():
            if not entry.is_dir():
                relative = entry.filename.removeprefix("Pyfa-2.68.0/")
                assert (args.pyfa / relative).read_bytes() == archive.read(entry)
    for file in ("Dogma/EveStaticUtilityActivation.cs", "Dogma/EveFitting.cs", "Hacking.cs",
                 "Dogma/EveHackingModules.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/{file}"])
        print("Frozen source", file, hashlib.sha256(source).hexdigest())
    return types, dogma


def capture(args, types):
    for tid in PUBLISHED:
        hull = "Echelon" if tid == 3581 else "Heron"
        for state in ("online", "active"):
            case_id = name(tid, state)
            case = {"id": case_id, "source": "issue #180 effect1738 fitted analyzer control; no hacking site",
                    "eft": f"[{hull}, Analyzer source control]\n{types[tid]['name']['en']}", "skills": "all5"}
            if state == "active":
                case["states"] = {"med:0": "active"}
            save(ROOT / f"cases/fits/{case_id}.json", case)
    cases = [a for t in PUBLISHED for s in ("online", "active") for a in ("--case", name(t, s))]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *cases]
    assert pyfa.main() == 0
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="hacking-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", *cases]
        if args.reuse_capture:
            sys.argv.extend(("--reuse-capture", str(args.reuse_capture)))
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue())
        raw = Path(next(line.removeprefix("Raw capture: ") for line in log.getvalue().splitlines()
                        if line.startswith("Raw capture: ")))
        assert not read(raw / "failures.json"), f"missing route: {raw}"
        for tid in PUBLISHED:
            for state in ("online", "active"):
                case_id = name(tid, state)
                ref = read(Path(tmp) / f"{case_id}.json")
                original = read(raw / case_id / "sde-fit.json")
                save(ROOT / f"cases/ref/legacy/{case_id}.json", ref)
                proof = {"generator": ref["generator"], "input": read(raw / case_id / "fit-all5.json"),
                         "coverage": [e for e in original["coverage"] if e["effectId"] == 1738],
                         "errors": original["errors"], "warnings": original["warnings"],
                         "capacitorContributions": original["capacitorContributions"],
                         "sourceReadouts": {k: v for k, v in original["metricReadouts"]["readings"].items()
                                            if k.startswith("capacitorContributions/eft-2/")},
                         "attributes": {k: v for k, v in original["attributes"].items()
                                        if k.startswith("module.eft-2/")}}
                save(ROOT / f"cases/ref/legacy/hacking-source/{case_id}.json", proof)
        print("Raw source receipts:", raw)


def validate(dogma, pyfa):
    import eos.db
    from eos.const import FittingModuleState
    disagreements = []
    for tid in BEARERS:
        item = eos.db.getItem(tid)
        if item is None:
            assert tid not in PUBLISHED
            print(tid, "unpublished; outside S1, absent from unchanged Pyfa DB")
            continue
        effect = item.effects["doHacking"]
        assert effect.ID == 1738 and effect.isType("active") and effect.activeByDefault
        assert effect.handler.__qualname__ == "BaseEffect.handler"
        print(tid, "actual handler", effect.handler.__qualname__)
    for tid in PUBLISHED:
        online, active = [read(ROOT / f"cases/fits/{name(tid, s)}.json") for s in ("online", "active")]
        assert "states" not in online
        assert active == dict(online, id=name(tid, "active"), states={"med:0": "active"})
        for case, expected in ((online, FittingModuleState.ONLINE), (active, FittingModuleState.ACTIVE)):
            _, paths, _ = pyfa.parse_fit(case)
            assert paths["med:0"].state == expected
        refs = {}
        for source in ("pyfa", "legacy"):
            refs[source] = [read(ROOT / f"cases/ref/{source}/{name(tid, s)}.json")
                            for s in ("online", "active")]
            for path, attrs in refs[source][0]["items"].items():
                changed = refs[source][1]["items"][path]
                assert all(changed[k] == v for k, v in attrs.items())
                assert set(changed) - set(attrs) <= ({"763"} if source == "legacy" and path == "med:0" else set())
            assert refs[source][0]["stats"] == refs[source][1]["stats"]
            for ref in refs[source]:
                assert not ref.get("dataMismatch") and not ref.get("comparisonExclusions")
                assert ref["generator"]["version"] == ("v2.68.0" if source == "pyfa" else COMMIT)
                assert ref["generator"]["data"] == "3503375"
        for index, state in enumerate(("online", "active")):
            p, l = (refs[s][index]["items"]["med:0"] for s in ("pyfa", "legacy"))
            for key in sorted(p.keys() & l.keys()):
                if not math.isclose(p[key], l[key], rel_tol=1e-9, abs_tol=1e-12):
                    disagreements.append((tid, state, key, p[key], l[key]))
            assert all(str(a) in p and str(a) in l for a in PARAMS)
            proof = read(ROOT / f"cases/ref/legacy/hacking-source/{name(tid, state)}.json")
            assert proof["generator"] == refs["legacy"][index]["generator"]
            assert proof["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
            assert not proof["errors"] and not proof["warnings"]
            status = "outside_static_projection" if state == "active" else "inactive_state"
            assert len(proof["coverage"]) == 1 and proof["coverage"][0]["status"] == status
            module = proof["input"]["items"][0]
            assert module["typeId"] == tid and module["online"] and module["active"] == (state == "active")
            assert not module["overheated"] and module.get("chargeTypeId") is None
            assert proof["input"]["shipTypeId"] == (3532 if tid == 3581 else 605)
            assert all(str(s["effectId"]) != "1738" for a in proof["attributes"].values() for s in a["steps"])
            default = proof["attributes"].get("module.eft-2/763")
            if default:
                assert default["origin"] == "declared_dogma_default" and default["value"] == 0
                assert not default["steps"] and not default["dependencies"]
            base = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
            assert l["1909"] > base[1909]  # Independent skill bonuses, not activation.
            steps = {s["effectId"] for a in proof["attributes"].values() for s in a["steps"]}
            skills = {base.get(182), base.get(183)} - {None}
            assert (5433 in steps) == (21718 in skills)
            assert (5437 in steps) == (13278 in skills)
            assert (4802 in steps) == (21718 in skills)
            assert (4803 in steps) == (13278 in skills)
            assert (5460 in steps) == (tid != 3581)
            if state == "online":
                assert not proof["capacitorContributions"] and not proof["sourceReadouts"]
            else:
                assert len(proof["capacitorContributions"]) == 1
                contribution = proof["capacitorContributions"][0]
                assert contribution["effectId"] == 1738 and contribution["state"] == "available"
                assert set(contribution["attributeKeys"]) == {"module.eft-2/6", "module.eft-2/73"}
                for field in ("capacitorPerCycle", "cycleSeconds", "averageDrain"):
                    receipt = proof["sourceReadouts"][f"capacitorContributions/eft-2/{field}"]
                    assert receipt["state"] == "available"
                    assert receipt["value"] == contribution["consumer"][field]
                    assert "RUNTIME_ACTIVATION_AND_DISCRETE_PAYMENT_NOT_INCLUDED" in receipt["excludedSources"]
        print(tid, "genuine legal paired fitted source controls validated")
    if disagreements:
        raise ValueError(f"needs-research: fitted source disagreements (type, state, attribute, Pyfa, legacy): "
                         f"{disagreements}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--reuse-capture", type=Path)
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--db", type=Path, default=ROOT / ".tools/pyfa-venv/eve.db")
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    types, dogma = audit(args)
    if args.capture:
        capture(args, types)
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    pyfa.bootstrap(args.pyfa, False, args.sde)
    validate(dogma, pyfa)


if __name__ == "__main__":
    main()
