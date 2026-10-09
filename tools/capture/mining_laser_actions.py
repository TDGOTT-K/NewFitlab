"""#166 complete pinned bearer audit and genuine fitted mining source controls.

The approved decision covers effect67's source-static boundary, not dynamic template admission.
Nine incomplete dynamic EFT instances remain rejected; no native rolls or reference values are invented.
"""
import argparse
import ast
import contextlib
import hashlib
import io
import math
from pathlib import Path
import subprocess
import sys
import tempfile
import zipfile
import json

from energy_source_audit import require
from warp_disrupt_actions import COMMIT, LEGACY, PYFA_SHA, ROOT, collector, read, save

PUBLISHED = (482, 483, 3651, 5233, 5239, 5245, 12108, 16278, 17482, 17912, 18068,
             21841, 22229, 22921, 22923, 24305, 28748, 28750, 28752, 28754, 37450, 37451,
             37452, 48780, 87562, 90460, 90467, 90474, 90483, 90487, 90493, 90498, 90502, 90524)
UNPUBLISHED = (5231, 5235, 5237, 5241, 5243, 28369, 54658, 74256)
DYNAMIC = (90460, 90467, 90474, 90483, 90487, 90493, 90498, 90502, 90524)
PARAMS = (6, 54, 73, 77, 789, 3153, 3154, 5967, 5969)
SOURCE = "mining-laser-source"


