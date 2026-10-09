"""Generate #188 fitted-source controls and verify unchanged legacy capture receipts.

Capture answers with the existing pyfa/legacy capture.py scripts; no recipient or runtime inputs.
"""
import argparse
import hashlib
import importlib.util
import json
import math
import os
from pathlib import Path
import subprocess
import sys
import tempfile
from types import SimpleNamespace
import zipfile

ROOT = Path(__file__).resolve().parents[2]
PUBLISHED = (1963, 1964, 5279, 5281, 5282, 22925, 41198, 41199)
UNPUBLISHED = (5280, 22939, 22941)
SOURCE_ATTRIBUTES = (6, 54, 73, 309, 566, 1027, 1028, 1029, 1030, 2044)
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
LEGACY = Path("D:/AI/GPT6/N号引擎-维护-0.201-r45")


def save(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def audit(sde):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        types, groups, dogma, effects = [table(n) for n in ("types", "groups", "typeDogma", "dogmaEffects")]
    bearers = sorted(t for t, d in dogma.items()
                     if any(e["effectID"] == 6427 for e in d.get("dogmaEffects", [])))
    assert bearers == sorted(PUBLISHED + UNPUBLISHED)
    for tid in bearers:
        row = types[tid]
        assert row["groupID"] == 290 and groups[290]["categoryID"] == 7
        assert row["published"] == (tid in PUBLISHED)
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6427} for e in (13, 16, 5757, 6427)]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        print(tid, row["name"]["en"], row["published"],
              {a: attrs.get(a) for a in SOURCE_ATTRIBUTES})
    assert effects[6427]["name"] == "remoteSensorBoostFalloff"
    # Audit every declared group/required-skill source modifier, including the unreferenced hull effect.
    for eid, effect in effects.items():
        if any(m.get("groupID") == 290 or m.get("skillTypeID") == 3433
               for m in effect.get("modifierInfo", [])):
            sources = [tid for tid, d in dogma.items()
                       if any(e["effectID"] == eid for e in d.get("dogmaEffects", []))]
            print("source modifier", eid, effect["modifierInfo"], "bearers", sources)
    dynamic = []
    with zipfile.ZipFile(sde) as archive:
        for row in map(json.loads, archive.open("dynamicItemAttributes.jsonl")):
            if any(set(m["applicableTypes"]) & set(bearers) or m["resultingType"] in bearers
                   for m in row["inputOutputMapping"]):
                dynamic.append(row)
    assert not dynamic, "Native binding audit required before introducing mutation inputs"
    incoming = {eid: e for eid, e in effects.items()
                if any(m.get("groupID") == 290 or m.get("skillTypeID") == 3433
                       for m in e.get("modifierInfo", []))}
    related = set(incoming) | {13, 16, 5757, 6427, 3597, 3598, 6488}
    sources = sorted(tid for tid, d in dogma.items()
                     if any(e["effectID"] in related - {13, 16, 5757, 6427}
                            for e in d.get("dogmaEffects", [])))
    evidence = {"source": lock, "effect": effects[6427], "dynamicMappings": dynamic,
                "bearers": [{"type": types[t], "group": groups[types[t]["groupID"]], "dogma": dogma[t]}
                            for t in bearers],
                "independentEffects": {eid: effects[eid] for eid in sorted(related - {6427})},
                "sourceBearers": [{"type": types[t], "dogma": dogma[t]} for t in sources]}
    return types, evidence


def configurations(types):
    result = []
    for tid in PUBLISHED:
        result.append((str(tid), "Rifter", types[tid]["name"]["en"], []))
    for tid in (29009, 29011, 41155):
        result.append(("script-" + str(tid), "Celestis",
                       "Remote Sensor Booster II, " + types[tid]["name"]["en"], []))
    result.append(("modified", "Celestis", "Remote Sensor Booster II, ECCM Script",
                   ["Medium Particle Dispersion Projector II", "Zainou 'Gypsy' Sensor Linking SL-903"]))
    return result


def generate(types):
    for name, hull, module, extras in configurations(types):
        eft = f"[{hull}, remote sensor source]\n{module}\n" + "\n".join(extras) + "\n"
        for state in ("online", "active"):
            cid = f"remote-sensor-source-{name}-{state}"
            value = {"id": cid, "source": "#188 fitted source; no recipient projection",
                     "eft": eft, "skills": "all5", "states": {"med:0": state}}
            path = ROOT / "cases/fits" / (cid + ".json")
            save(path, value)
            print(cid)


