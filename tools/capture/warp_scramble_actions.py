"""Issue170 genuine effect5934 source controls; no target simulation or FitInput extension.

--capture generates only warp-scramble cases/evidence. Default validates without reference writes.
Native bound rolls are author-selected legal experiments, not authenticated server items.
"""
import argparse
import contextlib
import hashlib
import io
import json
from pathlib import Path
import subprocess
import sys
import tarfile
import tempfile
import zipfile

from warp_disrupt_actions import COMMIT, LEGACY, PYFA_SHA, ROOT, bound_module, collector, equal_pair, read, save

PUBLISHED = [447, 448, 5439, 5443, 5445, 14252, 14254, 14256, 14258, 14260, 14664, 14666,
             14668, 14670, 15887, 15893, 21512, 28518, 40750, 40752, 40754, 40756, 40758,
             40762, 40764, 41061, 47732, 56303]
FIXED = (("conventional", "Rifter", 447), ("named", "Rifter", 5439), ("storyline", "Rifter", 21512),
         ("t2", "Rifter", 448), ("recon", "Keres", 448), ("faction", "Garmur", 14254),
         ("heavy-named", "Raven", 40750), ("heavy", "Raven", 40758),
         ("heavy-faction", "Raven", 40762), ("officer", "Raven", 14670))
BOUND = (("abyssal", "Rifter", 47732, 448, 47730, {6: 7.2, 50: 39.6, 54: 9450}, "t2"),
         ("heavy-abyssal", "Raven", 56303, 40758, 56270, {6: 54, 50: 66, 54: 10500}, "heavy"))
APPLICABLE = {47732: {447, 448, 5439, 5441, 5443, 5445, 14252, 14254, 14256, 14258, 14260,
                      15433, 15887, 15893, 21512, 28518, 41061},
              56303: {14664, 14666, 14668, 14670, 40750, 40752, 40754, 40756, 40758, 40762, 40764}}
RULES = [{"domain": "targetID", "func": "ItemModifier", "modifyingAttributeID": 105,
          "modifiedAttributeID": 104, "operation": 2},
         {"domain": "targetID", "func": "LocationRequiredSkillModifier", "modifyingAttributeID": 1350,
          "modifiedAttributeID": 1349, "operation": 2, "skillTypeID": 3454},
         {"domain": "targetID", "func": "ItemModifier", "modifyingAttributeID": 1470,
          "modifiedAttributeID": 1470, "operation": 7},
         {"domain": "target", "func": "EffectStopper", "effectID": 6441},
         {"domain": "target", "func": "EffectStopper", "effectID": 6442}]
PARAMS = (6, 30, 50, 54, 73, 105, 1350, 1470)


def name(family, state):
    return f"inventory-warp-scramble-{family}-{state}"


def evidence(source, case):
    return ROOT / f"cases/ref/{source}/warp-scramble-source/{case}.json"


