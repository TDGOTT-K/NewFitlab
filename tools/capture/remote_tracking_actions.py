"""#189 pinned whole-bearer audit and genuine paired fitted-source controls for effect6428.

Recipient tracking/range application is separate; answers come from unchanged reference engines.
--validate verifies retained receipts without rewriting reference values.
"""
import argparse
import ast
import hashlib
import json
import math
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[2]
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
PYFA_SHA = "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
PARAMETERS = (6, 73, 54, 2044, 349, 351, 767)
PUBLISHED = (2103, 2104, 5339, 5340, 5342, 14240, 15967, 22937)
FAMILIES = tuple((str(t), "Rifter", t, "") for t in PUBLISHED) + (
    ("optimal", "Rifter", 2104, ", Optimal Range Script"),
    ("tracking", "Rifter", 2104, ", Tracking Speed Script"),
    ("scimitar", "Scimitar", 2104, ", Optimal Range Script"),
    ("oneiros", "Oneiros", 2104, ", Tracking Speed Script"),
)


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def case_id(family, state):
    return f"inventory-remote-tracking-{family}-{state}"


def evidence(sde, pyfa, legacy):
    lock = read(ROOT / "data/source-lock.json")
    if hashlib.sha256(sde.read_bytes()).hexdigest() != lock["sha256"]:
        raise ValueError("Complete SDE SHA256 differs from source lock")
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        types, groups, dogma, effects, attrs = map(table,
            ("types", "groups", "typeDogma", "dogmaEffects", "dogmaAttributes"))
    row = effects[6428]
    bindings = {k: v for k, v in row.items() if k.endswith("AttributeID")}
    if (bindings != dict(dischargeAttributeID=6, durationAttributeID=73, rangeAttributeID=54,
                         falloffAttributeID=2044, resistanceAttributeID=2135)
            or row["effectCategoryID"] != 2 or row["distribution"] != 1 or not row["isAssistance"]
            or row["isOffensive"] or row.get("modifierInfo") or any("expression" in k.lower() for k in row)):
        raise ValueError("Complete effect6428 record changed")
    bearers = {t: d for t, d in dogma.items()
               if any(e["effectID"] == 6428 for e in d.get("dogmaEffects", []))}
    if set(bearers) != set(PUBLISHED) | {5341, 22935}:
        raise ValueError("Whole bearer set changed")
    for t, d in bearers.items():
        values = {a["attributeID"]: a["value"] for a in d["dogmaAttributes"]}
        if (types[t]["groupID"] != 209 or groups[209]["categoryID"] != 7
                or bool(types[t].get("published")) != (t in PUBLISHED) or values[182] != 3433
                or d["dogmaEffects"] != [{"effectID": e, "isDefault": e == 6428}
                                          for e in (13, 16, 5754, 6428)]
                or any(a not in values for a in PARAMETERS if a != 2044 or t in PUBLISHED)):
            raise ValueError(f"{t}: bearer family or signature changed")
        print("Bearer", t, types[t]["name"]["en"], types[t].get("published"), values)
    print("Complete effect", row)
    for a in (*PARAMETERS, 2135):
        print("Parameter", a, attrs[a]["name"], attrs[a].get("unitID"), attrs[a]["defaultValue"])
    for e, r in effects.items():
        modifiers = [m for m in r.get("modifierInfo", []) if m.get("modifiedAttributeID") in PARAMETERS
                     and (m.get("groupID") == 209 or m.get("skillTypeID") == 3433)]
        if modifiers or e in (3599, 3600, 3686, 5754):
            users = [(t, types[t]["name"]["en"], types[t].get("published")) for t, d in dogma.items()
                     if any(x["effectID"] == e for x in d.get("dogmaEffects", []))]
            print("Separate source effect", e, r, "bearers", users)
    source_zip = pyfa.parent / "pyfa-v2.68.0.zip"
    if hashlib.sha256(source_zip.read_bytes()).hexdigest() != PYFA_SHA:
        raise ValueError("Pyfa source archive differs from pinned v2.68.0")
    with zipfile.ZipFile(source_zip) as archive:
        for entry in archive.infolist():
            if entry.filename.endswith(".py"):
                relative = entry.filename.split("/", 1)[1]
                if (pyfa / relative).read_bytes() != archive.read(entry):
                    raise ValueError(f"Modified upstream source: {relative}")
    source = (pyfa / "eos/effects.py").read_text(encoding="utf-8")
    for node in ast.parse(source).body:
        if isinstance(node, ast.ClassDef) and node.name in (
                "Effect6428", "Effect3599", "Effect3600", "Effect3686", "Effect5754", "Effect1360",
                "Effect1445", "Effect1449", "Effect2489", "Effect2490", "Effect3568", "Effect3569",
                "Effect3570", "Effect3571", "Effect4576", "Effect4577"):
            print(ast.get_source_segment(source, node))
    for name in ("EveRemoteTracking.cs", "EveStaticUtilityActivation.cs", "EveTrackingScripts.cs",
                 "EveScriptGraph.cs", "EveRemoteTrackingInteraction.cs", "EveFitting.cs"):
        result = subprocess.run(["git", "-C", str(legacy), "show",
                                 f"{COMMIT}:src/NEngine.Core/Dogma/{name}"], check=True,
                                capture_output=True, text=True, encoding="utf-8")
        if name == "EveFitting.cs":
            lines = result.stdout.splitlines()
            start = next(i for i, line in enumerate(lines) if "EveStaticUtilityActivation.Recognized(eid)" in line)
            print("\n".join(lines[start:start + 8]))
        else:
            print(result.stdout)
    return {t: types[t]["name"]["en"] for t in PUBLISHED}