def verify(types, raw):
    manifest = read(raw / "capture.json")
    assert manifest["generator"]["version"] == "53ac75391ce1673a2fb591e676a351d10ef51c26"
    assert manifest["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
    assert not manifest["failures"]
    for name, _, _, _ in configurations(types):
        pair = []
        for state in ("online", "active"):
            cid = f"remote-sensor-source-{name}-{state}"
            fit = read(raw / cid / "fit-all5.json")
            analysis = read(raw / cid / "sde-fit.json")
            assert analysis["staticCoverageComplete"] and not analysis["errors"] and not analysis["warnings"]
            module = fit["items"][0]
            assert module["typeId"] in PUBLISHED
            assert module["online"] and module["active"] == (state == "active")
            coverage = [c for c in analysis["coverage"]
                        if c["sourceId"] == "module." + module["id"] and c["effectId"] == 6427]
            assert len(coverage) == 1 and coverage[0]["status"] == "outside_static_projection"
            projection = analysis["sensorBoosts"][module["id"]]
            assert projection["scope"] == "fitted_remote_sensor_source_and_fixed_scripts_no_runtime_policy"
            assert projection["active"] == (state == "active")
            for attr in SOURCE_ATTRIBUTES:
                key = "module." + module["id"] + "/" + str(attr)
                assert key in analysis["attributes"] and key in projection["attributeKeys"]
            assert not any(s["effectId"] == 6427 for a in analysis["attributes"].values() for s in a["steps"])
            refs = [read(ROOT / f"cases/ref/{source}/{cid}.json") for source in ("legacy", "pyfa")]
            for attr in SOURCE_ATTRIBUTES:
                left, right = [r["items"]["med:0"][str(attr)] for r in refs]
                assert abs(left - right) <= max(abs(left), abs(right)) * 1e-9
            for path in ("med:0", "med:0/charge"):
                if path not in refs[0]["items"]:
                    continue
                left, right = [r["items"][path] for r in refs]
                for attr in left.keys() & right.keys():
                    assert math.isclose(left[attr], right[attr], rel_tol=1e-9, abs_tol=1e-12), (cid, attr)
            assert not any(r.get("dataMismatch") for r in refs)
            pair.append(refs)
        for index in range(2):
            for path, attrs in pair[0][index]["items"].items():
                changed = pair[1][index]["items"][path]
                assert all(changed[k] == v for k, v in attrs.items())
                assert set(changed) - set(attrs) <= {"763"}
                if "763" in set(changed) - set(attrs):
                    trace = analysis["attributes"]["module." + module["id"] + "/763"]
                    assert trace["origin"] == "declared_dogma_default" and trace["value"] == 0
                    assert not trace["steps"] and not trace["dependencies"]
            assert pair[0][index]["stats"] == pair[1][index]["stats"]
        print("verified genuine paired source", name)


def receipts(types, evidence, args):
    pyfa_zip = args.pyfa.parent / "pyfa-v2.68.0.zip"
    evidence["pyfaArchiveSha256"] = hashlib.sha256(pyfa_zip.read_bytes()).hexdigest()
    assert evidence["pyfaArchiveSha256"] == "72dc648184c57a9b89338ab4139c9c083645a0c81e78e39a12ab85a27d324944"
    with zipfile.ZipFile(pyfa_zip) as archive:
        for entry in archive.infolist():
            if not entry.is_dir():
                assert (args.pyfa / entry.filename.removeprefix("Pyfa-2.68.0/")).read_bytes() == archive.read(entry)
    evidence["legacySourceSha256"] = {}
    for file in ("EveSensorBoost.cs", "EveScriptGraph.cs", "EveSensorInteraction.cs", "EveFitting.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/Dogma/{file}"])
        evidence["legacySourceSha256"][file] = hashlib.sha256(source).hexdigest()
    directory = ROOT / "tools/capture/pyfa"
    sys.path.insert(0, str(directory))
    spec = importlib.util.spec_from_file_location("sensor_pyfa", directory / "capture.py")
    pyfa = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(pyfa)
    pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.effects import Effect6427
    for tid in PUBLISHED:
        effect = eos.db.getItem(tid).effects["remoteSensorBoostFalloff"]
        assert effect.ID == 6427 and effect.handler is Effect6427.handler and effect.activeByDefault
    for name, _, _, _ in configurations(types):
        for state in ("online", "active"):
            cid = f"remote-sensor-source-{name}-{state}"
            calls = []

            def observe(frame, event, _arg):
                if event == "call" and frame.f_code is Effect6427.handler.__code__:
                    module = frame.f_locals["module"]
                    calls.append({"handler": "Effect6427.handler", "typeId": module.item.ID,
                                  "context": sorted(frame.f_locals["context"]), "state": int(module.state)})

            sys.setprofile(observe)
            try:
                fit, entities, _ = pyfa.parse_fit(read(ROOT / f"cases/fits/{cid}.json"))
            finally:
                sys.setprofile(None)
            assert bool(calls) == (state == "active")
            assert all(c["context"] == ["module"] for c in calls)
            module = entities["med:0"]
            effect = module.item.effects["remoteSensorBoostFalloff"]
            assert effect.handler is Effect6427.handler
            actual = {a: module.getModifiedItemAttr(a) for a in (
                "capacitorNeed", "maxRange", "duration", "maxTargetRangeBonus", "scanResolutionBonus",
                "scanGravimetricStrengthPercent", "scanLadarStrengthPercent",
                "scanMagnetometricStrengthPercent", "scanRadarStrengthPercent", "falloffEffectiveness")}
            proof = {"generator": read(ROOT / f"cases/ref/pyfa/{cid}.json")["generator"],
                     "input": read(ROOT / f"cases/fits/{cid}.json"), "actualHandler": effect.handler.__qualname__,
                     "dispatch": calls, "sourceAttributes": actual}
            save(ROOT / f"cases/ref/pyfa/remote-sensor-source/{cid}.json", proof)
            analysis = read(args.verify_legacy / cid / "sde-fit.json")
            sensor_keys = {"ship/" + str(a) for a in (76, 208, 209, 210, 211, 564)}
            traces = {k: v for k, v in analysis["attributes"].items()
                      if k.startswith(("module.", "charge.")) or k in sensor_keys}
            pending = [d for a in traces.values() for d in a["dependencies"]]
            while pending:
                key = pending.pop()
                if key in traces:
                    continue
                traces[key] = analysis["attributes"][key]
                pending.extend(traces[key]["dependencies"])
            proof = {"generator": read(ROOT / f"cases/ref/legacy/{cid}.json")["generator"],
                     "input": read(args.verify_legacy / cid / "fit-all5.json"),
                     "coverage": [c for c in analysis["coverage"] if c["effectId"] == 6427],
                     "errors": analysis["errors"], "warnings": analysis["warnings"],
                     "sensorBoosts": analysis["sensorBoosts"], "attributes": traces}
            save(ROOT / f"cases/ref/legacy/remote-sensor-source/{cid}.json", proof)
    save(ROOT / "cases/ref/legacy/remote-sensor-source/audit.json", evidence)


