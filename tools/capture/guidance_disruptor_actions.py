"""Audit #192 and capture real fitted-source controls with unchanged reference engines."""
import argparse
import ast
from datetime import datetime, timedelta, timezone
import hashlib
import importlib.util
import json
import math
import os
from pathlib import Path
import subprocess
import shutil
import sys
import tempfile
from types import SimpleNamespace
import zipfile

ROOT = Path(__file__).resolve().parents[2]
LEGACY = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45")
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
BEARERS = (5321, 22931, 37543, 37544, 37545, 37546, 92451)
SOURCE = (6, 54, 73, 547, 596, 847, 848, 2044)
STRENGTH = (547, 596, 847, 848)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def save(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")


def audit(sde):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        types, groups, dogma, effects, attributes = [table(n) for n in (
            "types", "groups", "typeDogma", "dogmaEffects", "dogmaAttributes")]
        bearers = sorted(t for t, d in dogma.items()
                         if any(e["effectID"] == 6423 for e in d.get("dogmaEffects", [])))
        assert bearers == sorted(BEARERS)
        for tid in bearers:
            assert types[tid]["published"] and types[tid]["groupID"] == 291
            assert groups[291]["categoryID"] == 7
            assert dogma[tid]["dogmaEffects"] == [
                {"effectID": eid, "isDefault": eid == 6423} for eid in (13, 16, 6384, 6423)]
        dynamic = [r for r in map(json.loads, archive.open("dynamicItemAttributes.jsonl"))
                   if any(set(m["applicableTypes"]) & set(bearers) or m["resultingType"] in bearers
                          for m in r["inputOutputMapping"])]
        assert not dynamic, "Native family requires independent official binding evidence"
    incoming = {eid: e for eid, e in effects.items()
                if any(m.get("groupID") == 291 or m.get("skillTypeID") == 3434
                       for m in e.get("modifierInfo", []))}
    related = set(incoming) | {6384, 6128, 6129, 6130, 6131}
    sources = sorted(t for t, d in dogma.items()
                     if any(e["effectID"] in related for e in d.get("dogmaEffects", [])))
    evidence = {"source": lock, "effect": effects[6423], "dynamicMappings": dynamic,
                "bearers": [{"type": types[t], "group": groups[291], "dogma": dogma[t]} for t in bearers],
                "independentEffects": {eid: effects[eid] for eid in sorted(related)},
                "sourceBearers": [{"type": types[t], "dogma": dogma[t]} for t in sources],
                "sourceAttributes": {aid: attributes[aid] for aid in SOURCE}}
    for eid, e in incoming.items():
        print("source modifier", eid, e["name"], flush=True)
    expiry = next(a["value"] for a in dogma[56158]["dogmaAttributes"] if a["attributeID"] == 2422)
    expiry_date = datetime(1970, 1, 1, tzinfo=timezone.utc) + timedelta(days=expiry)
    assert expiry_date < datetime.fromisoformat(lock["releaseDate"].replace("Z", "+00:00"))
    evidence["expiredBooster"] = {"typeId": 56158, "attributeId": 2422,
                                 "expiry": expiry_date.isoformat(), "sde": dogma[56158]}
    return types, evidence


def configurations(types):
    def name(tid):
        return types[tid]["name"]["en"]
    result = [(str(tid), "Rifter", name(tid), [], "active") for tid in BEARERS]
    result += [("script-" + str(tid), "Rifter", name(37546) + ", " + name(tid), [], "active")
               for tid in (40334, 40335)]
    result += [("hull-" + str(tid), name(tid), name(37546), [], "active")
               for tid in (596, 2161, 11190, 37453, 628, 11965, 20125)]
    result += [("range-rig", "Rifter", name(37546), [name(31304)], "active"),
               ("strength-rig", "Rifter", name(37546), [name(31352)], "active"),
               ("implant-cap", "Rifter", name(37546), [name(13236)], "active"),
               ("implant-range", "Rifter", name(37546), [name(28790)], "active"),
               ("overload", "Rifter", name(37546), [], "overload"),
               ("modified", "Crucifier", name(37546) + ", " + name(40334),
                [name(31346), name(31304), name(13236), name(28790)], "active"),
               ("modified-overload", "Crucifier", name(37546) + ", " + name(40335),
                [name(31346), name(31304), name(13236), name(28790)], "overload"),
               ("networked", "Nyx", name(37546), [name(41411)], "active"),
               ("triage", "Minokawa", name(37546), [name(27951)], "active"),
               ("centurion-mid", "Rifter", name(37546),
                [name(t) for t in (28790, 28791, 28792, 28793, 28794, 28795)], "active"),
               ("centurion-low", "Rifter", name(37546),
                [name(t) for t in (33917, 33918, 33919, 33920, 33921, 33922)], "active")]
    return result


def load_module(name, directory):
    sys.path.insert(0, str(directory))
    spec = importlib.util.spec_from_file_location(name, directory / "capture.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def capture(args, types, evidence):
    archive_path = args.pyfa.parent / "pyfa-v2.68.0.zip"
    archive_hash = hashlib.sha256(archive_path.read_bytes()).hexdigest()
    assert archive_hash == "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
    with zipfile.ZipFile(archive_path) as archive:
        for entry in archive.infolist():
            if not entry.is_dir():
                assert (args.pyfa / entry.filename.removeprefix("Pyfa-2.68.0/")).read_bytes() == archive.read(entry)
    evidence["pyfaArchiveSha256"] = archive_hash
    source = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    names = {"Effect" + str(e) for e in evidence["independentEffects"]} | {"Effect6423", "BaseEffect"}
    evidence["pyfaHandlers"] = {n.name: ast.get_source_segment(source, n) for n in ast.parse(source).body
                                if isinstance(n, ast.ClassDef) and n.name in names}
    evidence["pyfaEffectsSha256"] = hashlib.sha256((args.pyfa / "eos/effects.py").read_bytes()).hexdigest()
    evidence["legacySourceSha256"] = {}
    for file in ("EveDisruption.cs", "EveScriptGraph.cs", "EveFitting.cs", "EveWeaponDisruptionInteraction.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/Dogma/{file}"])
        evidence["legacySourceSha256"][file] = hashlib.sha256(source).hexdigest()
    pyfa = load_module("guidance_pyfa", ROOT / "tools/capture/pyfa")
    pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    import eos.config
    from eos.gamedata import AttributeInfo
    from eos.effects import Effect6423
    assert eos.db.getItem(56158) is None
    assert eos.db.getItem(types[56158]["name"]["en"]) is None
    evidence["expiredBooster"]["actualPyfaLookup"] = None
    definitions = eos.db.get_gamedata_session().query(AttributeInfo).all()
    ids = {a.name: a.ID for a in definitions}
    defaults = {a.ID: a.defaultValue for a in definitions}
    with zipfile.ZipFile(args.sde) as archive:
        sde_defaults = {r["_key"]: r.get("defaultValue")
                        for r in map(json.loads, archive.open("dogmaAttributes.jsonl"))}
    legacy = load_module("guidance_legacy", ROOT / "tools/capture/legacy")
    (args.legacy_root / "artifacts").mkdir(exist_ok=True)
    work = Path(tempfile.mkdtemp(prefix="guidance192-", dir=args.legacy_root / "artifacts"))
    sdk = Path(os.environ.get("NENGINE_DOTNET_ROOT", str(args.legacy_root / ".tools/dotnet")))
    dotnet = sdk / ("dotnet.exe" if os.name == "nt" else "dotnet")
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    env["DOTNET_GCHeapHardLimit"] = "30000000"
    cli, commit = legacy.build(SimpleNamespace(commit=COMMIT, cli=args.cli, legacy_root=args.legacy_root),
                               dotnet, env, work)
    data = args.data or args.legacy_root / "artifacts/sde-mutation-index-002"
    manifest = legacy.read(data / "manifest.json")
    assert manifest["source"]["sha256"] == evidence["source"]["sha256"]
    generator = {"tool": "legacy", "version": commit, "data": "3503375",
                 "coreDllSha256": hashlib.sha256((cli.parent / "NEngine.Core.dll").read_bytes()).hexdigest(),
                 "sourceSha256": evidence["source"]["sha256"], "reactiveArmorMode": "initial"}
    evidence["legacyGenerator"] = generator
    evidence["rawDirectory"] = str(work)
    source_tables = legacy.tables(data)
    legacy_args = SimpleNamespace(data=data, legacy_root=args.legacy_root, reuse_capture=None,
                                  tactical_modes={}, cargo_capacity=True,
                                  warp_speed=True, lock_times=False, preserve_stats_from=None,
                                  output=args.output / "legacy")
    legacy_args.output.mkdir(parents=True, exist_ok=True)
    sde_attrs, known_types = pyfa.load_sde(args.sde)
    (args.output / "pyfa").mkdir(parents=True, exist_ok=True)
    save(args.output / "audit.json", evidence)
    for name, hull, module, extras, activated in configurations(types):
        if args.only and name not in args.only:
            continue
        for state in ("online", activated):
            cid = f"guidance-source-{name}-{state}"
            case = {"id": cid, "source": "#192 genuine fitted source controls; no recipient/runtime",
                    "eft": f"[{hull}, guidance source]\n{module}\n" + "\n".join(extras) + "\n",
                    "skills": "all5", "states": {"med:0": state}}
            if name in ("networked", "triage"):
                case["states"]["high:0"] = "active"
            path = args.output / "fits" / (cid + ".json")
            save(path, case)
            effect = eos.db.getItem(module.split(",")[0]).effects["shipModuleGuidanceDisruptor"]
            assert effect.ID == 6423 and effect.handler is Effect6423.handler
            calls = []

            def observe(frame, event, _arg):
                if event == "call" and frame.f_code is Effect6423.handler.__code__:
                    source = frame.f_locals["module"]
                    calls.append({"handler": "Effect6423.handler", "typeId": source.item.ID,
                                  "context": sorted(frame.f_locals["context"]), "state": int(source.state)})

            sys.setprofile(observe)
            try:
                fit, entities, input_types = pyfa.parse_fit(case)
            finally:
                sys.setprofile(None)
            assert bool(calls) == (state != "online")
            assert all(c["context"] == ["module"] for c in calls)
            save(args.output / "dispatch" / (cid + ".json"), {"input": case, "actualHandler":
                 effect.handler.__qualname__, "dispatch": calls})
            print("capturing", cid, flush=True)
            stats = pyfa.stats(fit)
            # Active triage immobilizes the hull; the optional legacy travel API cannot admit it.
            legacy_args.warp_speed = name != "triage"
            if legacy_args.warp_speed:
                stats["warp.speed_au_s"] = float(fit.warpSpeed)
            stats["cargo.capacity_m3"] = float(fit.ship.getModifiedItemAttr("capacity"))
            repair, excluded = pyfa.repair_stats(fit)
            stats.update(repair)
            assert not excluded
            items = {p: pyfa.export_attrs(e.itemModifiedAttributes, ids) for p, e in entities.items()}
            items["char"] = {}
            for p, entity in entities.items():
                if getattr(entity, "charge", None) is not None:
                    items[p + "/charge"] = pyfa.export_attrs(entity.chargeModifiedAttributes, ids)
            differences = pyfa.mismatch(input_types, sde_attrs, known_types, (defaults, sde_defaults))
            assert not differences, (cid, differences)
            save(args.output / "pyfa" / (cid + ".json"), {"case": cid, "generator": {
                "tool": "pyfa", "version": "v2.68.0", "data": str(eos.config.gamedata_version),
                "reactiveArmorMode": "initial"}, "items": items, "stats": stats})
            if args.reuse_capture:
                cached = args.reuse_capture / cid / "sde-fit.json"
                previous = read(args.output / "legacy" / (cid + ".json"))
                assert previous["generator"] == generator
                assert read(cached)["sourceSha256"] == generator["sourceSha256"]
                legacy_args.reuse_capture = args.reuse_capture
            legacy.capture(path, legacy_args, cli, dotnet, env, work, generator, source_tables)
            refs = [read(args.output / source / (cid + ".json")) for source in ("legacy", "pyfa")]
            assert not any(r.get("dataMismatch") for r in refs), (cid, "dataMismatch")
            analysis = read(work / cid / "sde-fit.json")
            assert not analysis["errors"] and not analysis["warnings"], (cid, analysis["errors"], analysis["warnings"])
            projection = next(iter(analysis["disruption"].values()))
            assert projection["effectId"] == 6423 and projection["active"] == (state != "online")
            assert projection["scope"] == "fitted_source_and_fixed_script_parameters_no_target_or_runtime_policy"
            coverage = [c for c in analysis["coverage"] if c["effectId"] == 6423]
            assert len(coverage) == 1
            assert coverage[0]["status"] == "outside_static_projection"
            assert "Verified disruption source and fixed script inputs" in coverage[0]["reason"]
            assert not any(s["effectId"] == 6423 for t in analysis["attributes"].values() for s in t["steps"])
            for aid in SOURCE:
                left, right = [r["items"]["med:0"][str(aid)] for r in refs]
                if name == "hull-596" and aid in STRENGTH:
                    # Auto-decision #192 adopts the explicit SDE/legacy 15% role bonus.
                    assert math.isclose(left, right * 1.15, rel_tol=1e-9, abs_tol=1e-12)
                    trace = analysis["attributes"][f"module.eft-2/{aid}"]
                    assert any(s["effectId"] == 5795 for s in trace["steps"])
                else:
                    assert math.isclose(left, right, rel_tol=1e-9, abs_tol=1e-12), (cid, aid, left, right)
            for item in ("med:0", "med:0/charge"):
                if item not in refs[0]["items"]:
                    continue
                left, right = [r["items"][item] for r in refs]
                for aid in left.keys() & right.keys():
                    if name == "hull-596" and item == "med:0" and int(aid) in STRENGTH:
                        continue
                    assert math.isclose(left[aid], right[aid], rel_tol=1e-9, abs_tol=1e-12), (
                        cid, item, aid, left[aid], right[aid])
            print("paired sources agree", cid, flush=True)
            retain_source(args.output, work, cid, analysis)
        validate_pair(args.output, name, activated)


def retain_source(output, raw, cid, analysis):
    destination = output / "legacy-source" / cid
    destination.mkdir(parents=True, exist_ok=True)
    for file in ("source.eft", "sde-eft-import.json", "fit-all5.json"):
        shutil.copyfile(raw / cid / file, destination / file)
    pending = [k for k in analysis["attributes"] if k.startswith("module.eft-2/")]
    traces = {}
    while pending:
        key = pending.pop()
        if key in traces:
            continue
        traces[key] = analysis["attributes"][key]
        pending.extend(traces[key]["dependencies"])
    selected = {k: analysis[k] for k in ("buildNumber", "sourceSha256", "fitHash", "staticCoverageComplete",
                                        "errors", "warnings", "coverage", "disruption")}
    selected["attributes"] = {k: traces[k] for k in sorted(traces)}
    ids = {k.rsplit("/", 1)[0] for k in traces}
    selected["coverage"] = [c for c in analysis["coverage"] if c["sourceId"] in ids]
    save(destination / "sde-fit.json", selected)


def validate_pair(output, family, activated):
    ids = [f"guidance-source-{family}-{s}" for s in ("online", activated)]
    for source in ("pyfa", "legacy"):
        pair = [read(receipt_path(output, source, cid)) for cid in ids]
        assert pair[0]["stats"] == pair[1]["stats"], (source, family, "statistics changed")
        for item in pair[0]["items"]:
            before, after = [r["items"][item] for r in pair]
            if source == "legacy" and item == "med:0" and "763" not in before:
                trace = read(receipt_path(output, "legacy-source", ids[1]))["attributes"]
                trace = trace["module.eft-2/763"]
                assert trace["value"] == 0 and not trace["steps"] and not trace["dependencies"]
                after = {k: v for k, v in after.items() if k != "763"}
            changes = {a for a in before.keys() | after.keys() if before.get(a) != after.get(a)}
            expected = set(map(str, STRENGTH)) if activated == "overload" and item == "med:0" else set()
            assert changes <= expected, (source, family, item, changes)
            if changes:
                actual = read(receipt_path(output, "legacy-source", ids[1]))["attributes"]
                assert all(any(s["effectId"] == 6384 for s in actual[f"module.eft-2/{a}"]["steps"])
                           for a in changes), (family, "missing independent overload effect")
    print("Validated actual source state pair", family, flush=True)


def receipt_path(output, source, cid):
    if output == ROOT:
        if source == "legacy-source":
            return ROOT / "cases/ref/legacy/guidance-source" / cid / "sde-fit.json"
        return ROOT / "cases/ref" / source / (cid + ".json")
    if source == "legacy-source":
        return output / source / cid / "sde-fit.json"
    return output / source / (cid + ".json")


def validate_retained(types, evidence):
    record = read(ROOT / "cases/ref/legacy/guidance-source/audit.json")
    for key in ("source", "effect", "dynamicMappings", "bearers", "independentEffects", "sourceBearers"):
        assert record[key] == json.loads(json.dumps(evidence[key])), ("Retained whole-SDE inventory differs", key)
    for family, _, _, _, activated in configurations(types):
        validate_pair(ROOT, family, activated)
        for state in ("online", activated):
            cid = f"guidance-source-{family}-{state}"
            actual = read(receipt_path(ROOT, "legacy-source", cid))
            assert actual["staticCoverageComplete"] and not actual["errors"] and not actual["warnings"]
            assert actual["sourceSha256"] == record["source"]["sha256"]
            for source in ("pyfa", "legacy"):
                ref = read(receipt_path(ROOT, source, cid))
                assert not ref.get("dataMismatch") and not ref.get("comparisonExclusions")
                assert ref["generator"]["data"] == "3503375" and ref["generator"]["tool"] == source
            assert not any(s["effectId"] == 6423 for t in actual["attributes"].values() for s in t["steps"])


def publish(output, types):
    # Only a complete, validated family audit can enter the accepted case/reference directories.
    audit_record = read(output / "audit.json")
    for family, _, _, _, activated in configurations(types):
        validate_pair(output, family, activated)
    for family, _, _, _, activated in configurations(types):
        for state in ("online", activated):
            cid = f"guidance-source-{family}-{state}"
            actual = read(output / "legacy-source" / cid / "sde-fit.json")
            assert actual["staticCoverageComplete"] and not actual["errors"] and not actual["warnings"]
            assert actual["sourceSha256"] == audit_record["source"]["sha256"]
            assert not any(s["effectId"] == 6423 for t in actual["attributes"].values() for s in t["steps"])
            for source, target in (("fits", "cases/fits"), ("pyfa", "cases/ref/pyfa"),
                                   ("legacy", "cases/ref/legacy"), ("dispatch", "cases/ref/pyfa/guidance-source")):
                destination = ROOT / target / (cid + ".json")
                assert not destination.exists(), ("Existing references must remain unchanged", destination)
                destination.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(output / source / (cid + ".json"), destination)
            destination = ROOT / "cases/ref/legacy/guidance-source" / cid
            assert not destination.exists()
            shutil.copytree(output / "legacy-source" / cid, destination)
    save(ROOT / "cases/ref/legacy/guidance-source/audit.json", audit_record)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sde", required=True, type=Path)
    parser.add_argument("--pyfa", type=Path)
    parser.add_argument("--output", type=Path, default=ROOT / "artifacts/guidance192")
    parser.add_argument("--only", action="append", help="Capture selected configuration; repeatable")
    parser.add_argument("--cli", type=Path, help="Use an already audited unchanged frozen build")
    parser.add_argument("--legacy-root", type=Path, default=LEGACY, help="Frozen legacy Git checkout")
    parser.add_argument("--data", type=Path, help="Legacy SHA-pinned SDE index directory")
    parser.add_argument("--reuse-capture", type=Path, help="Reuse verified matching raw source requests and receipts")
    parser.add_argument("--publish", action="store_true", help="Validate and retain the complete captured family")
    parser.add_argument("--validate", action="store_true", help="Audit SDE and verify retained paired source receipts")
    parser.add_argument("--record-raw", action="store_true", help="Select source coverage from retained raw receipts")
    args = parser.parse_args()
    args.legacy_root = args.legacy_root.resolve()
    args.data = args.data.resolve() if args.data else None
    types, evidence = audit(args.sde)
    if args.record_raw:
        for file in (ROOT / "cases/ref/legacy/guidance-source").glob("*/sde-fit.json"):
            actual = read(file)
            ids = {k.rsplit("/", 1)[0] for k in actual["attributes"]}
            actual["coverage"] = [c for c in actual["coverage"] if c["sourceId"] in ids]
            save(file, actual)
        validate_retained(types, evidence)
    elif args.validate:
        validate_retained(types, evidence)
    elif args.publish:
        publish(args.output, types)
    elif args.pyfa:
        capture(args, types, evidence)
    else:
        print(json.dumps(evidence, ensure_ascii=True))


if __name__ == "__main__":
    main()
