"""#571: ancillary remote armor fitted sources; preserve legacy's loaded source84 disagreement.

Use pinned Pyfa's venv Python with --sde/--pyfa/--db. --capture generates only this batch;
otherwise repeat the census/source audit and actual Pyfa calls against retained captures.
No recipient, charge consumption, reload, or runtime timing simulation is performed.
"""
import argparse
import ast
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile

from pyfa_source_audit import PYFA_SHA, verify
from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

BEARERS = (41476, 41477, 41478, 41479)
PARAMS = (6, 73, 84, 54, 2044, 1886, 56, 1795)
DIRECTORY = "ancillary-armor-source"


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    assert hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(args.sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        effects, types, groups, dogma, dynamic, attributes = (table(n) for n in
            ("dogmaEffects", "types", "groups", "typeDogma", "dynamicItemAttributes", "dogmaAttributes"))
    effect = effects[6651]
    assert effect["effectCategoryID"] == 2 and effect["isAssistance"] and not effect["isOffensive"]
    assert effect["guid"] == "effects.RemoteArmourRepair" and not effect["published"]
    assert not any(effect.get(k) for k in ("modifierInfo", "preExpression", "postExpression"))
    assert {k: v for k, v in effect.items() if k.endswith("AttributeID")} == {
        "dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54,
        "falloffAttributeID": 2044, "resistanceAttributeID": 2116}
    assert sorted(t for t, d in dogma.items() if any(e["effectID"] == 6651
                  for e in d.get("dogmaEffects", []))) == list(BEARERS)
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1698
        assert groups[1698]["categoryID"] == 7 and not types[tid].get("isDynamicType", False)
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6651}
            for e in ((12, 16, 3200, 6651, 6953) if tid == 41477 else (12, 16, 3200, 6651))]
        attrs = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert all(a in attrs for a in PARAMS)
        assert (attrs[1886], attrs[1795], attrs[604]) == (3, 60000, 916)
    assert not any(set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS
                   for d in dynamic.values() for m in d["inputOutputMapping"])
    assert types[28668]["groupID"] == 916 and groups[916]["categoryID"] == 8
    assert not dogma[28668].get("dogmaEffects")
    bonuses = {str(k): e for k, e in effects.items()
               if any(m.get("groupID") == 1698 for m in e.get("modifierInfo", []))}
    assert set(bonuses) == {"2135", "6373", "6956", "6957"}
    verify(args.pyfa)
    source = (args.pyfa / "eos/effects.py").read_text(encoding="utf-8")
    handler = next(n for n in ast.parse(source).body if isinstance(n, ast.ClassDef) and n.name == "Effect6651")
    module = (args.pyfa / "eos/saveddata/module.py").read_text(encoding="utf-8")
    derived = next(n for n in ast.walk(ast.parse(module))
                   if isinstance(n, ast.FunctionDef) and n.name == "getRepAmountParameters")
    frozen = {}
    for file in ("EveFitting.cs", "EveRepairs.cs", "EveAncillaryRepairs.cs"):
        content = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
            f"{COMMIT}:src/NEngine.Core/Dogma/{file}"])
        frozen[file] = hashlib.sha256(content).hexdigest()
    return types, {"sdeSha256": lock["sha256"], "pyfaArchiveSha256": PYFA_SHA, "legacyCommit": COMMIT,
        "effect": effect, "bearers": {str(t): {"type": types[t], "dogma": dogma[t]} for t in BEARERS},
        "paste": {"type": types[28668], "dogma": dogma[28668]},
        "sourceDefinitions": {str(a): attributes[a] for a in (84, 1886)},
        "mutationMappings": [], "independentGroupModifiers": bonuses, "legacySourceSha256": frozen,
        "pyfaHandler": ast.get_source_segment(source, handler),
        "pyfaDerivedAmount": ast.get_source_segment(module, derived)}


