"""#187 pinned all-bearer/unchanged-handler audit and legal paired source controls for 6185.

No recipient hull restoration, range application or C8 lifecycle is captured.
"""
import argparse
import ast
import contextlib
import hashlib
import io
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile
import json

from warp_disrupt_actions import COMMIT, LEGACY, PYFA_SHA, ROOT, collector, read, save

PUBLISHED = (3986, 4296, 4299, 27904, 27930, 27932, 27934, 41475)
FIXED = tuple((str(t), "Apostle" if t in (27934, 41475) else
               "Rifter" if t in (4299, 27932) else "Augoror" if t in (4296, 27930) else "Raven", t)
              for t in PUBLISHED) + (("triage", "Apostle", 41475),)
PARAMS = (6, 73, 83, 54, 2044)


def name(family, state):
    return f"inventory-remote-hull-{family}-{state}"


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        types, groups, dogma, effects, dynamic = (table(n) for n in
            ("types", "groups", "typeDogma", "dogmaEffects", "dynamicItemAttributes"))
    assert effects[6185] == {"_key": 6185, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "falloffAttributeID": 2044, "guid": "effects.RemoteHullRepair", "isAssistance": True,
        "isOffensive": False, "isWarpSafe": False, "name": "shipModuleRemoteHullRepairer",
        "propulsionChance": False, "published": False, "rangeAttributeID": 54,
        "rangeChance": False, "resistanceAttributeID": 2116}
    uses = sorted(t for t, d in dogma.items() if any(e["effectID"] == 6185
                  for e in d.get("dogmaEffects", [])))
    assert uses == sorted((*PUBLISHED, 35936))
    print("Complete pinned effect:", effects[6185])
    for tid in uses:
        t, d = types[tid], dogma[tid]
        attrs = {a["attributeID"]: a["value"] for a in d["dogmaAttributes"]}
        published = tid in PUBLISHED
        assert t["published"] == published and not t.get("isDynamicType", False)
        assert (t["groupID"], groups[t["groupID"]]["categoryID"]) == ((585, 7) if published else (1717, 66))
        assert all(a in attrs and attrs[a] > 0 for a in PARAMS)
        assert [e for e in d["dogmaEffects"] if e["effectID"] == 6185] == [
            {"effectID": 6185, "isDefault": True}]
        assert not any(m["resultingType"] == tid for r in dynamic.values() for m in r["inputOutputMapping"])
        print("Bearer:", tid, t["name"]["en"], "published", published, d)
    for eid, effect in effects.items():
        if any(m.get("skillTypeID") in (27902, 27936) or m.get("groupID") == 585
               for m in effect.get("modifierInfo", [])):
            print("Independent source modifier:", eid, effect)
    archive_path = args.pyfa.parent / "pyfa-v2.68.0.zip"
    assert hashlib.sha256(archive_path.read_bytes()).hexdigest() == PYFA_SHA
    with zipfile.ZipFile(archive_path) as archive:
        for entry in archive.infolist():
            if not entry.is_dir():
                assert (args.pyfa / entry.filename.removeprefix("Pyfa-2.68.0/")).read_bytes() == archive.read(entry)
    source = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    handler = next(n for n in ast.parse(source).body if isinstance(n, ast.ClassDef) and n.name == "Effect6185")
    print("Unchanged Pyfa handler:", ast.get_source_segment(source, handler))
    for file in ("EveRepairs.cs", "EveFitting.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
            f"{COMMIT}:src/NEngine.Core/Dogma/{file}"])
        print("Frozen source", file, hashlib.sha256(source).hexdigest())
    return types


def observed(calculate):
    calls = []
    def trace(frame, event, _):
        if event != "call" or frame.f_code.co_name != "handler":
            return
        values = frame.f_locals
        effect = values.get("kwargs", {}).get("effect")
        if getattr(effect, "ID", None) == 6185:
            calls.append({"effectId": effect.ID, "handler": effect.handler.__qualname__,
                          "context": values["context"], "typeId": values["module"].item.ID,
                          "state": int(values["module"].state)})
    sys.setprofile(trace)
    try:
        result = calculate()
    finally:
        sys.setprofile(None)
    return result, calls


