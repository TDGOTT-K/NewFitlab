"""#153 genuine NOS/neut source captures through unchanged supported reference APIs.

Only active NOS attribute6 differs by the approved assumed-credit representation.
Native Abyssal receipts are supporting evidence, not case protocol extensions or C6 support.
"""
import argparse
import contextlib
import hashlib
import io
import math
from pathlib import Path
import subprocess
import sys
import tempfile

from energy_source_audit import BOUND, PARAMS, PUBLISHED, audit, controls, proof, require
from warp_disrupt_actions import COMMIT, LEGACY, PYFA_SHA, ROOT, collector, read, save


def name(family, state):
    return f"inventory-energy-{family}-{state}"


def states(family):
    return ("online", "active", "overload") if family in ("13001", "13003") else ("online", "active")


def observed(calculate):
    calls = []
    def trace(frame, event, _):
        if event != "call" or frame.f_code.co_name != "handler":
            return
        vals = frame.f_locals
        effect = vals.get("kwargs", {}).get("effect")
        if getattr(effect, "ID", None) in PUBLISHED:
            src = vals["src"]
            calls.append({"effectId": effect.ID, "handler": effect.handler.__qualname__,
                          "context": list(vals["context"]), "typeId": src.item.ID, "state": int(src.state)})
    sys.setprofile(trace)
    try:
        result = calculate()
    finally:
        sys.setprofile(None)
    return result, calls


def fixed_capture(args, rows, types):
    ids = []
    for family, hull, tid, extra in rows:
        for state in states(family):
            case = {"id": name(family, state), "source": "issue #153 fitted energy source; no recipient",
                    "eft": f"[{hull}, S2 source control]\n{types[tid]['name']['en']}{extra}", "skills": "all5"}
            if state != "online":
                case["states"] = {"high:0": state}
            save(ROOT / f"cases/fits/{case['id']}.json", case)
            ids.extend(("--case", case["id"]))
    pyfa = collector("pyfa")
    pyfa.DB = args.db
    sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde),
                "--warp-speed", "--cargo-capacity", "--lock-times", *ids]
    require(pyfa.main() == 0, "Missing genuine Pyfa capture")
    legacy = collector("legacy")
    with tempfile.TemporaryDirectory(prefix="energy-") as tmp:
        sys.argv = ["capture.py", "--legacy-root", str(args.legacy_root), "--output", tmp,
                    "--workers", "2", "--warp-speed", "--cargo-capacity", "--lock-times", *ids]
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            legacy.main()
        print(log.getvalue(), flush=True)
        raw = Path(next(l.removeprefix("Raw capture: ") for l in log.getvalue().splitlines()
                        if l.startswith("Raw capture: ")))
        require(not read(raw / "failures.json"), f"Missing genuine legacy route: {raw}")
        for family, *_ in rows:
            for state in states(family):
                cid = name(family, state)
                ref = read(Path(tmp) / f"{cid}.json")
                save(ROOT / f"cases/ref/legacy/{cid}.json", ref)
                save(ROOT / f"cases/ref/legacy/energy-source/{cid}.json",
                     {"generator": ref["generator"], "input": read(raw / cid / "fit-all5.json"),
                      "analysis": proof(read(raw / cid / "sde-fit.json"))})
    print("Raw unchanged CLI receipts:", raw, flush=True)
    return raw, pyfa


def fixed_receipts(pyfa, rows, record):
    for family, _, tid, _ in rows:
        for state in states(family):
            cid = name(family, state)
            case = read(ROOT / f"cases/fits/{cid}.json")
            (fit, entities, _), calls = observed(lambda: pyfa.parse_fit(case))
            pyfa.stats(fit)
            from eos.gamedata import AttributeInfo
            import eos.db
            attrs = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
            receipt = {"generator": {"tool": "pyfa", "version": "v2.68.0", "data": "3503375",
                                     "sourceArchiveSha256": PYFA_SHA},
                       "input": case, "dispatch": calls,
                       "sourceAttributes": pyfa.export_attrs(entities["high:0"].itemModifiedAttributes, attrs)}
            path = ROOT / f"cases/ref/pyfa/energy-source/{cid}.json"
            if record:
                save(path, receipt)
            else:
                require(read(path) == receipt, f"{cid}: actual Pyfa dispatch/readout changed")