def inputs(types):
    for hull, tid in zip(("Rifter", "Vexor", "Dominix", "Revelation", "Exequror"), (*BEARERS, 41477)):
        for loaded in (False, True):
            for state in (("active", "overload") if hull == "Exequror" else ("online", "active")):
                fuel = "loaded" if loaded else "empty"
                name = f"inventory-ancillary-armor-{hull.lower()}-{tid}-{fuel}-{state}"
                charge = ", Nanite Repair Paste" if loaded else ""
                yield {"id": name, "source": "issue #571 fitted source; loaded84 adopts Pyfa, not legacy",
                    "eft": f"[{hull}, Ancillary source]\n{types[tid]['name']['en']}{charge}", "skills": "all5",
                    "states": {"high:0": state}}


def observed(pyfa, case, sde):
    from eos.effects import Effect6651
    calls = []

    def trace(frame, event, _):
        if event == "call" and frame.f_code is Effect6651.handler.__code__:
            calls.append(list(frame.f_locals["context"]))

    previous = sys.getprofile()
    try:
        sys.setprofile(trace)
        fit, entities, _ = pyfa.parse_fit(case, sde)
    finally:
        sys.setprofile(previous)
    module = entities["high:0"]
    assert len(fit.modules) == 1 and module.fits(fit) and not fit.ignoreRestrictions
    assert not fit._armorRr and not fit._armorRrPreSpool and not fit._armorRrFullSpool
    ids = {a.name: a.ID for a in module.item.attributes.values()}
    attrs = pyfa.export_attrs(module.itemModifiedAttributes, ids)
    # These are actual derived API observations, never replacements for source84 answers.
    derived = {str(delay): {k: getattr(amount, k) for k in ("shield", "armor", "hull", "capacitor")}
               for delay, amount in module.getRepAmountParameters().items()}
    assert attrs == pyfa.export_attrs(module.itemModifiedAttributes, ids)
    return {"input": case, "handlerContexts": calls, "chargeTypeId": module.charge.ID if module.charge else None,
        "sourceAttributes": {str(a): attrs[str(a)] for a in PARAMS}, "derivedRepAmountParameters": derived}


def capture(args, cases, pyfa):
    for case in cases:
        save(ROOT / f"cases/fits/{case['id']}.json", case)
    batch = [a for c in cases for a in ("--case", c["id"])]
    with tempfile.TemporaryDirectory(prefix="ancillary-armor-pyfa-") as staging:
        pyfa.ROOT = Path(staging)
        for case in cases:
            save(pyfa.ROOT / f"cases/fits/{case['id']}.json", case)
        sys.argv = ["capture.py", "--pyfa", str(args.pyfa), "--sde", str(args.sde), *batch]
        assert pyfa.main() == 0
        for case in cases:
            shutil.copyfile(pyfa.ROOT / f"cases/ref/pyfa/{case['id']}.json",
                            ROOT / f"cases/ref/pyfa/{case['id']}.json")
    with tempfile.TemporaryDirectory(prefix="ancillary-armor-legacy-") as output:
        command = [sys.executable, str(ROOT / "tools/capture/legacy/capture.py"),
                   "--legacy-root", str(args.legacy_root), "--output", output, "--workers", "2", *batch]
        result = subprocess.run(command, check=True, stdout=subprocess.PIPE, encoding="utf-8")
        print(result.stdout)
        raw = Path(re.search(r"Raw capture: (.+)", result.stdout)[1].strip())
        assert not read(raw / "failures.json"), f"Missing genuine legacy controls: {raw}"
        for case in cases:
            name = case["id"]
            ref = read(Path(output) / f"{name}.json")
            save(ROOT / f"cases/ref/legacy/{name}.json", ref)
            original = raw / name / "sde-fit.json"
            analysis = read(original)
            attrs = {k: v for k, v in analysis["attributes"].items() if k.startswith("module.eft-2/")}
            pending = [d for a in attrs.values() for d in a["dependencies"]]
            while pending:
                key = pending.pop()
                if key not in attrs:
                    attrs[key] = analysis["attributes"][key]
                    pending.extend(attrs[key]["dependencies"])
            save(ROOT / f"cases/ref/legacy/{DIRECTORY}/{name}.json", {
                "generator": ref["generator"], "rawSha256": hashlib.sha256(original.read_bytes()).hexdigest(),
                "input": read(raw / name / "fit-all5.json"), "attributes": attrs,
                "coverage": [e for e in analysis["coverage"] if e["effectId"] == 6651],
                "repairs": analysis["repairs"], "staticCoverageComplete": analysis["staticCoverageComplete"],
                "errors": analysis["errors"], "warnings": analysis["warnings"]})