def audit(args):
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == read(ROOT / "data/source-lock.json")["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(n):
            return {r["_key"]: r for r in map(json.loads, archive.open(n + ".jsonl"))}
        types, groups, dogma, effects, dynamic = [table(n) for n in
            ("types", "groups", "typeDogma", "dogmaEffects", "dynamicItemAttributes")]
        for entry in archive.namelist():
            exported = args.legacy_root / "artifacts/sde-mutation-index-002" / entry
            if exported.is_file() and entry.endswith(".jsonl"):
                assert exported.read_bytes() == archive.read(entry)
    bearers = sorted(t for t, d in dogma.items() if any(e["effectID"] == 5934 for e in d.get("dogmaEffects", [])))
    assert bearers == sorted(PUBLISHED + [5441, 15433])
    assert [t for t in bearers if types[t].get("published")] == PUBLISHED
    for tid in bearers:
        assert types[tid]["groupID"] == 52 and groups[52]["categoryID"] == 7
        assert dogma[tid]["dogmaEffects"] == dogma[448]["dogmaEffects"]
        assert {e["effectID"] for e in dogma[tid]["dogmaEffects"]} == {13, 16, 3174, 5934}
        assert next(e for e in dogma[tid]["dogmaEffects"] if e["effectID"] == 5934)["isDefault"]
        print("Bearer", tid, types[tid]["name"]["en"], types[tid].get("published"))
    assert effects[5934]["modifierInfo"] == RULES and effects[5934]["effectCategoryID"] == 2
    assert {k: v for k, v in effects[5934].items() if k.endswith("AttributeID")} == {
        "dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54}
    archive_path = args.pyfa.parent / "pyfa-v2.68.0.zip"
    assert hashlib.sha256(archive_path.read_bytes()).hexdigest() == PYFA_SHA
    with zipfile.ZipFile(archive_path) as archive:
        for entry in archive.infolist():
            if not entry.is_dir():
                assert (args.pyfa / entry.filename.removeprefix("Pyfa-2.68.0/")).read_bytes() == archive.read(entry)
    rules = [r for r in dynamic.values() if any(m["resultingType"] in (47732, 56303)
                                               for m in r["inputOutputMapping"])]
    assert sorted(r["_key"] for r in rules) == [47729, 47730, 47731, 56269, 56270, 56271,
                                               85643, 85644, 85645, 85646, 85647, 85648]
    return types, dogma, rules


def fixed_capture(args, types):
    if args.raw:
        pyfa = collector("pyfa")
        pyfa.DB = args.db
        pyfa.bootstrap(args.pyfa, False, args.sde)
        for family, _, _ in FIXED:
            for state in ("online", "active"):
                case = name(family, state)
                ref = read(ROOT / f"cases/ref/legacy/{case}.json")
                save(evidence("legacy", case), {"generator": ref["generator"],
                     "input": read(args.raw / case / "fit-all5.json"),
                     "analysis": source_analysis(read(args.raw / case / "sde-fit.json"))})
        return args.raw, pyfa
    for family, hull, tid in FIXED:
        for state in ("online", "active"):
            case = {"id": name(family, state), "source": "issue #170 effect5934 source control; no recipient",
                    "eft": f"[{hull}, Warp scramble source control]\n{types[tid]['name']['en']}", "skills": "all5"}
            if state == "active":
                case["states"] = {"med:0": "active"}
            save(ROOT / f"cases/fits/{case['id']}.json", case)
    cases = [a for f, _, _ in FIXED for s in ("online", "active") for a in ("--case", name(f, s))]
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *cases]
    assert pyfa.main() == 0
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="warp-scramble-") as tmp:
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
                case = name(f, s)
                ref = read(Path(tmp) / f"{case}.json")
                save(ROOT / f"cases/ref/legacy/{case}.json", ref)
                original = read(raw / case / "sde-fit.json")
                proof = {"generator": ref["generator"], "input": read(raw / case / "fit-all5.json"),
                         "analysis": source_analysis(original)}
                save(evidence("legacy", case), proof)
        return raw, pyfa


def source_analysis(original):
    # Retain every module trace and raw metric; omit unrelated All-5 ship/skill traces.
    result = {k: original[k] for k in ("staticCoverageComplete", "errors", "warnings", "coverage",
                                      "warpDisruption", "mutations", "metricReadouts")}
    result["attributes"] = {k: v for k, v in original["attributes"].items()
                            if k.startswith("module.eft-2/")}
    result["coverage"] = [e for e in original["coverage"] if e["sourceId"] == "module.eft-2"
                          or e["effectId"] in (1410, 3367, 3371, 4620)]
    return result


def verify_source(raw, args):
    archive_bytes = subprocess.check_output(["git", "-C", str(args.legacy_root), "archive", "--format=tar",
        COMMIT, "src", "Directory.Build.props", "global.json", "NuGet.Config", "tests/fixtures"])
    assert (raw / "source.tar").read_bytes() == archive_bytes
    with tarfile.open(raw / "source.tar") as archive:
        for entry in archive.getmembers():
            if entry.isfile():
                assert (raw / "source" / entry.name).read_bytes() == archive.extractfile(entry).read()


def command(args, raw, case, *arguments):
    output = raw / f"{case}.json"
    cmd = [str(args.legacy_root / ".tools/dotnet/dotnet.exe"),
           str(raw / "build/bin/NEngine.Cli/release/NEngine.Cli.dll"), *arguments, "--out", str(output)]
    process = subprocess.run(cmd, capture_output=True, timeout=300)
    assert process.returncode == 0, process.stderr.decode("utf-8-sig", "replace")
    return read(output)