def verify_frozen_build(types, args):
    directory = ROOT / "tools/capture/legacy"
    spec = importlib.util.spec_from_file_location("sensor_legacy", directory / "capture.py")
    legacy = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(legacy)
    work = Path(tempfile.mkdtemp(prefix="sensor-source-rebuild-", dir=args.legacy_root / "artifacts"))
    print(f"Raw frozen build verification: {work}", flush=True)
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")
    env["DOTNET_GCHeapHardLimit"] = "30000000"
    # Normalize compiler source/debug paths so genuine fresh builds have a stable DLL fingerprint.
    env["PathMap"] = f"{work}=/_/frozen-legacy"
    # The archived sources must not inherit ignored-source embedding from the host checkout's git state.
    env["EnableSourceControlManagerQueries"] = "false"
    cli, commit = legacy.build(SimpleNamespace(commit=COMMIT, cli=None, legacy_root=args.legacy_root),
                               dotnet, env, work)
    data = args.legacy_root / "artifacts/sde-mutation-index-002"
    result = {"commit": commit, "coreDllSha256": hashlib.sha256((cli.parent / "NEngine.Core.dll").read_bytes())
              .hexdigest(), "cases": {}}
    for name, _, _, _ in configurations(types):
        for state in ("online", "active"):
            cid = f"remote-sensor-source-{name}-{state}"
            original = args.verify_legacy / cid
            output = work / (cid + ".json")
            legacy.run([str(dotnet), str(cli), "sde-fit", "--data", str(data),
                        "--fit", str(original / "fit-all5.json"), "--metrics", str(original / "metrics.json"),
                        "--out", str(output)], args.legacy_root, env)
            assert read(output) == read(original / "sde-fit.json"), (cid, "frozen rebuild changed output")
            result["cases"][cid] = hashlib.sha256(output.read_bytes()).hexdigest()
            print("fresh unchanged build agrees", cid, flush=True)
    path = ROOT / "cases/ref/legacy/remote-sensor-source/audit.json"
    evidence = read(path)
    evidence["freshFrozenBuildVerification"] = result
    save(path, evidence)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sde", required=True, type=Path)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--generate", action="store_true")
    parser.add_argument("--verify-legacy", type=Path)
    parser.add_argument("--receipts", action="store_true")
    parser.add_argument("--pyfa", type=Path)
    parser.add_argument("--verify-frozen-build", action="store_true")
    args = parser.parse_args()
    args.legacy_root = args.legacy_root.resolve()
    types, evidence = audit(args.sde)
    if args.generate:
        generate(types)
    if args.verify_legacy:
        verify(types, args.verify_legacy)
    if args.receipts:
        receipts(types, evidence, args)
    if args.verify_frozen_build:
        verify_frozen_build(types, args)


if __name__ == "__main__":
    main()