def native_module(result, base, muta, tables):
    import eos.db
    from eos.saveddata.module import Module
    types, dogma, rules = tables
    rule = rules[muta]
    mapping = [m for m in rule["inputOutputMapping"] if base in m["applicableTypes"]]
    require(len(mapping) == 1 and mapping[0]["resultingType"] == result, "Official mutation binding")
    require(types[base]["groupID"] == types[result]["groupID"]
            and dogma[base]["dogmaEffects"] == dogma[result]["dogmaEffects"], "Bound module signature")
    m = eos.db.getMutaplasmid(muta)
    require(m.resultingTypeID == result, "Actual Pyfa mutation output")
    published = {t for t in mapping[0]["applicableTypes"] if types[t].get("published")}
    require({i.ID for i in m.applicableItems} == published, "Actual Pyfa mutation applicability")
    official = {a["_key"]: a for a in rule["attributeIDs"]}
    require({a.attributeID: (a.min, a.max) for a in m.attributes} == {
        k: (v["min"], v["max"]) for k, v in official.items()}, "Actual mutation ranges")
    module = Module(eos.db.getItem(result), baseItem=eos.db.getItem(base), mutaplasmid=m)
    require(set(module.mutators) == set(official), "Complete mutation attributes")
    # Authored 1.02 multiplier inputs, not calculated reference answers; every attribute is non-neutral.
    rolls, receipt = {}, []
    for aid in sorted(official):
        native, source = module.mutators[aid], official[aid]
        value = native.baseValue * 1.02
        require(native.minValue <= value <= native.maxValue, "Legitimate authored absolute roll")
        native.value = value
        require(native.value == value and not native.isInvalid, "Actual Pyfa roll admission")
        rolls[aid] = value
        receipt.append({"attributeId": aid, "baseValue": native.baseValue, "value": value,
                        "sdeMinMultiplier": source["min"], "sdeMaxMultiplier": source["max"],
                        "minimumValue": native.minValue, "maximumValue": native.maxValue})
    require(module.isMutated and not module.isInvalid, "Actual bound module admission")
    return module, rolls, receipt