def name(family, state):
    return f"inventory-mining-laser-{family}-{state}"


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    require(hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"], "Pinned SDE identity")
    with zipfile.ZipFile(args.sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        types, groups, dogma, effects, attrs, dynamic = (table(n) for n in
            ("types", "groups", "typeDogma", "dogmaEffects", "dogmaAttributes", "dynamicItemAttributes"))
    uses = sorted(t for t, d in dogma.items()
                  if any(e["effectID"] == 67 for e in d.get("dogmaEffects", [])))
    require(uses == sorted((*PUBLISHED, *UNPUBLISHED)), "Complete 42-bearer set")
    require(tuple(t for t in uses if types[t].get("published")) == PUBLISHED, "34 published bearers")
    require(tuple(t for t in PUBLISHED if types[t].get("isDynamicType")) == DYNAMIC, "Nine dynamic families")
    require(effects[67] == {"_key": 67, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "distribution": 2, "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "guid": "effects.Laser", "isAssistance": False, "isOffensive": False, "isWarpSafe": False,
        "name": "miningLaser", "propulsionChance": False, "published": False,
        "rangeAttributeID": 54, "rangeChance": False}, "Complete effect record")
    for t in uses:
        require(types[t]["groupID"] in (54, 464, 483, 2004)
                and groups[types[t]["groupID"]]["categoryID"] == 7, "Module bearer family")
        require([e for e in dogma[t]["dogmaEffects"] if e["effectID"] == 67] ==
                [{"effectID": 67, "isDefault": True}], "Default mining action")
        print(t, types[t]["name"]["en"], types[t]["groupID"], types[t].get("published"), flush=True)
    archive_path = args.pyfa.parent / "pyfa-v2.68.0.zip"
    require(hashlib.sha256(archive_path.read_bytes()).hexdigest() == PYFA_SHA, "Pinned Pyfa archive")
    with zipfile.ZipFile(archive_path) as archive:
        for e in archive.infolist():
            if not e.is_dir():
                require((args.pyfa / e.filename.removeprefix("Pyfa-2.68.0/")).read_bytes() == archive.read(e),
                        f"Modified upstream source: {e.filename}")
    identities = {}
    for file in ("Dogma/EveFitting.cs", "Dogma/EveStaticUtilityActivation.cs", "MiningModules.cs",
                 "Dogma/EveMiningModules.cs", "Dogma/EveStaticIsolation.cs",
                 "Dogma/OutputContributions.Coverage.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/{file}"])
        identities[file] = hashlib.sha256(source).hexdigest()
    text = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    handlers = {n.name: ast.get_source_segment(text, n) for n in ast.parse(text).body
                if isinstance(n, ast.ClassDef) and n.name in ("Effect67", "Effect1212")}
    require("module.reloadTime = 1000" in handlers["Effect67"], "Actual reload handler")
    require("preAssignItemAttr('specialtyMiningAmount'" in handlers["Effect1212"], "Separate yield write")
    receipt = {"sdeSha256": lock["sha256"], "pyfaArchiveSha256": PYFA_SHA, "legacyCommit": COMMIT,
               "legacySources": identities, "pyfaHandlers": handlers,
               "pyfaSources": {f: hashlib.sha256((args.pyfa / f).read_bytes()).hexdigest()
                               for f in ("eos/effects.py", "eos/gamedata.py", "eos/saveddata/module.py")},
               "effect": effects[67],
               "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in uses},
               "parameters": {str(a): attrs[a] for a in PARAMS},
               "separateCrystalEffect": effects[1212],
               "officialDynamicRules": {str(k): r for k, r in dynamic.items()
                   if any(m["resultingType"] in DYNAMIC for m in r["inputOutputMapping"])},
               "dynamicCaptureLimitation": "EFT lacks source-bound base/mutaplasmid/complete legal rolls; "
                   "rejections are not successful captures or evidence of mutation values; "
                   "whole-effect source-static boundary follows approved decision6072004465"}
    path = ROOT / f"cases/ref/legacy/{SOURCE}/audit.json"
    if args.capture:
        save(path, receipt)
    else:
        require(read(path) == receipt, "Retained audit differs from pinned sources")
    return types, dogma


def controls(types):
    rows = []
    for tid in PUBLISHED:
        if tid in DYNAMIC:
            continue
        group, item = types[tid]["groupID"], types[tid]["name"]["en"]
        hull = ("Endurance" if "Ice" in item and group == 54 else "Venture" if group in (54, 2004)
                else "Prospect" if tid == 18068 else "Retriever")
        rows.append((str(tid), hull, item))
    rows.extend((("strip-crystal", "Retriever",
                  "Modulated Strip Miner II, Simple Asteroid Mining Crystal Type A II"),
                 ("deep-crystal", "Prospect",
                  "Modulated Deep Core Miner II, Mercoxit Asteroid Mining Crystal Type A II")))
    return rows


def proof(original):
    selected = {k for k in original["attributes"] if k.startswith(("module.eft-2/", "charge.eft-2/"))}
    pending = list(selected)
    while pending:
        for key in original["attributes"][pending.pop()]["dependencies"]:
            if key not in selected:
                selected.add(key)
                pending.append(key)
    return {"staticCoverageComplete": original["staticCoverageComplete"],
            "coverage": [e for e in original["coverage"] if e["effectId"] == 67],
            "errors": original["errors"], "warnings": original["warnings"],
            "attributes": {k: original["attributes"][k] for k in sorted(selected)}}


def pyfa_receipts(pyfa, rows, record):
    import eos.db
    for tid in PUBLISHED:
        effect = eos.db.getItem(tid).effects["miningLaser"]
        require(effect.ID == 67 and effect.handler.__qualname__ == "Effect67.handler"
                and effect.isType("active") and effect.activeByDefault, "Actual complete bearer dispatch")
    for family, *_ in rows:
        for state in ("online", "active"):
            cid = name(family, state)
            case = read(ROOT / f"cases/fits/{cid}.json")
            calls = []
            def trace(frame, event, _):
                if event != "call" or frame.f_code.co_name != "handler":
                    return
                effect = frame.f_locals.get("kwargs", {}).get("effect")
                if getattr(effect, "ID", None) == 67:
                    calls.append({"effectId": 67, "handler": effect.handler.__qualname__,
                                  "context": list(frame.f_locals["context"])})
            sys.setprofile(trace)
            try:
                fit, entities, _ = pyfa.parse_fit(case)
                module = entities["high:0"]
                reload_time = module.reloadTime
                action_reload = module._Module__reloadTime
            finally:
                sys.setprofile(None)
            receipt = {"generator": {"tool": "pyfa", "version": "v2.68.0", "data": "3503375",
                                     "sourceArchiveSha256": PYFA_SHA},
                       "input": case, "dispatch": calls, "reloadTime": reload_time,
                       "privateActionReloadTime": action_reload}
            path = ROOT / f"cases/ref/pyfa/{SOURCE}/{cid}.json"
            if record:
                save(path, receipt)
            else:
                require(read(path) == receipt, f"{cid}: actual dispatch/reload changed")


def capture(args, rows, types):
    ids = []
    for family, hull, item in rows:
        for state in ("online", "active"):
            case = {"id": name(family, state), "source": "issue #166 fitted mining source; no extraction",
                    "eft": f"[{hull}, Mining source control]\n{item}", "skills": "all5"}
            if state == "active":
                case["states"] = {"high:0": "active"}
            save(ROOT / f"cases/fits/{case['id']}.json", case)
            ids.extend(("--case", case["id"]))
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *ids]
    require(pyfa.main() == 0, "Missing genuine Pyfa control capture")
    pyfa_receipts(pyfa, rows, True)
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="mining-laser-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", *ids]
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue(), flush=True)
        raw = Path(next(l.removeprefix("Raw capture: ") for l in log.getvalue().splitlines()
                        if l.startswith("Raw capture: ")))
        require(not read(raw / "failures.json"), f"Missing genuine legacy control: {raw}")
        for family, *_ in rows:
            for state in ("online", "active"):
                cid = name(family, state)
                ref = read(Path(tmp) / f"{cid}.json")
                save(ROOT / f"cases/ref/legacy/{cid}.json", ref)
                save(ROOT / f"cases/ref/legacy/{SOURCE}/{cid}.json",
                     {"generator": ref["generator"], "input": read(raw / cid / "fit-all5.json"),
                      "analysis": proof(read(raw / cid / "sde-fit.json"))})
        failures = []
        for tid in DYNAMIC:
            item = types[tid]["name"]["en"]
            try:
                pyfa.parse_fit({"eft": f"[Retriever, Dynamic limitation]\n{item}", "skills": "all5"})
            except ValueError as error:
                reason = str(error)
            else:
                raise ValueError("Dynamic EFT unexpectedly admitted; re-audit capture boundary")
            require(reason == f"Mutated item lacks base type and mutation values: {item}", "Pyfa rejection")
            eft, output = raw / f"dynamic-{tid}.eft", raw / f"dynamic-{tid}.json"
            eft.write_text(f"[Retriever, Dynamic limitation]\n{item}", encoding="utf-8")
            subprocess.run([str(args.legacy_root / ".tools/dotnet/dotnet.exe"),
                str(raw / "build/bin/NEngine.Cli/release/NEngine.Cli.dll"), "sde-eft-import", "--data",
                str(args.legacy_root / "artifacts/sde-mutation-index-002"), "--text", str(eft),
                "--id", f"dynamic-{tid}", "--out", str(output)], check=True)
            rejected = read(output)
            require(any(e["code"] == "EFT_MUTATION_REQUIRED" for e in rejected["issues"]), "Legacy rejection")
            failures.append({"typeId": tid, "pyfaFailure": reason, "legacyRejection": rejected})
        save(ROOT / f"cases/ref/legacy/{SOURCE}/dynamic-limitations.json", failures)
    print("Raw unchanged captures:", raw, flush=True)


