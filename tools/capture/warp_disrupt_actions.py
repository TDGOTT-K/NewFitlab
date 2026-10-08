"""Effect39 all-bearer audit and genuine source controls, including native bound mutations.

Bound mutation captures are supporting source evidence, not new FitInput/CLI cases or C7 support.
Run with --capture to generate only this issue's cases/references; otherwise validate the evidence.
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
FIXED = (
    ("conventional", "Rifter", "Warp Disruptor II"),
    ("interceptor", "Malediction", "Warp Disruptor II"),
    ("recon", "Lachesis", "Warp Disruptor II"),
    ("heavy", "Raven", "Heavy Warp Disruptor II"),
    ("heavy-faction", "Raven", "Shadow Serpentis Heavy Warp Disruptor"),
    ("officer", "Raven", "Mizuro's Modified Heavy Warp Disruptor"),
    ("civilian", "Rifter", "Civilian Warp Disruptor"),
)
BOUND = (
    ("abyssal", "Rifter", 47736, 3244, 47734, {6: 36, 50: 44, 54: 25200}, "conventional"),
    ("heavy-abyssal", "Raven", 56304, 40734, 56272, {6: 270, 50: 75, 54: 27300}, "heavy"),
)
PUBLISHED = [3242, 3244, 5399, 5403, 5405, 14242, 14244, 14246, 14248, 14250,
             14656, 14658, 14660, 14662, 15889, 15891, 21510, 28516, 32459, 40730,
             40731, 40732, 40733, 40734, 40736, 40737, 41062, 47736, 56304]
UNPUBLISHED = [3548, 5401, 15431, 16140, 22476, 24754]
PARAMS = (6, 73, 54, 105)


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def save(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, indent=2, allow_nan=False) + "\n", encoding="utf-8")


def name(family, state):
    return f"inventory-warp-disrupt-{family}-{state}"


def collector(tool):
    directory = ROOT / f"tools/capture/{tool}"
    sys.path.insert(0, str(directory))
    spec = importlib.util.spec_from_file_location(f"warp_{tool}", directory / "capture.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def audit(sde, pyfa, legacy):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        types, groups, dogma, effects = (table(n) for n in ("types", "groups", "typeDogma", "dogmaEffects"))
    uses = {tid: [e for e in d.get("dogmaEffects", []) if e["effectID"] == 39]
            for tid, d in dogma.items() if any(e["effectID"] == 39 for e in d.get("dogmaEffects", []))}
    assert sorted(uses) == sorted(PUBLISHED + UNPUBLISHED)
    assert sorted(t for t in uses if types[t].get("published")) == PUBLISHED
    assert effects[39]["modifierInfo"] == [{"domain": "targetID", "func": "ItemModifier",
                                          "modifiedAttributeID": 104, "modifyingAttributeID": 105, "operation": 2}]
    assert effects[39]["effectCategoryID"] == 2
    assert {k: v for k, v in effects[39].items() if k.endswith("AttributeID")} == {
        "dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54}
    for tid in uses:
        row, refs = types[tid], uses[tid]
        print(tid, row["name"]["en"], row.get("published"), groups[row["groupID"]]["categoryID"], refs)
        if tid in PUBLISHED:
            assert row["groupID"] == 52 and groups[52]["categoryID"] == 7
            assert refs == [{"effectID": 39, "isDefault": True}]
            attributes = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
            if tid not in (47736, 56304):
                assert all(a in attributes for a in PARAMS)
                assert attributes.get(182) == (None if tid == 32459 else 3435)
            assert {e["effectID"] for e in dogma[tid]["dogmaEffects"]} == (
                {13, 16, 39} if tid == 32459 else {13, 16, 39, 3174})
    print("Complete effect:", effects[39])
    archive_path = pyfa.parent / "pyfa-v2.68.0.zip"
    assert hashlib.sha256(archive_path.read_bytes()).hexdigest() == PYFA_SHA
    with zipfile.ZipFile(archive_path) as archive:
        for entry in archive.infolist():
            if not entry.is_dir():
                relative = entry.filename.removeprefix("Pyfa-2.68.0/")
                assert (pyfa / relative).read_bytes() == archive.read(entry)
    for file in ("EveWarpDisruption.cs", "EveFitting.cs", "EveMutations.cs"):
        source = subprocess.check_output(["git", "-C", str(legacy), "show",
                                          f"{COMMIT}:src/NEngine.Core/Dogma/{file}"])
        print("Frozen source", file, hashlib.sha256(source).hexdigest())


def fixed_inputs():
    for family, hull, item in FIXED:
        for state in ("online", "active"):
            case = {"id": name(family, state), "source": "issue #169 effect39 source control; no recipient",
                    "eft": f"[{hull}, Warp disrupt source control]\n{item}", "skills": "all5"}
            if state == "active":
                case["states"] = {"med:0": "active"}
            save(ROOT / f"cases/fits/{case['id']}.json", case)


def bound_module(sde, result, base, muta, rolls):
    import eos.db
    from eos.saveddata.module import Module
    with zipfile.ZipFile(sde) as archive:
        rule = next(r for r in map(json.loads, archive.open("dynamicItemAttributes.jsonl")) if r["_key"] == muta)
        basis = next(r for r in map(json.loads, archive.open("typeDogma.jsonl")) if r["_key"] == base)
        output = next(r for r in map(json.loads, archive.open("typeDogma.jsonl")) if r["_key"] == result)
        applicable = {t for m in rule["inputOutputMapping"] for t in m["applicableTypes"]}
        published = {r["_key"] for r in map(json.loads, archive.open("types.jsonl")) if r.get("published")}
    mappings = [m for m in rule["inputOutputMapping"] if base in m["applicableTypes"]]
    assert len(mappings) == 1 and mappings[0]["resultingType"] == result
    assert sorted(basis["dogmaEffects"], key=lambda e: e["effectID"]) == sorted(
        output["dogmaEffects"], key=lambda e: e["effectID"])
    official = {a["_key"]: a for a in rule["attributeIDs"]}
    base_values = {a["attributeID"]: a["value"] for a in basis["dogmaAttributes"]}
    assert set(rolls) == set(official)
    mutaplasmid = eos.db.getMutaplasmid(muta)
    assert mutaplasmid.ID == muta and mutaplasmid.resultingTypeID == result
    # The unchanged Pyfa updater omits unpublished types (5401/15431 for 47734).
    assert {i.ID for i in mutaplasmid.applicableItems} == applicable & published
    assert base in {i.ID for i in mutaplasmid.applicableItems}
    assert {a.attributeID for a in mutaplasmid.attributes} == set(official)
    module = Module(eos.db.getItem(result), baseItem=eos.db.getItem(base), mutaplasmid=mutaplasmid)
    assert module.itemID == result and module.baseItemID == base and module.mutaplasmidID == muta
    assert module.item.groupID == module.baseItem.groupID == 52
    assert set(module.mutators) == set(official)
    receipt = []
    for aid, value in rolls.items():
        native, source = module.mutators[aid], official[aid]
        assert native.baseValue == base_values[aid]
        assert (native.dynamicAttribute.min, native.dynamicAttribute.max) == (source["min"], source["max"])
        assert (native.minMod, native.maxMod) == (source["min"], source["max"])
        assert native.minValue <= value <= native.maxValue
        native.value = value
        # Pyfa clamps out-of-range rolls: equality is required, not constructor acceptance.
        assert native.value == value and not native.isInvalid
        receipt.append({"attributeId": aid, "baseValue": native.baseValue,
                        "sdeMinMultiplier": native.dynamicAttribute.min,
                        "sdeMaxMultiplier": native.dynamicAttribute.max,
                        "minimumValue": native.minValue, "maximumValue": native.maxValue, "value": native.value})
    assert module.isMutated and not module.isInvalid
    return module, receipt


def fixed_capture(args):
    fixed_inputs()
    cases = [a for f, _, _ in FIXED for s in ("online", "active") for a in ("--case", name(f, s))]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *cases]
    assert pyfa.main() == 0
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="warp-disrupt-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", *cases]
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue())
        raw = Path(next(line.removeprefix("Raw capture: ") for line in log.getvalue().splitlines()
                        if line.startswith("Raw capture: ")))
        for f, _, _ in FIXED:
            for s in ("online", "active"):
                case_id = name(f, s)
                ref = read(Path(tmp) / f"{case_id}.json")
                save(ROOT / f"cases/ref/legacy/{case_id}.json", ref)
                original = read(raw / case_id / "sde-fit.json")
                proof = {"generator": ref["generator"], "input": read(raw / case_id / "fit-all5.json"),
                         "coverage": [e for e in original["coverage"] if e["effectId"] == 39],
                         "errors": original["errors"], "warnings": original["warnings"],
                         "projection": original["warpDisruption"]["eft-2"],
                         "attributes": {k: v for k, v in original["attributes"].items()
                                        if k.startswith("module.eft-2/")}}
                save(ROOT / f"cases/ref/legacy/warp-disrupt-source/{case_id}.json", proof)
        return raw, pyfa


def bound_capture(args, raw, pyfa):
    import eos.db
    from eos.const import FittingModuleState
    from eos.gamedata import AttributeInfo
    from eos.saveddata.character import Character
    from eos.saveddata.fit import Fit
    from eos.saveddata.ship import Ship
    ids = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    cli = raw / "build/bin/NEngine.Cli/release/NEngine.Cli.dll"
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    gen = read(raw / "capture.json")["generator"]
    for family, hull, result, base, muta, rolls, control in BOUND:
        for state in ("online", "active"):
            case_id = name(family, state)
            fit = Fit(Ship(eos.db.getItem(hull)), case_id)
            fit.character = Character.getAll5()
            module, _ = bound_module(args.sde, result, base, muta, rolls)
            module.state = {"online": FittingModuleState.ONLINE, "active": FittingModuleState.ACTIVE}[state]
            fit.modules.append(module)
            assert module in fit.modules and module.isMutated and not module.isInvalid
            fit.calculateModifiedAttributes()
            input_data = {"hull": hull, "result": result, "base": base, "mutaplasmid": muta,
                          "rolls": rolls, "state": state, "skills": "all5"}
            proof = {"generator": {"tool": "pyfa", "version": "v2.68.0", "data": "3503375",
                                   "sourceArchiveSha256": PYFA_SHA}, "input": input_data,
                     "items": {"ship": pyfa.export_attrs(fit.ship.itemModifiedAttributes, ids),
                               "med:0": pyfa.export_attrs(module.itemModifiedAttributes, ids)},
                     "stats": pyfa.stats(fit)}
            save(ROOT / f"cases/ref/pyfa/warp-disrupt-source/{case_id}.json", proof)
            native = read(raw / name(control, state) / "fit-all5.json")
            native["id"] = case_id
            native["items"][0]["typeId"] = result
            native["items"][0]["mutation"] = {"baseTypeId": base, "mutaplasmidTypeId": muta,
                "attributes": rolls, "ruleVersion": "native-mutated-instance-v2"}
            request, output = raw / f"{case_id}-request.json", raw / f"{case_id}-output.json"
            save(request, native)
            subprocess.run([str(dotnet), str(cli), "sde-fit", "--data",
                            str(args.legacy_root / "artifacts/sde-mutation-index-002"), "--fit", str(request),
                            "--metrics", str(raw / name(control, state) / "metrics.json"),
                            "--out", str(output)], check=True)
            analysis = read(output)
            # Retain every fitted source attribute and actual readout; omit unrelated all5 skill traces.
            analysis["attributes"] = {k: v for k, v in analysis["attributes"].items()
                                      if k.startswith(("ship/", "module.eft-2/"))}
            analysis = {k: analysis[k] for k in ("staticCoverageComplete", "errors", "warnings", "coverage",
                        "warpDisruption", "mutations", "attributes", "metricReadouts")}
            save(ROOT / f"cases/ref/legacy/warp-disrupt-source/{case_id}.json",
                 {"generator": gen, "input": native, "analysis": analysis})


def equal_pair(pair):
    assert pair[0]["stats"] == pair[1]["stats"]
    for path, attrs in pair[0]["items"].items():
        active = pair[1]["items"][path]
        assert all(active[k] == v for k, v in attrs.items())
        assert set(active) - set(attrs) <= {"763"}


def source_proof(proof):
    assert not proof["errors"] and not proof["warnings"]
    entry = [e for e in proof["coverage"] if e["effectId"] == 39]
    assert len(entry) == 1 and entry[0]["status"] == "outside_static_projection"
    for attr in proof["attributes"].values():
        assert not any(s["effectId"] == 39 for s in attr["steps"])
    default = proof["attributes"].get("module.eft-2/763")
    if default:
        assert default["origin"] == "declared_dogma_default" and default["value"] == 0
        assert not default["steps"] and not default["dependencies"]


def validate(sde):
    for family, _, _ in FIXED:
        online, active = [read(ROOT / f"cases/fits/{name(family, s)}.json") for s in ("online", "active")]
        assert "states" not in online
        assert active == dict(online, id=name(family, "active"), states={"med:0": "active"})
        refs = {}
        for source in ("pyfa", "legacy"):
            refs[source] = [read(ROOT / f"cases/ref/{source}/{name(family, s)}.json")
                            for s in ("online", "active")]
            equal_pair(refs[source])
            for ref in refs[source]:
                assert not ref.get("dataMismatch") and not ref.get("comparisonExclusions")
                assert ref["generator"]["version"] == ("v2.68.0" if source == "pyfa" else COMMIT)
        for s in ("online", "active"):
            source_proof(read(ROOT / f"cases/ref/legacy/warp-disrupt-source/{name(family, s)}.json"))
        for aid in PARAMS:
            assert math.isclose(refs["pyfa"][0]["items"]["med:0"][str(aid)],
                                refs["legacy"][0]["items"]["med:0"][str(aid)], rel_tol=1e-9)
        print(family, "genuine paired source controls agree")
    import eos.db
    from eos.const import FittingModuleState
    from eos.gamedata import AttributeInfo
    from eos.saveddata.character import Character
    from eos.saveddata.fit import Fit
    from eos.saveddata.ship import Ship
    pyfa = collector("pyfa")
    ids = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    for family, hull, result, base, muta, rolls, _ in BOUND:
        pyfa_pair, legacy_pair = [], []
        for state in ("online", "active"):
            case_id = name(family, state)
            p = read(ROOT / f"cases/ref/pyfa/warp-disrupt-source/{case_id}.json")
            l = read(ROOT / f"cases/ref/legacy/warp-disrupt-source/{case_id}.json")
            a = l["analysis"]
            assert a["staticCoverageComplete"] and l["generator"]["version"] == COMMIT
            assert p["generator"] == {"tool": "pyfa", "version": "v2.68.0", "data": "3503375",
                                      "sourceArchiveSha256": PYFA_SHA}
            assert p["input"] == {"hull": hull, "result": result, "base": base, "mutaplasmid": muta,
                                  "rolls": {str(k): v for k, v in rolls.items()}, "state": state, "skills": "all5"}
            assert l["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
            source_proof(a)
            assert l["input"]["items"][0]["mutation"] == {"baseTypeId": base,
                "mutaplasmidTypeId": muta, "attributes": {str(k): v for k, v in rolls.items()},
                "ruleVersion": "native-mutated-instance-v2"}
            assert a["mutations"]["eft-2"]["resultTypeId"] == result
            receipt = a["mutations"]["eft-2"]["attributes"]
            assert len(receipt) == len(rolls)
            assert {r["attributeId"]: r["value"] for r in receipt} == rolls
            module, native_receipt = bound_module(sde, result, base, muta, rolls)
            mutation = a["mutations"]["eft-2"]
            assert (mutation["baseTypeId"], mutation["mutaplasmidTypeId"]) == (base, muta)
            assert mutation["source"]["id"] == muta and mutation["source"]["table"] == "dynamicItemAttributes"
            assert mutation["source"]["sourceSha256"] == l["generator"]["sourceSha256"]
            assert [{k: r[k] for k in n} for r, n in zip(receipt, native_receipt)] == native_receipt
            fit = Fit(Ship(eos.db.getItem(hull)), case_id)
            fit.character = Character.getAll5()
            module.state = {"online": FittingModuleState.ONLINE, "active": FittingModuleState.ACTIVE}[state]
            fit.modules.append(module)
            assert module in fit.modules
            fit.calculateModifiedAttributes()
            assert p["items"] == {"ship": pyfa.export_attrs(fit.ship.itemModifiedAttributes, ids),
                                  "med:0": pyfa.export_attrs(module.itemModifiedAttributes, ids)}
            assert p["stats"] == pyfa.stats(fit)
            print(family, state, "official mapping and both native receipts agree", native_receipt)
            values = {k.rsplit("/", 1)[1]: v["value"] for k, v in a["attributes"].items()
                      if k.startswith("module.eft-2/")}
            for aid in (*PARAMS, 50):
                assert math.isclose(p["items"]["med:0"][str(aid)], values[str(aid)], rel_tol=1e-9)
            pyfa_pair.append(p)
            legacy_pair.append({k: v["value"] for k, v in a["attributes"].items()})
        equal_pair(pyfa_pair)
        assert all(legacy_pair[1][k] == v for k, v in legacy_pair[0].items())
        assert set(legacy_pair[1]) - set(legacy_pair[0]) == {"module.eft-2/763"}
        print(family, "genuine native bound mutation controls agree")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--db", type=Path, default=ROOT / ".tools/pyfa-venv/eve.db")
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    audit(args.sde, args.pyfa, args.legacy_root)
    if args.capture:
        raw, pyfa = fixed_capture(args)
        bound_capture(args, raw, pyfa)
    else:
        pyfa = collector("pyfa")
        pyfa.DB = args.db
        pyfa.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    for tid in PUBLISHED:
        effect = eos.db.getItem(tid).effects["warpDisrupt"]
        assert effect.handler.__qualname__ == "Effect39.handler" and effect.activeByDefault
        print(tid, "actual handler", effect.handler.__qualname__)
    validate(args.sde)


if __name__ == "__main__":
    main()
