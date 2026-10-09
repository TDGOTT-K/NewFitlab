"""Audit effect 6470 and capture genuine fitted ship controls.

Starbase ECM batteries remain an explicit reference boundary: the pinned Pyfa and
legacy fit APIs reject category 23, so this tool never fabricates battery captures.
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
LEGACY_COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
PYFA_SHA256 = "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
SHIP_CONTROLS = (2575, 2559, 2563, 2571, 2567)
BATTERIES = (17174, 17175, 17176, 17177, 27574, 27576, 27577, 27579, 27580, 27582, 27583, 27585)
PARAMETERS = (6, 73, 54, 2044, 238, 239, 240, 241)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def case_id(state):
    return f"inventory-remote-ecm-ship-{state}"


def evidence(sde, pyfa, legacy):
    lock = read(ROOT / "data/source-lock.json")
    if hashlib.sha256(sde.read_bytes()).hexdigest() != lock["sha256"]:
        raise ValueError("SDE fingerprint differs from source lock")
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, dogma, groups, attrs = [table(name) for name in
                                                ("dogmaEffects", "types", "typeDogma", "groups", "dogmaAttributes")]
    expected = {"_key": 6470, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
                "distribution": 1, "durationAttributeID": 73, "effectCategoryID": 2,
                "electronicChance": False, "falloffAttributeID": 2044,
                "guid": "effects.ElectronicAttributeModifyTarget", "isAssistance": False,
                "isOffensive": True, "isWarpSafe": False, "name": "remoteECMFalloff",
                "propulsionChance": False, "published": False, "rangeAttributeID": 54,
                "rangeChance": False, "resistanceAttributeID": 2253}
    if effects[6470] != expected or effects[6470].get("modifierInfo"):
        raise ValueError("Complete effect 6470 record differs from audited SDE")
    bearers = {t: d for t, d in dogma.items()
               if any(e["effectID"] == 6470 for e in d.get("dogmaEffects", []))}
    published_ship = [t for t, d in bearers.items() if types[t].get("published")
                      and types[t]["groupID"] == 201]
    published_batteries = [t for t, d in bearers.items() if types[t].get("published")
                           and types[t]["groupID"] == 439]
    unpublished_ship = [t for t, d in bearers.items() if not types[t].get("published")]
    if (len(bearers) != 60 or len(published_ship) != 43 or set(published_batteries) != set(BATTERIES)
            or len(unpublished_ship) != 5 or set(SHIP_CONTROLS) - set(published_ship)):
        raise ValueError("Complete 6470 bearer inventory changed")
    for t, d in bearers.items():
        row = types[t]
        category = groups[row["groupID"]]["categoryID"]
        expected_effects = ([13, 16, 3182, 6470] if row["groupID"] == 201
                            else [901, 1022, 1023, 6470])
        if (category not in (7, 23) or d["dogmaEffects"] !=
                [{"effectID": e, "isDefault": e == 6470} for e in expected_effects]):
            raise ValueError(f"6470 bearer lifecycle changed: {t}")
        values = {a["attributeID"]: a["value"] for a in d.get("dogmaAttributes", [])}
        if row.get("published") and (any(a not in values for a in PARAMETERS[1:])
                                      or (row["groupID"] == 201 and 6 not in values)):
            raise ValueError(f"6470 source parameters changed: {t}")
        if row["groupID"] == 439 and 6 in values:
            raise ValueError(f"battery unexpectedly declares activation cost: {t}")
    for attr_id in PARAMETERS + (2253,):
        print("Parameter", attr_id, attrs[attr_id]["name"], attrs[attr_id].get("unitID"),
              attrs[attr_id].get("defaultValue"))
    source_modifiers = []
    for eid, effect in effects.items():
        modifiers = [m for m in effect.get("modifierInfo", [])
                     if m.get("modifiedAttributeID") in PARAMETERS
                     and (m.get("groupID") == 201 or m.get("skillTypeID") == 3427)]
        if modifiers:
            source_modifiers.append(eid)
            print("Separate source effect", eid, effect["name"], modifiers)
    if 6470 in source_modifiers or not source_modifiers:
        raise ValueError("6470 must remain separate from generic source modifiers")
    archive_path = pyfa.parent / "pyfa-v2.68.0.zip"
    if hashlib.sha256(archive_path.read_bytes()).hexdigest() != PYFA_SHA256:
        raise ValueError("Pyfa archive is not pinned v2.68.0")
    with zipfile.ZipFile(archive_path) as archive:
        for entry in archive.infolist():
            if entry.is_dir() or not entry.filename.endswith(".py"):
                continue
            relative = entry.filename.split("/", 1)[1]
            if (pyfa / relative).read_bytes() != archive.read(entry):
                raise ValueError(f"Modified Pyfa source: {relative}")
    source = (pyfa / "eos/effects.py").read_text(encoding="utf-8")
    node = next(node for node in ast.parse(source).body
                if isinstance(node, ast.ClassDef) and node.name == "Effect6470")
    handler = ast.get_source_segment(source, node)
    if "if 'projected' not in context" not in handler or "fit.addProjectedEcm" not in handler:
        raise ValueError("Pinned Pyfa Effect6470 handler no longer has projected-only recipient behavior")
    legacy_source = subprocess.run(["git", "-C", str(legacy), "show",
                                    f"{LEGACY_COMMIT}:src/NEngine.Core/Dogma/EveEcm.cs"],
                                   check=True, capture_output=True, text=True,
                                   encoding="utf-8").stdout
    if "Recognized(int id)=>id==6470" not in legacy_source or "FullCombatSupported=>false" not in legacy_source:
        raise ValueError("Pinned legacy EveEcm boundary changed")
    print("Complete 6470 audit: 43 published ship modules, 12 published batteries, 5 unpublished modules")
    print(handler)
    return {t: types[t]["name"]["en"] for t in SHIP_CONTROLS}


def inputs(names):
    eft = "[Blackbird, ECM source audit]\n" + "\n".join(names[t] for t in SHIP_CONTROLS)
    eft += "\nSignal Distortion Amplifier II\nMedium Particle Dispersion Augmentor I\n"
    eft += "Medium Particle Dispersion Projector I\n"
    for state in ("online", "active"):
        value = {"id": case_id(state), "source": "issue #155 effect6470 genuine paired ship control",
                 "eft": eft, "skills": "all5"}
        if state == "active":
            value["states"] = {f"med:{i}": "active" for i in range(5)}
        (ROOT / "cases/fits" / (case_id(state) + ".json")).write_text(
            json.dumps(value, indent=2) + "\n", encoding="utf-8")


def pyfa_receipts(pyfa, sde):
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    import capture
    capture.bootstrap(pyfa, False, sde)
    import eos.db
    from eos.effects import Effect6470
    from eos.gamedata import AttributeInfo
    names = {a.ID: a.name for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    for state in ("online", "active"):
        calls = []

        def trace(frame, event, arg):
            if event == "call" and frame.f_code is Effect6470.handler.__code__:
                calls.append((frame.f_locals["module"].item.ID, tuple(frame.f_locals["context"])))

        sys.setprofile(trace)
        try:
            fit, paths, _ = capture.parse_fit(read(ROOT / "cases/fits" / (case_id(state) + ".json")))
        finally:
            sys.setprofile(None)
        expected_calls = sorted((tid, ("module",)) for tid in SHIP_CONTROLS) if state == "active" else []
        if len(fit.modules) != 8 or sorted(calls) != expected_calls:
            raise ValueError(f"{state}: missing genuine fitted Effect6470 dispatch {calls}")
        reference = read(ROOT / "cases/ref/pyfa" / (case_id(state) + ".json"))
        for i, tid in enumerate(SHIP_CONTROLS):
            path = f"med:{i}"
            fresh = {str(a): paths[path].getModifiedItemAttr(names[a]) for a in PARAMETERS}
            check_pyfa_source(state, path, paths[path].item.ID, tid, fresh, reference)
        print("Actual Pyfa dispatch", state, calls)


def check_pyfa_source(state, path, identity, expected, fresh, reference):
    if identity != expected or any(fresh[str(a)] != reference["items"][path][str(a)] for a in PARAMETERS):
        raise ValueError(f"{state}/{path}: actual Pyfa source identity or parameters differ")


def native_sources(native, state):
    sources = {}
    for i, tid in enumerate(SHIP_CONTROLS):
        module = native["items"][i]
        if (module["typeId"] != tid or module["id"] != f"eft-{i + 2}" or module["slotIndex"] != i
                or not module["online"] or module["active"] != (state == "active") or module["overheated"]):
            raise ValueError(f"{state}/med:{i}: native source identity/state differs")
        sources[f"med:{i}"] = "module." + module["id"]
    return sources


def trace_closure(receipt, roots):
    pending, traces = list(roots), {}
    while pending:
        key = pending.pop()
        if key in traces:
            continue
        trace = receipt["attributes"][key]
        if (trace["key"] != key or trace["attributeId"] != int(key.rsplit("/", 1)[1])
                or any(step["effectId"] == 6470 for step in trace["steps"])):
            raise ValueError(f"{key}: invalid source trace or effect6470 attribute write")
        traces[key] = trace
        pending.extend(trace["dependencies"])
    return traces


def check_pair(source, pair, receipts, sources):
    online, active = pair[0]["items"], pair[1]["items"]
    if set(online) != set(active) or pair[0]["stats"] != pair[1]["stats"]:
        raise ValueError(f"{source}: activation changed paths or statistics")
    for path, attrs in online.items():
        added = set(active[path]) - set(attrs)
        expected = {"763"} if source == "legacy" and path in sources else set()
        if added != expected or set(attrs) - set(active[path]) or any(active[path][a] != v for a, v in attrs.items()):
            raise ValueError(f"{source}/{path}: activation changed attribute keys or values")
        if added:
            key = sources[path] + "/763"
            trace = receipts[1]["attributes"][key]
            if (trace["key"] != key or trace["attributeId"] != 763 or trace["name"] != "maxGroupActive"
                    or trace["origin"] != "declared_dogma_default" or trace["baseValue"] != 0
                    or trace["value"] != 0 or active[path]["763"] != trace["value"]
                    or trace["steps"] or trace["dependencies"]
                    or key in receipts[0]["attributes"]):
                raise ValueError(f"{path}: added 763 is not a native declared-default zero read")


def validate(raw, reference_root=None):
    reference_root = reference_root or ROOT / "cases/ref"
    tolerance = read(ROOT / "cases/tolerance.json")
    manifest = read(raw / "capture.json")
    generator = manifest["generator"]
    lock = read(ROOT / "data/source-lock.json")
    if manifest["failures"] or generator["sourceSha256"] != lock["sha256"]:
        raise ValueError("Missing captures or legacy SDE provenance differs")
    references = {}
    for source in ("pyfa", "legacy"):
        references[source] = []
        for state in ("online", "active"):
            reference = read(reference_root / source / f"{case_id(state)}.json")
            g = reference["generator"]
            if (reference["case"] != case_id(state) or g["tool"] != source
                    or g["data"] != "3503375" or g["version"] !=
                    ("v2.68.0" if source == "pyfa" else LEGACY_COMMIT)
                    or reference.get("dataMismatch") or reference.get("comparisonExclusions")):
                raise ValueError(f"{source}/{state}: provenance or exclusion differs")
            if source == "legacy" and g != generator:
                raise ValueError(f"legacy/{state}: raw generator differs")
            references[source].append(reference)
    receipts = []
    for state in ("online", "active"):
        receipt = read(raw / case_id(state) / "sde-fit.json")
        native = read(raw / case_id(state) / "fit-all5.json")
        sources = native_sources(native, state)
        receipts.append(receipt)
        coverage = [c for c in receipt["coverage"] if c["effectId"] == 6470]
        if (not receipt["staticCoverageComplete"] or receipt["errors"] or receipt["warnings"]
                or len(coverage) != 5 or {c["sourceId"] for c in coverage} != set(sources.values())
                or any(c["status"] != "outside_static_projection" for c in coverage)):
            raise ValueError(f"{state}: missing genuine legacy Effect6470 boundary")
        roots = [f"{src}/{a}" for src in sources.values() for a in PARAMETERS]
        if state == "active":
            roots.extend(src + "/763" for src in sources.values())
        trace_closure(receipt, roots)
        for path, src in sources.items():
            for attr in PARAMETERS:
                values = [references[name][int(state == "active")]["items"][path][str(attr)] for name in references]
                rel = tolerance.get("overrides", {}).get(str(attr), {}).get("rel", tolerance["default"])
                if not math.isclose(values[0], values[1], rel_tol=rel, abs_tol=0):
                    raise ValueError(f"{state}/{path}/{attr}: source disagreement {values}")
                if receipt["attributes"][f"{src}/{attr}"]["value"] != values[1]:
                    raise ValueError(f"{state}/{path}/{attr}: native source differs from reference")
    for source, pair in references.items():
        check_pair(source, pair, receipts, sources)
    print("Paired ship controls agree; battery captures intentionally absent")


def negative_probes(raw, reference_root=None):
    """Prove that identity, key, and native 763 trace drift is rejected."""
    reference_root = reference_root or ROOT / "cases/ref"
    probes = []

    def add(label, mutate_raw=None, mutate_reference=None):
        probes.append((label, mutate_raw, mutate_reference))

    def wrong_identity(root):
        path = root / case_id("online") / "fit-all5.json"
        value = read(path)
        value["items"][0]["typeId"] = SHIP_CONTROLS[1]
        path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")

    add("wrong native med identity", mutate_raw=wrong_identity)

    def extra_attribute(root, refs):
        path = refs / "legacy" / f"{case_id('active')}.json"
        value = read(path)
        value["items"]["med:0"]["999"] = 0
        path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")

    add("extra active attribute", mutate_reference=extra_attribute)

    for field, value in (("origin", "effect"), ("baseValue", 1), ("value", 1),
                         ("steps", [{}]), ("dependencies", ["module.eft-2/6"])):
        def change_trace(root, refs=None, field=field, value=value):
            path = root / case_id("active") / "sde-fit.json"
            receipt = read(path)
            receipt["attributes"]["module.eft-2/763"][field] = value
            path.write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")

        add(f"changed 763 {field}", mutate_raw=change_trace)

    def unrelated_763(root, refs):
        path = refs / "legacy" / f"{case_id('active')}.json"
        value = read(path)
        value["items"]["low:0"]["763"] = 0
        path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")

    add("unrelated 763", mutate_reference=unrelated_763)

    for label, mutate_raw, mutate_reference in probes:
        with tempfile.TemporaryDirectory(prefix="remote-ecm-probe-", dir=ROOT / ".cache") as temp:
            root = Path(temp)
            probe_raw = root / "raw"
            shutil.copytree(raw, probe_raw)
            probe_refs = root / "ref"
            for source in ("pyfa", "legacy"):
                target = probe_refs / source
                target.mkdir(parents=True)
                for state in ("online", "active"):
                    name = f"{case_id(state)}.json"
                    shutil.copyfile(reference_root / source / name, target / name)
            if mutate_raw:
                mutate_raw(probe_raw)
            if mutate_reference:
                mutate_reference(probe_raw, probe_refs)
            try:
                validate(probe_raw, probe_refs)
            except (KeyError, ValueError):
                print("Negative probe rejected", label)
            else:
                raise ValueError(f"Negative probe accepted: {label}")


def record_raw(raw):
    destination = ROOT / "cases/ref/legacy/remote-ecm-source"
    destination.mkdir(exist_ok=True)
    shutil.copyfile(raw / "capture.json", destination / "capture.json")
    for state in ("online", "active"):
        name = case_id(state)
        target = destination / name
        target.mkdir(exist_ok=True)
        for file in ("source.eft", "sde-eft-import.json", "fit-all5.json"):
            shutil.copyfile(raw / name / file, target / file)
        receipt = read(raw / name / "sde-fit.json")
        sources = native_sources(read(raw / name / "fit-all5.json"), state)
        roots = [f"{src}/{a}" for src in sources.values() for a in PARAMETERS]
        if state == "active":
            roots.extend(src + "/763" for src in sources.values())
        traces = trace_closure(receipt, roots)
        source_ids = {key.rsplit("/", 1)[0] for key in traces}
        selected = {k: receipt[k] for k in ("buildNumber", "sourceSha256", "fitHash",
                                             "staticCoverageComplete", "errors", "warnings")}
        selected["coverage"] = [c for c in receipt["coverage"] if c["sourceId"] in source_ids]
        selected["attributes"] = {k: traces[k] for k in sorted(traces)}
        (target / "sde-fit.json").write_text(json.dumps(selected, indent=2) + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--negative-probes", action="store_true")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--legacy-root", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--legacy-raw", type=Path)
    args = parser.parse_args()
    names = evidence(args.sde, args.pyfa, args.legacy_root)
    if not args.validate:
        inputs(names)
        cases = ["--case", case_id("online"), "--case", case_id("active")]
        flags = ["--warp-speed", "--cargo-capacity", "--lock-times"]
        subprocess.run([sys.executable, str(ROOT / "tools/capture/pyfa/capture.py"),
                        "--pyfa", str(args.pyfa), "--sde", str(args.sde), *flags, *cases], check=True)
        with tempfile.TemporaryDirectory(prefix="remote-ecm-", dir=ROOT / ".cache") as output:
            result = subprocess.run([sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                                     "--legacy-root", str(args.legacy_root), "--output", output,
                                     "--workers", "2", *flags, *cases], check=True, capture_output=True,
                                    text=True, encoding="utf-8", env=dict(os.environ, PYTHONIOENCODING="utf-8"))
            print(result.stdout)
            args.legacy_raw = Path(next(line.removeprefix("Raw capture: ") for line in result.stdout.splitlines()
                                       if line.startswith("Raw capture: ")))
            if read(args.legacy_raw / "capture.json")["failures"]:
                raise ValueError("Missing genuine legacy captures")
            for state in ("online", "active"):
                name = case_id(state) + ".json"
                shutil.copyfile(Path(output) / name, ROOT / "cases/ref/legacy" / name)
    pyfa_receipts(args.pyfa, args.sde)
    raw = args.legacy_raw or ROOT / "cases/ref/legacy/remote-ecm-source"
    validate(raw)
    if not args.validate:
        record_raw(raw)
    if args.negative_probes:
        negative_probes(raw)


if __name__ == "__main__":
    main()