def validate(args, cases, pyfa):
    controls = {}
    for case in cases:
        name, state = case["id"], case["states"]["high:0"]
        loaded = "-loaded-" in name
        assert read(ROOT / f"cases/fits/{name}.json") == case
        control = observed(pyfa, case, args.sde)
        assert control["handlerContexts"] == ([] if state == "online" else [["module"]])
        assert control["chargeTypeId"] == (28668 if loaded else None)
        path = ROOT / f"cases/ref/pyfa/{DIRECTORY}/{name}.json"
        if args.capture:
            save(path, control)
        assert read(path) == control
        refs = {s: read(ROOT / f"cases/ref/{s}/{name}.json") for s in ("pyfa", "legacy")}
        for source, ref in refs.items():
            assert not ref.get("dataMismatch") and not ref.get("comparisonExclusions")
            assert ref["generator"]["data"] == "3503375"
            assert ref["generator"]["version"] == (COMMIT if source == "legacy" else "v2.68.0")
            assert all(ref["stats"][f"repair.{layer}_hp_s"] == 0 for layer in ("armor", "shield"))
        proof = read(ROOT / f"cases/ref/legacy/{DIRECTORY}/{name}.json")
        assert proof["generator"] == refs["legacy"]["generator"]
        assert proof["staticCoverageComplete"] and not proof["errors"] and not proof["warnings"]
        native, = proof["input"]["items"]
        assert native["chargeTypeId"] == control["chargeTypeId"] and native["online"]
        assert native["active"] == (state != "online") and native["overheated"] == (state == "overload")
        coverage, = proof["coverage"]
        assert coverage["status"] == "outside_static_projection"
        p, l = (refs[s]["items"]["high:0"] for s in ("pyfa", "legacy"))
        for aid in PARAMS:
            key = str(aid)
            assert control["sourceAttributes"][key] == p[key]
            assert proof["attributes"][f"module.eft-2/{aid}"]["value"] == l[key]
            if aid != 84 or not loaded:
                assert abs(p[key] - l[key]) <= 1e-9 * max(1, abs(p[key]))
        source_steps = proof["attributes"]["module.eft-2/84"]["steps"]
        assert any(s["effectId"] == 6651 for s in source_steps) == loaded
        steps = {s["effectId"] for a in proof["attributes"].values() for s in a["steps"]}
        assert (3200 in steps) == (state == "overload")
        if "-exequror-" in name:
            assert {2135, 6373, 6953} <= steps
        # Verify the disagreement without changing either capture or manufacturing a reference.
        assert abs(l["84"] - p["84"] * (p["1886"] if loaded else 1)) < 1e-9
        derived = control["derivedRepAmountParameters"]
        assert bool(derived) == (state != "online")
        if derived:
            amount, = derived.values()
            assert abs(amount["armor"] - l["84"]) < 1e-9
        assert proof["repairs"]["eft-2"]["payload"]["amount"] == l["84"]
        controls[name] = control
        print(name, "legacy loaded source84 differs" if loaded else "source84 agrees")
    for name, control in controls.items():
        if "-loaded-" in name:
            empty = controls[name.replace("-loaded-", "-empty-")]
            assert control["sourceAttributes"] == empty["sourceAttributes"]
        if name.endswith("-active") and "-exequror-" not in name:
            online = controls[name.removesuffix("active") + "online"]
            assert control["sourceAttributes"] == online["sourceAttributes"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--sde", type=Path, required=True)
    parser.add_argument("--pyfa", type=Path, required=True)
    parser.add_argument("--db", type=Path, required=True)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    args = parser.parse_args()
    types, evidence = audit(args)
    path = ROOT / f"cases/ref/legacy/{DIRECTORY}/audit.json"
    if args.capture:
        save(path, evidence)
    assert read(path) == evidence
    cases, pyfa = list(inputs(types)), collector("pyfa")
    pyfa.DB = args.db
    if args.capture:
        capture(args, cases, pyfa)
    else:
        pyfa.bootstrap(args.pyfa, False, args.sde)
    validate(args, cases, pyfa)


if __name__ == "__main__":
    main()