def proof(original):
    selected = {k for k in original["attributes"] if k.startswith("module.eft-2/")}
    pending = list(selected)
    while pending:
        for key in original["attributes"][pending.pop()]["dependencies"]:
            if key not in selected:
                selected.add(key)
                pending.append(key)
    return {"staticCoverageComplete": original["staticCoverageComplete"],
            "coverage": [e for e in original["coverage"] if e["effectId"] == 6185],
            "errors": original["errors"], "warnings": original["warnings"], "repairs": original["repairs"],
            "attributes": {k: v for k, v in original["attributes"].items() if k in selected},
            "fittedValues": {k: v["value"] for k, v in original["attributes"].items()
                             if k.startswith(("ship/", "module.eft-2/"))},
            "readouts": {k: v for k, v in original["metricReadouts"]["readings"].items()
                         if k.startswith("repairs/")}}


def capture(args, types, pyfa):
    for family, hull, tid in FIXED:
        for state in ("online", "active"):
            case = {"id": name(family, state), "source": "issue #187 remote hull source; no recipient",
                    "eft": f"[{hull}, Remote hull source]\n{types[tid]['name']['en']}", "skills": "all5"}
            if family == "triage":
                case["eft"] += "\nTriage Module I"
                case["states"] = {"high:1": "active"}
            if state == "active":
                case.setdefault("states", {})["high:0"] = "active"
            save(ROOT / f"cases/fits/{case['id']}.json", case)
    cases = [a for f, _, _ in FIXED for s in ("online", "active") for a in ("--case", name(f, s))]
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *cases]
    assert pyfa.main() == 0
    for family, _, _ in FIXED:
        for state in ("online", "active"):
            case_id = name(family, state)
            case = read(ROOT / f"cases/fits/{case_id}.json")
            (fit, _, _), calls = observed(lambda: pyfa.parse_fit(case))
            pyfa.stats(fit)
            save(ROOT / f"cases/ref/pyfa/remote-hull-source/{case_id}.json",
                 {"generator": {"tool": "pyfa", "version": "v2.68.0", "data": "3503375",
                                "sourceArchiveSha256": PYFA_SHA}, "input": case, "dispatch": calls})
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="remote-hull-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", *cases]
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue())
        raw = Path(next(line.removeprefix("Raw capture: ") for line in log.getvalue().splitlines()
                        if line.startswith("Raw capture: ")))
        assert not read(raw / "failures.json"), f"missing genuine route: {raw}"
        for family, _, _ in FIXED:
            for state in ("online", "active"):
                case_id = name(family, state)
                ref = read(Path(tmp) / f"{case_id}.json")
                save(ROOT / f"cases/ref/legacy/{case_id}.json", ref)
                save(ROOT / f"cases/ref/legacy/remote-hull-source/{case_id}.json",
                     {"generator": ref["generator"], "input": read(raw / case_id / "fit-all5.json"),
                      "analysis": proof(read(raw / case_id / "sde-fit.json"))})
    print("Raw unchanged CLI receipts:", raw)


