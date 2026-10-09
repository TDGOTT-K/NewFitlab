"""#172: pinned whole-bearer audit and genuine loaded fitted-source controls.

Auto-decision selects Pyfa/SDE falloff, not legacy's synthetic runtime-adapter zero.
Both original source values are retained; no comparison policy or combat answer is generated.
"""
import argparse
import ast
from collections import Counter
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
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
PYFA_SHA = "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
PUBLISHED = (47272, 47273, 47274, *range(47912, 47924), 52236, 52238, 52240, 52915, 92514)
NPC = {4028: 138, 1982: 31, 1665: 11, 1664: 10, 1568: 9, 185: 4, 4569: 3, 4571: 3,
       383: 2, 1667: 2, 4570: 2, 4574: 2, 1666: 1, 4573: 1, 4576: 1, 319: 1}
PARAMS = (6, 51, 54, 64, 158, 160, 2733, 2734)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def save(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, indent=2, allow_nan=False) + "\n", encoding="utf-8")


def name(tid, state):
    return f"inventory-disintegrator-{tid}-{state}"


def collector(tool):
    directory = ROOT / f"tools/capture/{tool}"
    sys.path.insert(0, str(directory))
    spec = importlib.util.spec_from_file_location(f"disintegrator_{tool}", directory / "capture.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        types, groups, dogma, effects, attrs = (table(n) for n in
            ("types", "groups", "typeDogma", "dogmaEffects", "dogmaAttributes"))
    effect = effects[6995]
    assert {k: v for k, v in effect.items() if k != "description"} == {
        "_key": 6995, "disallowAutoRepeat": False, "dischargeAttributeID": 6, "distribution": 2,
        "durationAttributeID": 51, "effectCategoryID": 2, "electronicChance": False,
        "guid": "effects.TriglavianBeam,effects.AttackMode", "isAssistance": False, "isOffensive": True,
        "isWarpSafe": False, "name": "targetDisintegratorAttack", "propulsionChance": False,
        "published": False, "rangeAttributeID": 54, "rangeChance": False, "trackingSpeedAttributeID": 160}
    bearers = [t for t, d in dogma.items() if any(e["effectID"] == 6995 for e in d.get("dogmaEffects", []))]
    assert len(bearers) == 241
    assert tuple(sorted(t for t in bearers if types[t].get("published"))) == PUBLISHED
    unpublished = [t for t in bearers if not types[t].get("published")]
    assert Counter(types[t]["groupID"] for t in unpublished) == NPC
    assert all(groups[types[t]["groupID"]]["categoryID"] == 11 for t in unpublished)
    sizes = Counter()
    for tid in PUBLISHED:
        values = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert types[tid]["groupID"] == 1986 and groups[1986]["categoryID"] == 7
        assert [e for e in dogma[tid]["dogmaEffects"] if e["effectID"] == 6995] == [
            {"effectID": 6995, "isDefault": True}]
        assert 158 not in values and all(a in values for a in PARAMS if a != 158)
        size = values[128]
        sizes[size] += 1
        hull = {1: 47269, 2: 47270, 3: 47271, 4: 52907}[size]
        assert values[1302] == hull
        print("Published bearer", tid, types[tid]["name"]["en"], "size", size, "hull", hull)
    assert sizes == {1: 6, 2: 6, 3: 6, 4: 2}
    assert (attrs[158]["name"], attrs[158]["defaultValue"], attrs[158]["unitID"], attrs[158]["stackable"]) == (
        "falloff", 1, 1, False)
    print("Complete effect", json.dumps(effect), "unpublished NPC families", NPC,
          "falloff", json.dumps(attrs[158], ensure_ascii=True))
    for eid, row in effects.items():
        modifiers = [m for m in row.get("modifierInfo", []) if m.get("modifiedAttributeID") in PARAMS
                     and (m.get("groupID") == 1986 or m.get("skillTypeID") in (3300, 47867, 47868, 47869, 52908))]
        if modifiers:
            print("Independent source effect", eid, modifiers)
    archive_path = args.pyfa.parent / "pyfa-v2.68.0.zip"
    assert hashlib.sha256(archive_path.read_bytes()).hexdigest() == PYFA_SHA
    with zipfile.ZipFile(archive_path) as archive:
        for entry in archive.infolist():
            if not entry.is_dir():
                relative = entry.filename.removeprefix("Pyfa-2.68.0/")
                assert (args.pyfa / relative).read_bytes() == archive.read(entry)
    source = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    for node in ast.parse(source).body:
        if isinstance(node, ast.ClassDef) and node.name in ("Effect6995", "Effect298"):
            print(ast.get_source_segment(source, node))
    for file in ("EveEntropic.cs", "EveFitting.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/Dogma/{file}"]).decode("utf-8-sig")
        if file == "EveEntropic.cs":
            assert 'module.Attributes.Add(158,new(0,"native_entropic_hard_optimal_range"))' in source
            print(source)
        else:
            assert "EveEntropic.Validate(graph,item,effect,reference.GetProperty" in source
            print("Frozen EveFitting SHA256", hashlib.sha256(source.encode()).hexdigest())
    return types, dogma