def legacy_pair(online, active, active_trace):
    require(online["items"].keys() == active["items"].keys(), "Legacy paired item paths changed")
    for path, attrs in online["items"].items():
        current = active["items"][path]
        require(attrs.keys() <= current.keys(), f"Legacy paired attributes removed: {path}")
        extra = current.keys() - attrs.keys()
        require(not extra or path == "high:0" and extra == {"763"},
                f"Unexpected activation-only read: {path}/{sorted(extra)}")
        if extra:
            t = active_trace["attributes"]["module.eft-2/763"]
            require(t["key"] == "module.eft-2/763" and t["origin"] == "declared_dogma_default"
                    and t["baseValue"] == t["value"] == current["763"] == 0
                    and not t["steps"] and not t["dependencies"], "Unchanged declared default763 read")
        require(all(current[k] == v for k, v in attrs.items()), f"Legacy paired values changed: {path}")
    require(online["stats"] == active["stats"], "Legacy paired statistics changed")


def validate(rows):
    limitations = read(ROOT / f"cases/ref/legacy/{SOURCE}/dynamic-limitations.json")
    require(tuple(r["typeId"] for r in limitations) == DYNAMIC, "Complete explicit dynamic limitations")
    require(all("lacks base type and mutation values" in r["pyfaFailure"] and
                any(e["code"] == "EFT_MUTATION_REQUIRED" for e in r["legacyRejection"]["issues"])
                for r in limitations), "Missing captures must not become successful evidence")
    for family, *_ in rows:
        refs, traces = [], []
        for state in ("online", "active"):
            cid = name(family, state)
            p = read(ROOT / f"cases/ref/pyfa/{cid}.json")
            l = read(ROOT / f"cases/ref/legacy/{cid}.json")
            receipt = read(ROOT / f"cases/ref/pyfa/{SOURCE}/{cid}.json")
            a = read(ROOT / f"cases/ref/legacy/{SOURCE}/{cid}.json")["analysis"]
            require(not p.get("dataMismatch") and not p.get("comparisonExclusions"), "Complete Pyfa control")
            require(a["staticCoverageComplete"] and not a["errors"], "Complete legacy control")
            require(l["generator"]["version"] == COMMIT, "Frozen reference identity")
            require(l["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
                    and p["generator"]["version"] == "v2.68.0" and p["generator"]["data"] == "3503375",
                    "Reference SDE/source provenance")
            require(bool(receipt["dispatch"]) == (state == "active"), "Actual effect67 state dispatch")
            require(all(c["handler"] == "Effect67.handler" and c["context"] == ["module"]
                        for c in receipt["dispatch"]), "Actual handler")
            if state == "active":
                require(receipt["privateActionReloadTime"] == 1000, "Runtime reload metadata preserved")
            require(len(a["coverage"]) == 1 and a["coverage"][0]["status"] ==
                    ("outside_static_projection" if state == "active" else "inactive_state"), "Legacy dispatch")
            steps = {s["effectId"] for v in a["attributes"].values() for s in v["steps"]}
            require(67 not in steps, "Unexpected effect67 static write")
            expected = {"482": {5058, 5139, 391}, "17482": {8223, 8227, 391},
                        "37450": {8210, 8224, 8317, 1190}, "strip-crystal": {1212}, "deep-crystal": {1212}}
            require(expected.get(family, set()) <= steps, f"{cid}: separate bonuses missing")
            for path in ("high:0", "high:0/charge"):
                for aid in p["items"].get(path, {}).keys() & l["items"].get(path, {}).keys():
                    require(math.isclose(p["items"][path][aid], l["items"][path][aid], rel_tol=1e-9),
                            f"New source disagreement {cid}/{path}/{aid}")
            refs.append((p, l))
            traces.append(a)
        require(refs[0][0]["items"] == refs[1][0]["items"] and
                refs[0][0]["stats"] == refs[1][0]["stats"], "Pyfa paired attributes/statistics changed")
        legacy_pair(refs[0][1], refs[1][1], traces[1])
        print("Validated genuine source pair", family, flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    types, _ = audit(args)
    rows = controls(types)
    if args.capture:
        capture(args, rows, types)
    else:
        pyfa = collector("pyfa")
        pyfa.DB = args.db
        pyfa.bootstrap(args.pyfa, False, args.sde)
        pyfa_receipts(pyfa, rows, False)
    validate(rows)


if __name__ == "__main__":
    main()