def native_rules(args, raw, types, dogma, rules):
    import eos.db
    published = {t for t, r in types.items() if r.get("published")}
    retained = {p["official"]["_key"]: p for p in read(evidence("legacy", "official-mappings"))} if raw is None else {}
    proofs = []
    for rule in rules:
        mid = rule["_key"]
        assert len(rule["inputOutputMapping"]) == 1 and types[mid]["published"]
        mapping = rule["inputOutputMapping"][0]
        result, applicable = mapping["resultingType"], set(mapping["applicableTypes"])
        assert applicable == APPLICABLE[result]
        for tid in applicable:
            assert types[tid]["groupID"] == 52 and dogma[tid]["dogmaEffects"] == dogma[result]["dogmaEffects"]
        muta = eos.db.getMutaplasmid(mid)
        assert muta.resultingTypeID == result and {i.ID for i in muta.applicableItems} == applicable & published
        assert {a.attributeID for a in muta.attributes} == {6, 50, 54}
        base = 448 if result == 47732 else 40758
        # Probe complete legal midpoint rolls through real native mutators, never a reference formula.
        from eos.saveddata.module import Module
        module = Module(eos.db.getItem(result), baseItem=eos.db.getItem(base), mutaplasmid=muta)
        rolls = {aid: (m.minValue + m.maxValue) / 2 for aid, m in module.mutators.items()}
        _, receipt = bound_module(args.sde, result, base, mid, rolls)
        native = retained[mid]["legacy"] if raw is None else command(
            args, raw, f"rule-{mid}", "sde-mutation-rule", "--data",
            str(args.legacy_root / "artifacts/sde-mutation-index-002"), "--base", str(base), "--mutaplasmid", str(mid))
        assert native["nativeInstanceSupported"] and native["resultTypeId"] == result
        assert (native["baseTypeId"], native["mutaplasmidTypeId"]) == (base, mid)
        assert len(native["attributes"]) == 3
        for actual, p in zip(native["attributes"], receipt):
            assert all(abs(actual[k] - v) < 1e-10 for k, v in p.items() if k != "value")
        proofs.append({"official": rule, "legacy": native, "pyfa": receipt})
        if raw is None:
            assert proofs[-1] == retained[mid]
        print("Complete native mapping", mid, base, result)
    return proofs


def bound_capture(args, raw, pyfa):
    import eos.db
    from eos.const import FittingModuleState
    from eos.gamedata import AttributeInfo
    from eos.saveddata.character import Character
    from eos.saveddata.fit import Fit
    from eos.saveddata.ship import Ship
    ids = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    for family, hull, result, base, mid, rolls, control in BOUND:
        for state in ("online", "active"):
            case = name(family, state)
            fit = Fit(Ship(eos.db.getItem(hull)), case)
            fit.character = Character.getAll5()
            module, receipt = bound_module(args.sde, result, base, mid, rolls)
            module.state = FittingModuleState.ONLINE if state == "online" else FittingModuleState.ACTIVE
            fit.modules.append(module)
            assert module in fit.modules and module.isMutated and not module.isInvalid
            effect = module.item.effects["warpScrambleBlockMWDWithNPCEffect"]
            assert effect.handler.__qualname__ == "Effect5934.handler" and effect.activeByDefault
            fit.calculateModifiedAttributes()
            save(evidence("pyfa", case), {"input": {"result": result, "base": base, "mutaplasmid": mid,
                 "rolls": rolls, "hull": hull, "state": state, "skills": "all5"}, "receipt": receipt,
                 "generator": {"tool": "pyfa", "version": "v2.68.0", "sourceArchiveSha256": PYFA_SHA},
                 "items": {"ship": pyfa.export_attrs(fit.ship.itemModifiedAttributes, ids),
                           "med:0": pyfa.export_attrs(module.itemModifiedAttributes, ids)}, "stats": pyfa.stats(fit)})
            native = read(raw / name(control, state) / "fit-all5.json")
            native["id"] = case
            native["items"][0]["typeId"] = result
            native["items"][0]["mutation"] = {"baseTypeId": base, "mutaplasmidTypeId": mid,
                "attributes": rolls, "ruleVersion": "native-mutated-instance-v2"}
            request = raw / f"{case}-request.json"
            save(request, native)
            analysis = command(args, raw, case, "sde-fit", "--data",
                str(args.legacy_root / "artifacts/sde-mutation-index-002"), "--fit", str(request),
                "--metrics", str(raw / name(control, state) / "metrics.json"))
            save(evidence("legacy", case), {"generator": read(raw / "capture.json")["generator"],
                 "input": native, "analysis": source_analysis(analysis)})