def bound_controls(args, raw, pyfa, tables):
    import eos.db
    from eos.const import FittingModuleState
    from eos.gamedata import AttributeInfo
    from eos.saveddata.character import Character
    from eos.saveddata.fit import Fit
    from eos.saveddata.ship import Ship
    attrs = {a.name: a.ID for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    for result, base, muta, hull in BOUND:
        for state in ("online", "active"):
            cid = name(str(result), state)
            fit = Fit(Ship(eos.db.getItem(hull)), cid)
            fit.character = Character.getAll5()
            module, rolls, receipt = native_module(result, base, muta, tables)
            module.state = FittingModuleState.ACTIVE if state == "active" else FittingModuleState.ONLINE
            require(module.isValidState(module.state), "Bound source state admission")
            fit.modules.append(module)
            require(module in fit.modules, "Retained bound source")
            _, calls = observed(fit.calculateModifiedAttributes)
            stats = pyfa.stats(fit)
            p = {"generator": {"tool": "pyfa", "version": "v2.68.0", "data": "3503375",
                               "sourceArchiveSha256": PYFA_SHA}, "input": {
                    "hull": hull, "result": result, "base": base, "mutaplasmid": muta,
                    "rolls": rolls, "state": state, "skills": "all5"}, "mutationReceipt": receipt,
                 "items": {"ship": pyfa.export_attrs(fit.ship.itemModifiedAttributes, attrs),
                           "high:0": pyfa.export_attrs(module.itemModifiedAttributes, attrs)},
                 "stats": stats, "dispatch": calls}
            path = ROOT / f"cases/ref/pyfa/energy-source/{cid}.json"
            if not args.capture:
                require(read(path) == readback(p), f"{cid}: actual bound Pyfa evidence changed")
                continue
            save(path, p)
            native = read(raw / name(str(base), state) / "fit-all5.json")
            native["id"] = cid
            native["items"][0].update(typeId=result, mutation={"baseTypeId": base, "mutaplasmidTypeId": muta,
                "attributes": rolls, "ruleVersion": "native-mutated-instance-v2"})
            request, output = raw / f"{cid}-request.json", raw / f"{cid}-output.json"
            save(request, native)
            subprocess.run([str(args.legacy_root / ".tools/dotnet/dotnet.exe"),
                str(raw / "build/bin/NEngine.Cli/release/NEngine.Cli.dll"), "sde-fit", "--data",
                str(args.legacy_root / "artifacts/sde-mutation-index-002"), "--fit", str(request),
                "--metrics", str(raw / name(str(base), state) / "metrics.json"), "--out", str(output)], check=True)
            save(ROOT / f"cases/ref/legacy/energy-source/{cid}.json",
                 {"generator": read(raw / "capture.json")["generator"], "input": native,
                  "analysis": proof(read(output))})


def readback(value):
    import json
    return json.loads(json.dumps(value))


def validate(rows, tables):
    import eos.db
    types, dogma, rules = tables
    for tid in [t for p in PUBLISHED.values() for t in p]:
        effect = 6197 if tid in PUBLISHED[6197] else 6187
        handler = eos.db.getItem(tid).effects[
            "energyNosferatuFalloff" if effect == 6197 else "energyNeutralizerFalloff"]
        require(handler.ID == effect and handler.activeByDefault
                and handler.handler.__qualname__ == f"Effect{effect}.handler", "Actual whole-family handler")
    for muta, rule in rules.items():
        m = eos.db.getMutaplasmid(muta)
        mapping = rule["inputOutputMapping"][0]
        require(m.resultingTypeID == mapping["resultingType"] and {i.ID for i in m.applicableItems} ==
                {t for t in mapping["applicableTypes"] if types[t].get("published")}, "Complete native mappings")
        require({a.attributeID: (a.min, a.max) for a in m.attributes} == {
            a["_key"]: (a["min"], a["max"]) for a in rule["attributeIDs"]}, "Complete native mutation ranges")
    families = [(f, tid, False) for f, _, tid, _ in rows] + [(str(r), r, True) for r, *_ in BOUND]
    for family, tid, bound in families:
        effect = 6197 if tid in PUBLISHED[6197] else 6187
        amount = 90 if effect == 6197 else 97
        pairs = []
        for state in states(family):
            cid = name(family, state)
            p = read(ROOT / f"cases/ref/pyfa/{'energy-source/' if bound else ''}{cid}.json")
            dispatch = p if bound else read(ROOT / f"cases/ref/pyfa/energy-source/{cid}.json")
            l = read(ROOT / f"cases/ref/legacy/energy-source/{cid}.json")
            a = l["analysis"]
            require(a["staticCoverageComplete"] and not a["errors"] and not a["warnings"], f"{cid}: legacy admission")
            require(l["generator"]["version"] == COMMIT and p["generator"]["version"] == "v2.68.0"
                    and not p.get("dataMismatch"), "Capture provenance/drift")
            require(bool(dispatch["dispatch"]) == (state != "online") and all(
                c["effectId"] == effect and c["context"] == ["module"] and c["typeId"] == tid
                for c in dispatch["dispatch"]), f"{cid}: real unchanged Pyfa dispatch")
            require(len(a["coverage"]) == 1 and a["coverage"][0]["status"] ==
                    ("inactive_state" if state == "online" else "outside_static_projection"), "Legacy dispatch")
            source = {k.rsplit("/", 1)[1]: v["value"] for k, v in a["attributes"].items()
                      if k.startswith("module.eft-2/")}
            for trace in a["attributes"].values():
                require(not any(s["effectId"] in PUBLISHED for s in trace["steps"]), "Unexpected source write")
            for aid in (6, 73, 54, 2044, amount):
                actual = p["items"]["high:0"][str(aid)]
                if effect == 6197 and state != "online" and aid == 6:
                    require(actual == -p["items"]["high:0"]["90"] and source["6"] == 0,
                            "Preserved raw NOS credit vs actual activation cost")
                else:
                    require(math.isclose(actual, source[str(aid)], rel_tol=1e-9), f"{cid}/{aid}: disagreement")
            projection = a["energy"]["eft-2"]
            require(not projection["fullCombatSupported"] and projection["capacitorPerCycle"] == source["6"]
                    and projection["amountGj"] == source[str(amount)], "Real fitted energy readout")
            if bound:
                require(a["mutations"]["eft-2"]["resultTypeId"] == tid, "Legacy bound output")
                require({r["attributeId"]: r["value"] for r in a["mutations"]["eft-2"]["attributes"]} ==
                        {int(k): v for k, v in p["input"]["rolls"].items()}, "Legacy actual mutation receipt")
            pairs.append((p, source))
        for p, source in pairs[1:2]:
            require(all(source[k] == v for k, v in pairs[0][1].items()), "Activation changed canonical source")
            for path, attrs in pairs[0][0]["items"].items():
                require(all(p["items"][path][k] == v for k, v in attrs.items()
                            if not (path == "high:0" and k == "6" and effect == 6197)),
                        "Activation changed another raw static attribute")
            require(p["stats"] == pairs[0][0]["stats"], "Activation changed scoped static statistics")
        if len(pairs) == 3:
            require(pairs[2][1]["73"] < pairs[1][1]["73"] and any(s["effectId"] == 3002 for s in
                    read(ROOT / f"cases/ref/legacy/energy-source/{name(family, 'overload')}.json")
                    ["analysis"]["attributes"]["module.eft-2/73"]["steps"]), "Independent overload modifier")
        print("Validated genuine source controls", family, flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--db", type=Path, default=ROOT / ".tools/pyfa-venv/eve.db")
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    tables = audit(args)
    rows = controls(*tables[:2])
    raw = None
    if args.capture:
        raw, pyfa = fixed_capture(args, rows, tables[0])
    else:
        pyfa = collector("pyfa")
        pyfa.DB = args.db
        pyfa.bootstrap(args.pyfa, False, args.sde)
    fixed_receipts(pyfa, rows, args.capture)
    bound_controls(args, raw, pyfa, tables)
    validate(rows, tables)


if __name__ == "__main__":
    main()