def capture(args, types, dogma):
    for tid in PUBLISHED:
        values = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        hull = types[int(values[1302])]["name"]["en"]
        size = {1: "S", 2: "M", 3: "L", 4: "XL"}[values[128]]
        module = types[tid]["name"]["en"]
        charge = f"Occult {size}" if module.endswith(" II") else f"Baryon Exotic Plasma {size}"
        for state in ("online", "active"):
            case = {"id": name(tid, state), "source": "issue #172 genuine loaded fitted-source control",
                    "eft": f"[{hull}, Disintegrator source control]\n{module}, {charge}", "skills": "all5"}
            if state == "active":
                case["states"] = {"high:0": "active"}
            save(ROOT / f"cases/fits/{name(tid, state)}.json", case)
    cases = [a for t in PUBLISHED for s in ("online", "active") for a in ("--case", name(t, s))]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *cases]
    assert pyfa.main() == 0
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="disintegrator-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", *cases]
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue())
        raw = Path(next(line.removeprefix("Raw capture: ") for line in log.getvalue().splitlines()
                        if line.startswith("Raw capture: ")))
        assert not read(raw / "failures.json"), f"missing genuine route: {raw}"
        for tid in PUBLISHED:
            for state in ("online", "active"):
                case_id = name(tid, state)
                ref = read(Path(tmp) / f"{case_id}.json")
                save(ROOT / f"cases/ref/legacy/{case_id}.json", ref)
                original = read(raw / case_id / "sde-fit.json")
                pending = [f"module.eft-2/{a}" for a in (*PARAMS, 763)
                           if f"module.eft-2/{a}" in original["attributes"]]
                traces = {}
                while pending:
                    key = pending.pop()
                    if key in traces:
                        continue
                    trace = original["attributes"][key]
                    traces[key] = trace
                    pending.extend(trace["dependencies"])
                proof = {"generator": ref["generator"], "input": read(raw / case_id / "fit-all5.json"),
                         "coverage": [e for e in original["coverage"] if e["effectId"] == 6995],
                         "errors": original["errors"], "warnings": original["warnings"],
                         "weapon": original["weapons"]["eft-2"], "attributes": dict(sorted(traces.items()))}
                save(ROOT / f"cases/ref/legacy/disintegrator-source/{case_id}.json", proof)
        print("Raw source receipts:", raw)
    return pyfa