def inputs(names):
    for family, hull, t, extra in FAMILIES:
        for state in ("online", "active"):
            name = case_id(family, state)
            case = {"id": name, "source": "issue #189 effect6428 genuine paired static source control",
                    "eft": f"[{hull}, Remote tracking static control]\n{names[t]}{extra}", "skills": "all5"}
            if state == "active":
                case["states"] = {"med:0": "active"}
            (ROOT / f"cases/fits/{name}.json").write_text(json.dumps(case, indent=2) + "\n", encoding="utf-8")


def pyfa_receipts(pyfa, sde, record=False):
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    import capture
    capture.bootstrap(pyfa, False, sde)
    import eos.db
    from eos.effects import Effect6428
    from eos.gamedata import AttributeInfo
    names = {a.ID: a.name for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    for family, _, t, _ in FAMILIES:
        for state in ("online", "active"):
            calls = []

            def trace(frame, event, arg):
                if event == "call" and frame.f_code is Effect6428.handler.__code__:
                    calls.append(tuple(frame.f_locals["context"]))

            sys.setprofile(trace)
            try:
                fit, paths, _ = capture.parse_fit(read(ROOT / f"cases/fits/{case_id(family, state)}.json"))
            finally:
                sys.setprofile(None)
            if (len(fit.modules) != 1 or paths["med:0"].item.ID != t
                    or len(calls) != int(state == "active") or any("projected" in c for c in calls)):
                raise ValueError(f"{family}/{state}: missing genuine fitted-source dispatch {calls}")
            ref = read(ROOT / f"cases/ref/pyfa/{case_id(family, state)}.json")
            if any(paths["med:0"].getModifiedItemAttr(names[a]) != ref["items"]["med:0"][str(a)]
                   for a in PARAMETERS):
                raise ValueError("Actual source readout differs from captured values")
            receipt = {"case": case_id(family, state), "typeId": paths["med:0"].item.ID,
                       "state": state, "handler": "Effect6428.handler", "contexts": [list(c) for c in calls],
                       "generator": ref["generator"], "sourceArchiveSha256": PYFA_SHA,
                       "sourceSha256": read(ROOT / "data/source-lock.json")["sha256"],
                       "parameters": {str(a): paths["med:0"].getModifiedItemAttr(names[a]) for a in PARAMETERS}}
            destination = ROOT / "cases/ref/pyfa/remote-tracking-source" / (case_id(family, state) + ".json")
            if record:
                destination.parent.mkdir(exist_ok=True)
                destination.write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")
            elif read(destination) != receipt:
                raise ValueError("Retained Pyfa dispatch receipt differs from actual handler invocation")
            print("Actual Pyfa dispatch", family, state, calls)


def validate(raw):
    tolerance = read(ROOT / "cases/tolerance.json")
    manifest = read(raw / "capture.json")
    generator = manifest["generator"]
    if manifest["failures"] or generator["sourceSha256"] != read(ROOT / "data/source-lock.json")["sha256"]:
        raise ValueError("Missing captures or legacy SDE provenance differs")
    dll = raw / "build/bin/NEngine.Cli/release/NEngine.Core.dll"
    if dll.is_file() and hashlib.sha256(dll.read_bytes()).hexdigest() != generator["coreDllSha256"]:
        raise ValueError("Actual frozen DLL differs from retained capture generator")
    for family, _, t, extra in FAMILIES:
        online = read(ROOT / f"cases/fits/{case_id(family, 'online')}.json")
        active = read(ROOT / f"cases/fits/{case_id(family, 'active')}.json")
        if ("states" in online or online["skills"] != "all5"
                or active != dict(online, id=case_id(family, "active"), states={"med:0": "active"})):
            raise ValueError("Controls are not an identical-fit state pair")
        refs = {}
        for source in ("pyfa", "legacy"):
            refs[source] = [read(ROOT / f"cases/ref/{source}/{case_id(family, s)}.json")
                            for s in ("online", "active")]
            for state, ref in zip(("online", "active"), refs[source]):
                g = ref["generator"]
                if (g["tool"] != source or g["data"] != "3503375"
                        or g["version"] != ("v2.68.0" if source == "pyfa" else COMMIT)
                        or ref["case"] != case_id(family, state) or ref.get("dataMismatch")
                        or ref.get("comparisonExclusions") or (source == "legacy" and g != generator)):
                    raise ValueError("Capture provenance, drift or exclusion differs")
            pair = refs[source]
            items = [dict(r["items"]) for r in pair]
            if source == "legacy":
                # Activation admission additionally reads the declared maxGroupActive default; it writes nothing.
                before, after = (i["med:0"] for i in items)
                if "763" in before or after.get("763") != 0:
                    raise ValueError("Unexpected activation-only read")
                actual = read(raw / case_id(family, "active") / "sde-fit.json")
                trace = actual["attributes"]["module.eft-2/763"]
                if (trace["origin"] != "declared_dogma_default" or trace["baseValue"] != 0
                        or trace["value"] != 0 or trace["dependencies"] or trace["steps"]):
                    raise ValueError("Activation-only read has a source transformation")
                items[1]["med:0"] = {k: v for k, v in after.items() if k != "763"}
            if items[0] != items[1] or pair[0]["stats"] != pair[1]["stats"]:
                raise ValueError(f"{source}/{family}: activation changed fitted static values")
        for a in PARAMETERS:
            values = [refs[s][0]["items"]["med:0"][str(a)] for s in ("pyfa", "legacy")]
            relative = tolerance.get("overrides", {}).get(str(a), {}).get("rel", tolerance["default"])
            if not math.isclose(*values, rel_tol=relative, abs_tol=0):
                raise ValueError(f"{family}/{a}: source disagreement {values}")
        for state in ("online", "active"):
            receipt = read(raw / case_id(family, state) / "sde-fit.json")
            native = read(raw / case_id(family, state) / "fit-all5.json")
            module = native["items"][0]
            if (receipt["errors"] or receipt["warnings"] or module["id"] != "eft-2" or module["typeId"] != t
                    or not module["online"] or module["active"] != (state == "active")
                    or module["overheated"] or module["mutation"] is not None
                    or module["chargeTypeId"] != (28999 if "Optimal" in extra else 29001 if extra else None)):
                raise ValueError(f"{family}/{state}: rejected or rebound source")
            coverage = [c for c in receipt["coverage"] if c["effectId"] == 6428]
            if (not receipt["staticCoverageComplete"] or len(coverage) != 1
                    or coverage[0]["status"] != ("outside_static_projection" if state == "active"
                                                  else "inactive_state")
                    or (state == "active" and "static-utility-activation-v7" not in coverage[0]["reason"])):
                raise ValueError(f"{family}/{state}: missing genuine legacy dispatch")
            consumers = [c for c in receipt["capacitorContributions"] if c["effectId"] == 6428]
            if len(consumers) != int(state == "active"):
                raise ValueError("Actual activation readout missing")
            source = refs["legacy"][int(state == "active")]["items"]["med:0"]
            if consumers and (consumers[0]["state"] != "available"
                              or consumers[0]["consumer"]["capacitorPerCycle"] != source["6"]
                              or consumers[0]["consumer"]["cycleSeconds"] != source["73"] / 1000):
                raise ValueError("Activation readout does not read final source parameters")
            for a in PARAMETERS:
                trace = receipt["attributes"][f"module.eft-2/{a}"]
                ids = {s["effectId"] for s in trace["steps"]}
                expected = {1360} if a == 6 else {1445} if a == 54 else {1449} if a == 2044 else set()
                if extra and a in (349, 351, 767):
                    expected.add({349: 3686, 351: 3600, 767: 3599}[a])
                if family in ("scimitar", "oneiros"):
                    expected |= ({2489 if family == "scimitar" else 2490} if a == 2044 else
                                 {3568 if family == "scimitar" else 3569} if a == 351 else
                                 {3571 if family == "scimitar" else 3570} if a == 767 else
                                 {4576 if family == "scimitar" else 4577} if a == 349 else set())
                if trace["value"] != source[str(a)] or 6428 in ids or not expected <= ids:
                    raise ValueError(f"{family}/{a}: source write evidence differs {ids}, expected {expected}")
                print("Actual legacy source writes", family, state, a, sorted(ids))
        print("Paired controls agree", family)


def record_raw(raw):
    dest = ROOT / "cases/ref/legacy/remote-tracking-source"
    if raw.resolve() == dest.resolve():
        return
    dest.mkdir(exist_ok=True)
    shutil.copyfile(raw / "capture.json", dest / "capture.json")
    for family, _, _, _ in FAMILIES:
        for state in ("online", "active"):
            name = case_id(family, state)
            (dest / name).mkdir(exist_ok=True)
            for file in ("source.eft", "sde-eft-import.json", "fit-all5.json"):
                shutil.copyfile(raw / name / file, dest / name / file)
            receipt = read(raw / name / "sde-fit.json")
            pending = [f"module.eft-2/{a}" for a in (*PARAMETERS, 763)
                       if f"module.eft-2/{a}" in receipt["attributes"]]
            traces = {}
            while pending:
                key = pending.pop()
                if key in traces:
                    continue
                trace = receipt["attributes"][key]
                traces[key] = trace
                pending.extend(trace["dependencies"])
            ids = {key.rsplit("/", 1)[0] for key in traces}
            selected = {k: receipt[k] for k in ("buildNumber", "sourceSha256", "fitHash", "staticCoverageComplete",
                                               "errors", "warnings", "capacitorContributions")}
            selected["coverage"] = [c for c in receipt["coverage"] if c["sourceId"] in ids]
            selected["attributes"] = {k: traces[k] for k in sorted(traces)}
            (dest / name / "sde-fit.json").write_text(json.dumps(selected, indent=2) + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--sde", type=Path,
                        default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--legacy-root", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--legacy-raw", type=Path)
    parser.add_argument("--record-raw", action="store_true", help="Retain verified actual source receipts")
    args = parser.parse_args()
    names = evidence(args.sde, args.pyfa, args.legacy_root)
    raw = args.legacy_raw or ROOT / "cases/ref/legacy/remote-tracking-source"
    if not args.validate:
        inputs(names)
        cases = [a for f, _, _, _ in FAMILIES for s in ("online", "active") for a in ("--case", case_id(f, s))]
        flags = ["--warp-speed", "--cargo-capacity", "--lock-times"]
        subprocess.run([sys.executable, str(ROOT / "tools/capture/pyfa/capture.py"),
                        "--pyfa", str(args.pyfa), "--sde", str(args.sde), *flags, *cases], check=True)
        with tempfile.TemporaryDirectory(prefix="remote-tracking-", dir=ROOT / ".cache") as output:
            result = subprocess.run([sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                                     "--legacy-root", str(args.legacy_root), "--output", output,
                                     "--workers", "2", *flags, *cases], capture_output=True,
                                    text=True, encoding="utf-8", env=dict(os.environ, PYTHONIOENCODING="utf-8"))
            print(result.stdout)
            if result.returncode:
                raise ValueError("Missing genuine legacy capture: " + result.stderr + result.stdout)
            raw = Path(next(l.removeprefix("Raw capture: ") for l in result.stdout.splitlines()
                            if l.startswith("Raw capture: ")))
            for f, _, _, _ in FAMILIES:
                for s in ("online", "active"):
                    name = case_id(f, s) + ".json"
                    shutil.copyfile(Path(output) / name, ROOT / "cases/ref/legacy" / name)
    pyfa_receipts(args.pyfa, args.sde, record=not args.validate or args.record_raw)
    validate(raw)
    if not args.validate or args.record_raw:
        record_raw(raw)


if __name__ == "__main__":
    main()