def validate(args, pyfa):
    for family, _, _ in FIXED:
        online, active = [read(ROOT / f"cases/fits/{name(family, s)}.json") for s in ("online", "active")]
        assert "states" not in online
        assert active == dict(online, id=name(family, "active"), states={"med:0": "active"})
        for source in ("pyfa", "legacy"):
            pair = [read(ROOT / f"cases/ref/{source}/{name(family, s)}.json") for s in ("online", "active")]
            equal_pair(pair)
            assert all(not p.get("dataMismatch") and not p.get("comparisonExclusions") for p in pair)
    for family, base in [(f, t) for f, _, t in FIXED] + [(b[0], b[3]) for b in BOUND]:
        pair = []
        for state in ("online", "active"):
            case = name(family, state)
            p = read(evidence("pyfa", case)) if family in {b[0] for b in BOUND} else read(
                ROOT / f"cases/ref/pyfa/{case}.json")
            l = read(evidence("legacy", case))
            a = l["analysis"]
            assert a["staticCoverageComplete"] and not a["errors"] and not a["warnings"]
            assert l["generator"]["version"] == COMMIT
            assert l["generator"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
            projection = a["warpDisruption"]["eft-2"]
            expected = [{"domain": r["domain"], "function": r["func"],
                         "sourceAttribute": r.get("modifyingAttributeID"),
                         "targetAttribute": r.get("modifiedAttributeID"), "operation": r.get("operation"),
                         "requiredSkillType": r.get("skillTypeID"), "stoppedEffect": r.get("effectID")}
                        for r in RULES]
            assert projection["targetRules"] == expected and projection["active"] == (state == "active")
            assert [e["effectId"] for e in projection["stoppedEffects"]] == [6441, 6442]
            assert projection["activationBlockStrength"] == projection["targetVelocityMultiplier"] == 1
            assert [c["status"] for c in a["coverage"] if c["effectId"] == 5934] == ["outside_static_projection"]
            for trace in a["attributes"].values():
                assert all(s["effectId"] != 5934 for s in trace["steps"])
            for aid in PARAMS:
                trace = a["attributes"][f"module.eft-2/{aid}"]
                assert abs(p["items"]["med:0"][str(aid)] - trace["value"]) < 1e-9
                if aid in (1350, 1470):
                    assert trace["origin"] == f"typeDogma:{base}:{aid}" and trace["value"] == 1
                    assert not trace["steps"] and not trace["dependencies"]
            if "receipt" in p:
                receipt = a["mutations"]["eft-2"]
                assert receipt["ruleVersion"] == "native-mutated-instance-v2"
                assert len(receipt["attributes"]) == len(p["receipt"]) == 3
                assert [{k: r[k] for k in n} for r, n in zip(receipt["attributes"], p["receipt"])] == p["receipt"]
            pair.append((p, a))
        equal_pair([v[0] for v in pair])
        online, active = [v[1]["attributes"] for v in pair]
        assert all(active[k]["value"] == v["value"] for k, v in online.items())
        assert set(active) - set(online) == {"module.eft-2/763"}
        default = active["module.eft-2/763"]
        assert default["origin"] == "declared_dogma_default" and default["value"] == 0
        assert not default["steps"] and not default["dependencies"]
        print(family, "genuine paired source values unchanged; raw active drain retained")
    import eos.db
    from eos.const import FittingModuleState
    from eos.gamedata import AttributeInfo
    from eos.saveddata.character import Character
    from eos.saveddata.fit import Fit
    from eos.saveddata.ship import Ship
    ids = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    for family, hull, result, base, mid, rolls, _ in BOUND:
        for state in ("online", "active"):
            p = read(evidence("pyfa", name(family, state)))
            a = read(evidence("legacy", name(family, state)))["analysis"]
            module, receipt = bound_module(args.sde, result, base, mid, rolls)
            fit = Fit(Ship(eos.db.getItem(hull)), name(family, state))
            fit.character = Character.getAll5()
            module.state = FittingModuleState.ONLINE if state == "online" else FittingModuleState.ACTIVE
            fit.modules.append(module)
            assert module in fit.modules and module.isMutated and not module.isInvalid
            fit.calculateModifiedAttributes()
            assert p["receipt"] == receipt
            assert p["items"] == {"ship": pyfa.export_attrs(fit.ship.itemModifiedAttributes, ids),
                                  "med:0": pyfa.export_attrs(module.itemModifiedAttributes, ids)}
            assert p["stats"] == pyfa.stats(fit)
            native = a["mutations"]["eft-2"]
            assert (native["resultTypeId"], native["baseTypeId"], native["mutaplasmidTypeId"]) == (result, base, mid)
            assert native["source"]["sourceSha256"] == read(ROOT / "data/source-lock.json")["sha256"]
            print(family, state, "native receipt and real API replay agree")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--raw", type=Path, help="Reuse verified actual fixed capture outputs with --capture")
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--db", type=Path, default=ROOT / ".tools/pyfa-venv/eve.db")
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    types, dogma, rules = audit(args)
    if args.capture:
        raw, pyfa = fixed_capture(args, types)
        verify_source(raw, args)
        mappings = native_rules(args, raw, types, dogma, rules)
        save(evidence("legacy", "official-mappings"), mappings)
        bound_capture(args, raw, pyfa)
    else:
        pyfa = collector("pyfa")
        pyfa.DB = args.db
        pyfa.bootstrap(args.pyfa, False, args.sde)
        native_rules(args, None, types, dogma, rules)
    import eos.db
    for tid in PUBLISHED:
        effect = eos.db.getItem(tid).effects["warpScrambleBlockMWDWithNPCEffect"]
        assert effect.handler.__qualname__ == "Effect5934.handler" and effect.activeByDefault
    validate(args, pyfa)


if __name__ == "__main__":
    main()