def validate(pyfa):
    import eos.db
    # The all-bearer audit above retains 35936, an unpublished category66/group1717 type.
    # It is absent from Pyfa's published-item database and outside the S1 inventory's eight references.
    # Neither that missing route nor legacy's category7/group585 binding supplies a verdict for 35936.
    assert eos.db.getItem(35936) is None
    for tid in PUBLISHED:
        effect = eos.db.getItem(tid).effects["shipModuleRemoteHullRepairer"]
        assert effect.ID == 6185 and effect.handler.__qualname__ == "Effect6185.handler"
        print(tid, "actual database handler", effect.handler.__qualname__)
    for family, _, tid in FIXED:
        online_input, active_input = (read(ROOT / f"cases/fits/{name(family, s)}.json")
                                      for s in ("online", "active"))
        assert active_input == dict(online_input, id=name(family, "active"),
                                    states=dict(online_input.get("states", {}), **{"high:0": "active"}))
        pairs, evidence = {s: [] for s in ("pyfa", "legacy")}, []
        for state in ("online", "active"):
            case_id = name(family, state)
            for source in pairs:
                ref = read(ROOT / f"cases/ref/{source}/{case_id}.json")
                assert not ref.get("dataMismatch") and not ref.get("comparisonExclusions")
                assert ref["generator"]["version"] == (COMMIT if source == "legacy" else "v2.68.0")
                assert ref["generator"]["data"] == "3503375"
                pairs[source].append(ref)
            p = read(ROOT / f"cases/ref/pyfa/remote-hull-source/{case_id}.json")
            assert bool(p["dispatch"]) == (state == "active")
            assert p["generator"]["sourceArchiveSha256"] == PYFA_SHA
            assert all(c["handler"] == "Effect6185.handler" and c["context"] == ["module"]
                       and c["typeId"] == tid for c in p["dispatch"])
            l = read(ROOT / f"cases/ref/legacy/remote-hull-source/{case_id}.json")
            a = l["analysis"]
            assert a["staticCoverageComplete"] and not a["errors"] and not a["warnings"]
            assert l["generator"]["version"] == COMMIT
            assert l["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
            assert l["input"]["items"][0]["online"]
            assert l["input"]["items"][0]["active"] == (state == "active")
            assert len(a["coverage"]) == 1 and a["coverage"][0]["status"] == "outside_static_projection"
            assert not any(s["effectId"] == 6185 for v in a["attributes"].values() for s in v["steps"])
            bonuses = {s["effectId"] for v in a["attributes"].values() for s in v["steps"]}
            assert 2979 in bonuses and (tid not in (27934, 41475) or 2980 in bonuses)
            assert family != "triage" or 6581 in bonuses
            for aid in PARAMS:
                assert pairs["pyfa"][-1]["items"]["high:0"][str(aid)] == a["attributes"][
                    f"module.eft-2/{aid}"]["value"], f"source disagreement: {case_id}/{aid}"
            repair = a["repairs"]["eft-2"]
            assert repair["effectId"] == 6185 and repair["active"] == (state == "active")
            assert repair["payload"]["layer"] == "hull" and repair["payload"]["targeting"] == "remote"
            module = pairs["pyfa"][-1]["items"]["high:0"]
            assert repair["payload"]["amount"] == module["83"]
            assert repair["capacitorPerCycle"] == module["6"] and repair["cycleSeconds"] == module["73"] / 1000
            assert repair["remoteRange"]["optimalMeters"] == module["54"]
            assert repair["remoteRange"]["falloffMeters"] == module["2044"]
            left, right = (pairs[s][-1]["items"]["high:0"] for s in ("pyfa", "legacy"))
            assert all(left[k] == right[k] for k in left.keys() & right.keys()), case_id
            evidence.append(a)
        for source, pair in pairs.items():
            assert pair[0]["stats"] == pair[1]["stats"]
            online, active = (r["items"] for r in pair)
            if source == "legacy":
                trace = evidence[1]["attributes"]["module.eft-2/763"]
                assert trace["origin"] == "declared_dogma_default" and trace["value"] == 0
                assert not trace["steps"] and not trace["dependencies"]
                online["high:0"]["763"] = 0
            assert online == active, f"{source}/{family}: source state difference"
        print(family, "genuine paired fitted source attributes/statistics unchanged")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    types = audit(args)
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    if args.capture:
        capture(args, types, pyfa)
    else:
        pyfa.bootstrap(args.pyfa, False, args.sde)
    validate(pyfa)


if __name__ == "__main__":
    main()
