"""#178: all-bearer audit and genuine paired fitted-source controls for effect6714.

No recipients or C7 simulation. --validate checks captures without rewriting them.
Use the local Pyfa venv; --legacy-raw checks the unchanged frozen source receipts.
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
PARAMETERS = (6, 73, 142, 238, 239, 240, 241)
TYPES = (580, 2117, 5361, 5363, 5365, 20581, 40690, 40691, 40692, 40693, 40694)
FAMILIES = tuple((str(t), "Raven", t, "") for t in TYPES) + (
    ("scorpion", "Scorpion", 2117, ""),
    ("widow", "Widow", 2117, ""),
    ("modified", "Raven", 2117,
     "\nLarge Particle Dispersion Augmentor I\nLarge Particle Dispersion Projector I"
     "\nLarge Signal Disruption Amplifier I\nZainou 'Gypsy' Electronic Warfare EW-906"),
)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def case_id(family, state):
    return f"inventory-burst-jammer-{family}-{state}"


def evidence(sde, pyfa, legacy):
    lock = read(ROOT / "data/source-lock.json")
    if hashlib.sha256(sde.read_bytes()).hexdigest() != lock["sha256"]:
        raise ValueError("SDE fingerprint differs from source lock")
    with zipfile.ZipFile(sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, dogma, groups, attrs = (table(n) for n in
                                               ("dogmaEffects", "types", "typeDogma", "groups", "dogmaAttributes"))
    row = effects[6714]
    expected = {"_key": 6714, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
                "durationAttributeID": 73, "effectCategoryID": 1, "electronicChance": False,
                "guid": "effects.ECMBurst", "isAssistance": False, "isOffensive": True,
                "isWarpSafe": False, "name": "ECMBurstJammer", "propulsionChance": False,
                "published": False, "rangeAttributeID": 142, "rangeChance": False,
                "resistanceAttributeID": 2253}
    if row != expected:
        raise ValueError("Complete effect differs from audited record")
    uses = {t: d for t, d in dogma.items()
            if any(e["effectID"] == 6714 for e in d.get("dogmaEffects", []))}
    if set(uses) != set(TYPES) | {5359}:
        raise ValueError("Complete all-bearer set changed")
    for t, d in uses.items():
        values = {a["attributeID"]: a["value"] for a in d["dogmaAttributes"]}
        if (types[t].get("published") != (t != 5359) or types[t]["groupID"] != 80
                or groups[80]["categoryID"] != 7 or values[182] != 3427
                or d["dogmaEffects"] != [{"effectID": e, "isDefault": e == 6714}
                                          for e in (13, 16, 3182, 6660, 6714)]
                or any(a not in values for a in PARAMETERS)):
            raise ValueError(f"{t}: source family/eligibility changed")
        print("Bearer", t, types[t]["name"]["en"], "published", t != 5359,
              "explicit source", {a: values[a] for a in PARAMETERS})
    print("Complete effect", json.dumps(row, sort_keys=True))
    for a in (*PARAMETERS, 2253):
        r = attrs[a]
        print("Parameter", a, r["name"], "unit", r.get("unitID"), "default", r["defaultValue"])
    # Enumerate every source-targeting group/skill modifier, including unused subsystem effects,
    # capital module restrictions and Python's security-status bonus. None belongs to action6714.
    for e, r in effects.items():
        modifiers = [m for m in r.get("modifierInfo", []) if m.get("modifiedAttributeID") in PARAMETERS
                     and (m.get("groupID") == 80 or m.get("skillTypeID") == 3427)]
        if modifiers:
            bearers = [(t, types[t]["name"]["en"], types[t].get("published")) for t, d in dogma.items()
                       if any(x["effectID"] == e for x in d.get("dogmaEffects", []))]
            print("Separate source effect", e, r["name"], modifiers, "bearers", bearers)
    print("Separate fitted/overload effects", effects[6660], effects[3182])
    archive_path = pyfa.parent / "pyfa-v2.68.0.zip"
    if hashlib.sha256(archive_path.read_bytes()).hexdigest() != PYFA_SHA256:
        raise ValueError("Pyfa archive is not pinned v2.68.0")
    with zipfile.ZipFile(archive_path) as archive:
        for entry in archive.infolist():
            if not entry.filename.endswith(".py"):
                continue
            relative = entry.filename.split("/", 1)[1]
            if (pyfa / relative).read_bytes() != archive.read(entry):
                raise ValueError(f"Modified Pyfa source: {relative}")
    source = (pyfa / "eos/effects.py").read_text(encoding="utf-8")
    for node in ast.parse(source).body:
        if isinstance(node, ast.ClassDef) and node.name in (
                "Effect6714", "Effect1318", "Effect2491", "Effect2492", "Effect1434", "Effect2812",
                "Effect4799", "Effect3182", "Effect6660", "Effect12185"):
            print(ast.get_source_segment(source, node))
    for name in ("Dogma/EveBurstJammer.cs", "Dogma/EveStaticUtilityActivation.cs", "NativeBurstJammer.cs"):
        print(subprocess.run(["git", "-C", str(legacy), "show",
                              f"{LEGACY_COMMIT}:src/NEngine.Core/{name}"], check=True,
                             capture_output=True, text=True, encoding="utf-8").stdout)
    return {t: types[t]["name"]["en"] for t in TYPES}


def inputs(names):
    for family, hull, t, extra in FAMILIES:
        for state in ("online", "active"):
            name = case_id(family, state)
            case = {"id": name, "source": "issue #178 effect6714 paired static source; no recipient",
                    "eft": f"[{hull}, Burst jammer static control]\n{names[t]}{extra}", "skills": "all5"}
            if state == "active":
                case["states"] = {"med:0": "active"}
            (ROOT / f"cases/fits/{name}.json").write_text(json.dumps(case, indent=2) + "\n", encoding="utf-8")


def pyfa_receipts(pyfa, sde):
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    import capture
    capture.bootstrap(pyfa, False, sde)
    import eos.db
    from eos.effects import Effect6714
    from eos.gamedata import AttributeInfo
    names = {a.ID: a.name for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    for family, _, _, _ in FAMILIES:
        for state in ("online", "active"):
            calls = []

            def trace(frame, event, arg):
                if event == "call" and frame.f_code is Effect6714.handler.__code__:
                    calls.append(tuple(frame.f_locals["context"]))

            sys.setprofile(trace)
            try:
                fit, paths, _ = capture.parse_fit(read(ROOT / f"cases/fits/{case_id(family, state)}.json"))
            finally:
                sys.setprofile(None)
            if (len(fit.modules) < 1 or paths["med:0"].item.ID != next(f[2] for f in FAMILIES if f[0] == family)
                    or len(calls) != int(state == "active") or any("projected" in c for c in calls)):
                raise ValueError(f"{family}/{state}: not genuine fitted source dispatch: {calls}")
            reference = read(ROOT / f"cases/ref/pyfa/{case_id(family, state)}.json")
            if any(paths["med:0"].getModifiedItemAttr(names[a]) != reference["items"]["med:0"][str(a)]
                   for a in PARAMETERS):
                raise ValueError(f"{family}/{state}: actual Pyfa source differs from captured values")
            print("Actual Pyfa dispatch", family, state, calls)


def validate(raw, built=False):
    tolerance = read(ROOT / "cases/tolerance.json")
    generator = read(raw / "capture.json")["generator"]
    if built:
        dll = raw / "build/bin/NEngine.Cli/release/NEngine.Core.dll"
        if hashlib.sha256(dll.read_bytes()).hexdigest() != generator["coreDllSha256"]:
            raise ValueError("Raw frozen DLL fingerprint differs")
    for family, hull, t, extra in FAMILIES:
        name = case_id(family, "online")
        online = read(ROOT / f"cases/fits/{name}.json")
        active = read(ROOT / f"cases/fits/{case_id(family, 'active')}.json")
        if (online["skills"] != "all5" or "states" in online
                or active != dict(online, id=case_id(family, "active"), states={"med:0": "active"})):
            raise ValueError(f"{family}: not an identical-fit state pair")
        refs = {}
        for source in ("pyfa", "legacy"):
            refs[source] = [read(ROOT / f"cases/ref/{source}/{case_id(family, s)}.json")
                            for s in ("online", "active")]
            for state, ref in zip(("online", "active"), refs[source]):
                g = ref["generator"]
                if (ref["case"] != case_id(family, state) or g["tool"] != source or g["data"] != "3503375"
                        or g["version"] != ("v2.68.0" if source == "pyfa" else LEGACY_COMMIT)
                        or ref.get("dataMismatch") or ref.get("comparisonExclusions")
                        or any(str(a) not in ref["items"]["med:0"] for a in PARAMETERS)):
                    raise ValueError(f"{source}/{family}: provenance or source capture missing")
                if source == "legacy" and g["sourceSha256"] != read(ROOT / "data/source-lock.json")["sha256"]:
                    raise ValueError("Legacy SDE fingerprint differs")
                if source == "legacy" and raw and g != generator:
                    raise ValueError("Legacy reference differs from actual raw generator")
            pair = refs[source]
            if pair[0]["items"] != pair[1]["items"] or pair[0]["stats"] != pair[1]["stats"]:
                raise ValueError(f"{source}/{family}: activation changed static values")
        for a in PARAMETERS:
            values = [refs[s][0]["items"]["med:0"][str(a)] for s in ("pyfa", "legacy")]
            relative = tolerance.get("overrides", {}).get(str(a), {}).get("rel", tolerance["default"])
            if not math.isclose(values[0], values[1], rel_tol=relative, abs_tol=0):
                raise ValueError(f"{family}/{a}: source disagreement {values}")
        print("Paired controls agree", family, {a: refs["legacy"][0]["items"]["med:0"][str(a)]
                                              for a in PARAMETERS})
        if raw:
            for state in ("online", "active"):
                receipt = read(raw / case_id(family, state) / "sde-fit.json")
                native = read(raw / case_id(family, state) / "fit-all5.json")
                module = native["items"][0]
                if (receipt["errors"] or module["id"] != "eft-2" or module["typeId"] != t
                        or not module["online"] or module["active"] != (state == "active")
                        or module["overheated"] or module["mutation"] is not None):
                    raise ValueError(f"{family}/{state}: source rejected, rebound or state altered")
                coverage = [c for c in receipt["coverage"] if c["effectId"] == 6714]
                if (not receipt["staticCoverageComplete"] or len(coverage) != 1
                        or coverage[0]["status"] != ("outside_static_projection" if state == "active"
                                                      else "inactive_state")
                        or (state == "active" and "static-utility-activation-v7" not in coverage[0]["reason"])):
                    raise ValueError(f"{family}/{state}: rejected or missing legacy dispatch")
                consumers = [c for c in receipt["capacitorContributions"] if c["effectId"] == 6714]
                if len(consumers) != int(state == "active"):
                    raise ValueError("Actual activation readout absent or present while inactive")
                if consumers:
                    source = refs["legacy"][1]["items"]["med:0"]
                    consumer = consumers[0]["consumer"]
                    if (consumers[0]["state"] != "available" or consumer["capacitorPerCycle"] != source["6"]
                            or consumer["cycleSeconds"] != source["73"] / 1000):
                        raise ValueError("Activation readout does not use final source parameters")
                for a in PARAMETERS:
                    trace = receipt["attributes"][f"module.eft-2/{a}"]
                    reference = refs["legacy"][int(state == "active")]["items"]["med:0"][str(a)]
                    if trace["value"] != reference:
                        raise ValueError(f"{family}/{state}/{a}: raw source differs from reference")
                    steps = trace["steps"]
                    ids = {s["effectId"] for s in steps}
                    expected = {2492} if a == 6 else {2491} if a == 142 else set() if a == 73 else {1318}
                    if family == "scorpion":
                        expected |= {2812} if a == 142 else {1434} if a >= 238 else set()
                    if family == "widow" and a >= 238:
                        expected.add(4799)
                    if 6714 in ids or not expected <= ids:
                        raise ValueError(f"{family}/{a}: source bonus absent or action wrote source")
                    if family == "modified" and a != 73:
                        effect = 2492 if a == 6 else 2491 if a == 142 else 1318
                        count = 3 if a == 6 else 2
                        if sum(s["effectId"] == effect for s in steps) != count:
                            raise ValueError(f"modified/{a}: actual rig/implant contributions missing")
                    print("Legacy source writes", family, state, a, sorted(ids))


def record_raw(raw):
    destination = ROOT / "cases/ref/legacy/burst-jammer-source"
    if raw.resolve() == destination.resolve():
        return
    destination.mkdir(exist_ok=True)
    shutil.copyfile(raw / "capture.json", destination / "capture.json")
    for family, _, _, _ in FAMILIES:
        for state in ("online", "active"):
            name = case_id(family, state)
            (destination / name).mkdir(exist_ok=True)
            for file in ("source.eft", "sde-eft-import.json", "fit-all5.json"):
                shutil.copyfile(raw / name / file, destination / name / file)
            receipt = read(raw / name / "sde-fit.json")
            # Retain actual source traces and their complete dependency closure, not unrelated All V roots.
            pending = [f"module.eft-2/{a}" for a in (*PARAMETERS, 763)] + ["ship/1538"]
            traces = {}
            while pending:
                key = pending.pop()
                if key in traces:
                    continue
                trace = receipt["attributes"][key]
                traces[key] = trace
                pending.extend(trace["dependencies"])
            source_ids = {key.rsplit("/", 1)[0] for key in traces}
            selected = {k: receipt[k] for k in ("buildNumber", "sourceSha256", "fitHash", "staticCoverageComplete",
                                               "errors", "warnings", "capacitorContributions")}
            selected["coverage"] = [c for c in receipt["coverage"] if c["sourceId"] in source_ids]
            selected["attributes"] = {k: traces[k] for k in sorted(traces)}
            (destination / name / "sde-fit.json").write_text(json.dumps(selected, indent=2) + "\n", encoding="utf-8")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--sde", type=Path,
                        default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--legacy-root", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--legacy-raw", type=Path)
    parser.add_argument("--record-raw", action="store_true", help="Retain verified native source receipts")
    args = parser.parse_args()
    names = evidence(args.sde, args.pyfa, args.legacy_root)
    if not args.validate:
        inputs(names)
        cases = [arg for f, _, _, _ in FAMILIES for s in ("online", "active") for arg in ("--case", case_id(f, s))]
        flags = ["--warp-speed", "--cargo-capacity", "--lock-times"]
        subprocess.run([sys.executable, str(ROOT / "tools/capture/pyfa/capture.py"),
                        "--pyfa", str(args.pyfa), "--sde", str(args.sde), *flags, *cases], check=True)
        with tempfile.TemporaryDirectory(prefix="burst-jammer-", dir=ROOT / ".cache") as output:
            result = subprocess.run([sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                                     "--legacy-root", str(args.legacy_root), "--output", output,
                                     "--workers", "2", *flags, *cases], check=True, capture_output=True,
                                    text=True, encoding="utf-8", env=dict(os.environ, PYTHONIOENCODING="utf-8"))
            print(result.stdout)
            print(result.stderr, file=sys.stderr)
            args.legacy_raw = Path(next(l.removeprefix("Raw capture: ") for l in result.stdout.splitlines()
                                        if l.startswith("Raw capture: ")))
            manifest = read(args.legacy_raw / "capture.json")
            if manifest["failures"]:
                raise ValueError(f"Missing genuine legacy captures: {manifest['failures']}")
            for f, _, _, _ in FAMILIES:
                for s in ("online", "active"):
                    name = case_id(f, s) + ".json"
                    shutil.copyfile(Path(output) / name, ROOT / "cases/ref/legacy" / name)
    pyfa_receipts(args.pyfa, args.sde)
    raw = args.legacy_raw or ROOT / "cases/ref/legacy/burst-jammer-source"
    validate(raw, built=args.legacy_raw is not None)
    if not args.validate or args.record_raw:
        record_raw(raw)


if __name__ == "__main__":
    main()