def validate(pyfa, args, record=False):
    import eos.db
    from eos.effects import Effect6995
    for tid in PUBLISHED:
        effect = eos.db.getItem(tid).effects["targetDisintegratorAttack"]
        assert effect.ID == 6995 and effect.isType("active") and effect.dealsDamage
        assert effect.handler is Effect6995.handler
        online, active = [read(ROOT / f"cases/fits/{name(tid, s)}.json") for s in ("online", "active")]
        assert "states" not in online
        assert active == dict(online, id=name(tid, "active"), states={"high:0": "active"})
        refs = {}
        for source in ("pyfa", "legacy"):
            refs[source] = [read(ROOT / f"cases/ref/{source}/{name(tid, s)}.json") for s in ("online", "active")]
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
        for state_index, state in enumerate(("online", "active")):
            for path in ("high:0", "high:0/charge"):
                p, l = [refs[s][state_index]["items"][path] for s in ("pyfa", "legacy")]
                differences = {k for k in p.keys() & l.keys() if not math.isclose(p[k], l[k], rel_tol=1e-9)}
                assert differences == ({"158"} if path == "high:0" else set())
            assert refs["pyfa"][state_index]["items"]["high:0"]["158"] == 1.25
            assert refs["legacy"][state_index]["items"]["high:0"]["158"] == 0
            calls = []

            def trace(frame, event, arg):
                if event == "call" and frame.f_code is Effect6995.handler.__code__:
                    calls.append(list(frame.f_locals["context"]))

            sys.setprofile(trace)
            try:
                fit, paths, _ = pyfa.parse_fit((online, active)[state_index])
            finally:
                sys.setprofile(None)
            assert len(fit.modules) == 1 and paths["high:0"].item.ID == tid
            assert len(calls) == state_index and all("projected" not in c for c in calls)
            assert paths["high:0"].getModifiedItemAttr("falloff") == 1.25
            if state_index:
                # The public getter prefers the dogma default over the handler's stored metadata.
                assert paths["high:0"]._Module__reloadTime == 1000
            receipt = {"case": name(tid, state), "typeId": tid, "state": state,
                       "handler": "Effect6995.handler", "contexts": calls, "sourceArchiveSha256": PYFA_SHA,
                       "generator": refs["pyfa"][state_index]["generator"], "falloff": 1.25,
                       "handlerReloadTimeMilliseconds": paths["high:0"]._Module__reloadTime,
                       "reloadTimeMilliseconds": paths["high:0"].reloadTime}
            destination = ROOT / f"cases/ref/pyfa/disintegrator-source/{name(tid, state)}.json"
            if record:
                save(destination, receipt)
            else:
                assert read(destination) == receipt
            proof = read(ROOT / f"cases/ref/legacy/disintegrator-source/{name(tid, state)}.json")
            assert proof["generator"] == refs["legacy"][state_index]["generator"]
            assert proof["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
            assert not proof["errors"] and not proof["warnings"]
            assert len(proof["coverage"]) == 1 and proof["coverage"][0]["status"] == "outside_static_projection"
            module = proof["input"]["items"][0]
            assert module["typeId"] == tid and module["online"] and module["active"] == bool(state_index)
            assert module["chargeTypeId"] and not module["overheated"] and module["mutation"] is None
            falloff = proof["attributes"]["module.eft-2/158"]
            assert falloff["origin"] == "native_entropic_hard_optimal_range"
            assert falloff["baseValue"] == falloff["value"] == 0
            assert {s["effectId"] for s in falloff["steps"]} == {298}
            for a in PARAMS:
                actual = proof["attributes"][f"module.eft-2/{a}"]
                assert actual["value"] == refs["legacy"][state_index]["items"]["high:0"][str(a)]
            assert not any(s["effectId"] == 6995 for a in proof["attributes"].values() for s in a["steps"])
            default = proof["attributes"].get("module.eft-2/763")
            if default:
                assert default["origin"] == "declared_dogma_default" and default["value"] == 0
                assert not default["steps"] and not default["dependencies"]
        print(tid, "genuine paired controls: source agreement except legacy synthetic falloff zero")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--db", type=Path, default=ROOT / ".tools/pyfa-venv/eve.db")
    parser.add_argument("--legacy-root", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    args = parser.parse_args()
    types, dogma = audit(args)
    if args.capture:
        pyfa = capture(args, types, dogma)
    else:
        pyfa = collector("pyfa")
        pyfa.DB = args.db
        pyfa.bootstrap(args.pyfa, False, args.sde)
    validate(pyfa, args, record=args.capture)


if __name__ == "__main__":
    main()
