"""Audit effect1738 using unchanged references and the existing #180 paired captures.

Run with the pinned Pyfa venv and --sde/--pyfa/--db paths. --retain-raw PATH retains
source receipts from the original legacy capture, without rewriting any reference answers.
Otherwise validate the retained receipts and repeat actual Pyfa fitted-source dispatch.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import zipfile

import pyfa_source_audit

ROOT = Path(__file__).resolve().parents[2]
COMMIT = "53ac75391ce1673a2fb591e676a351d10ef51c26"
BEARERS = (3581, 22175, 22177, *range(22325, 22340, 2), 27014, 27019, 30832, 30834,
           33375, 41533, 41534, 48781, 49791, 72879, 85750, 93912)
PUBLISHED = (3581, 22175, 22177, 30832, 30834, 41533, 41534, 49791, 85750, 93912)
INTEGRATED = {41533: (25, 30), 41534: (35, 40), 49791: (31, 36), 93912: (35, 40)}
PARAMS = (6, 54, 73, 902, 1909, 1910, 1911)
SOURCES = ("Dogma/EveStaticUtilityActivation.cs", "Dogma/EveFitting.cs", "Hacking.cs",
           "Dogma/EveHackingModules.cs")


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def require(condition, message):
    if not condition:
        raise ValueError(message)


def audit(args):
    lock = read(ROOT / "data/source-lock.json")
    require(hashlib.sha256(args.sde.read_bytes()).hexdigest() == lock["sha256"], "Pinned complete SDE")
    with zipfile.ZipFile(args.sde) as archive:
        def table(name):
            return {r["_key"]: r for r in map(json.loads, archive.open(name + ".jsonl"))}
        types, groups, dogma, effects = (table(n) for n in ("types", "groups", "typeDogma", "dogmaEffects"))
    bearers = tuple(sorted(t for t, d in dogma.items() if any(
        e["effectID"] == 1738 for e in d.get("dogmaEffects", []))))
    require(bearers == BEARERS, "Complete 23-bearer inventory")
    require(tuple(t for t in bearers if types[t]["published"]) == PUBLISHED, "Ten published bearers")
    effect = effects[1738]
    require(effect == {
        "_key": 1738, "disallowAutoRepeat": False, "dischargeAttributeID": 6,
        "durationAttributeID": 73, "effectCategoryID": 2, "electronicChance": False,
        "guid": "effects.TargetScan", "isAssistance": False, "isOffensive": False,
        "isWarpSafe": False, "name": "doHacking", "propulsionChance": False,
        "published": False, "rangeAttributeID": 54, "rangeChance": False}, "Complete effect metadata")
    for tid in bearers:
        require(groups[types[tid]["groupID"]]["categoryID"] == 7, "Module-only bearers")
        require(sorted(dogma[tid]["dogmaEffects"], key=lambda e: e["effectID"]) == [
            {"effectID": 13, "isDefault": False}, {"effectID": 16, "isDefault": False},
            {"effectID": 1738, "isDefault": True}], "Independent slot/online effects")
    require(all(types[t]["groupID"] == 538 for t in PUBLISHED), "Published analyzer group")
    print("Complete effect:", json.dumps(effect, sort_keys=True))
    print("All bearers:", bearers, "published:", PUBLISHED)
    source_hashes = {}
    for file in SOURCES:
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/{file}"])
        source_hashes[file] = hashlib.sha256(source).hexdigest()
    pyfa_source_audit.verify(args.pyfa)
    return source_hashes


def retain(raw, source_hashes):
    generator = read(raw / "capture.json")["generator"]
    dll = raw / "build/bin/NEngine.Cli/release/NEngine.Core.dll"
    require(hashlib.sha256(dll.read_bytes()).hexdigest() == generator["coreDllSha256"], "Frozen DLL")
    for tid in PUBLISHED:
        for state in ("online", "active"):
            case_id = f"inventory-hacking-{tid}-{state}"
            path = raw / case_id / "sde-fit.json"
            output = read(path)
            # Preserve actual module traces and their complete dependency closure, without recomputing values.
            attributes = {k: v for k, v in output["attributes"].items() if k.startswith("module.eft-2/")}
            pending = [d for a in attributes.values() for d in a["dependencies"]]
            while pending:
                key = pending.pop()
                if key not in attributes:
                    attributes[key] = output["attributes"][key]
                    pending.extend(attributes[key]["dependencies"])
            proof = {"generator": generator, "sourceHashes": source_hashes,
                     "rawSha256": hashlib.sha256(path.read_bytes()).hexdigest(),
                     "input": read(raw / case_id / "fit-all5.json"), "attributes": attributes,
                     "coverage": [e for e in output["coverage"] if e["effectId"] == 1738],
                     "staticCoverageComplete": output["staticCoverageComplete"],
                     "errors": output["errors"], "warnings": output["warnings"],
                     "capacitorContributions": output["capacitorContributions"],
                     "sourceReadouts": {k: v for k, v in output["metricReadouts"]["readings"].items()
                                        if k.startswith("capacitorContributions/eft-2/")}}
            validate_proof(proof, tid, state, source_hashes)
            target = ROOT / f"cases/ref/legacy/hacking-source/{case_id}.json"
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_text(json.dumps(proof, indent=2, allow_nan=False) + "\n", encoding="utf-8")


def validate_proof(proof, tid, state, source_hashes):
    ref = read(ROOT / f"cases/ref/legacy/inventory-hacking-{tid}-{state}.json")
    require(proof["generator"] == ref["generator"] and proof["sourceHashes"] == source_hashes,
            "Original reference and frozen-source fingerprints")
    require(not proof["errors"] and not proof["warnings"] and proof["staticCoverageComplete"], "Legal fit")
    native = proof["input"]
    module, = native["items"]
    require(native["shipTypeId"] == (3532 if tid == 3581 else 605) and native["buildNumber"] == 3503375,
            "Actual eligible Echelon/Heron input")
    require(module["typeId"] == tid and module["online"] and module["active"] == (state == "active")
            and not module["overheated"] and module["mutation"] is None and module["chargeTypeId"] is None,
            "Unmutated uncharged cold paired module")
    coverage, = proof["coverage"]
    require(coverage["effectId"] == 1738 and coverage["status"] == (
        "outside_static_projection" if state == "active" else "inactive_state"), "Actual legacy dispatch")
    if state == "active":
        require("static-utility-activation-v7" in coverage["reason"], "Legacy validation route")
    steps = set()
    for key, attribute in proof["attributes"].items():
        steps.update(s["effectId"] for s in attribute["steps"])
        require(all(d in proof["attributes"] for d in attribute["dependencies"]), "Retained dependencies")
        if key.startswith("module.eft-2/"):
            require(attribute["value"] == ref["items"]["med:0"][key.rsplit("/", 1)[1]], "Raw module value")
    require(1738 not in steps and (5460 in steps) == (tid != 3581), "Action versus independent hull writes")
    skills = {ref["items"]["med:0"].get(str(a)) for a in (182, 183)} - {None}
    for skill, effects in ((21718, (5433, 4802)), (13278, (5437, 4803))):
        require(all((e in steps) == (skill in skills) for e in effects), "Independent required-skill bonuses")
    default = proof["attributes"].get("module.eft-2/763")
    if default:
        require(default["origin"] == "declared_dogma_default" and default["value"] == 0
                and not default["steps"] and not default["dependencies"], "Active-group default read")
    require(len(proof["capacitorContributions"]) == int(state == "active"), "Assumed-cycle source readout")
    if state == "active":
        contribution, = proof["capacitorContributions"]
        require(contribution["effectId"] == 1738 and contribution["state"] == "available", "Capacitor source")
        require(set(contribution["attributeKeys"]) == {"module.eft-2/6", "module.eft-2/73"}, "Source bindings")
        for field in ("capacitorPerCycle", "cycleSeconds", "averageDrain"):
            reading = proof["sourceReadouts"][f"capacitorContributions/eft-2/{field}"]
            require(reading["value"] == contribution["consumer"][field] and
                    "RUNTIME_ACTIVATION_AND_DISCRETE_PAYMENT_NOT_INCLUDED" in reading["excludedSources"],
                    "Source output does not certify runtime payment")


def validate(args, source_hashes):
    sys.path.insert(0, str(ROOT / "tools/capture/pyfa"))
    import capture
    capture.DB = args.db
    capture.bootstrap(args.pyfa, False, args.sde)
    import eos.db
    from eos.effects import BaseEffect, Effect1738
    from eos.gamedata import AttributeInfo
    names = {a.ID: a.name for a in eos.db.get_gamedata_session().query(AttributeInfo).all()}
    require(Effect1738.handler is BaseEffect.handler, "Unchanged Pyfa inherited handler")
    for tid in PUBLISHED:
        item = eos.db.getItem(tid)
        require(item.effects["doHacking"].handler is BaseEffect.handler, "Actual DB effect binding")
        pairs = {s: [] for s in ("pyfa", "legacy")}
        online = read(ROOT / f"cases/fits/inventory-hacking-{tid}-online.json")
        active = read(ROOT / f"cases/fits/inventory-hacking-{tid}-active.json")
        require("states" not in online and active == dict(
            online, id=f"inventory-hacking-{tid}-active", states={"med:0": "active"}), "Identical fit pair")
        for state in ("online", "active"):
            case_id = f"inventory-hacking-{tid}-{state}"
            calls = []

            def trace(frame, event, arg):
                if event == "call" and frame.f_code is BaseEffect.handler.__code__:
                    if frame.f_locals["kwargs"]["effect"].ID == 1738:
                        calls.append(tuple(frame.f_locals["context"]))

            sys.setprofile(trace)
            try:
                fit, paths, _ = capture.parse_fit(online if state == "online" else active)
            finally:
                sys.setprofile(None)
            require(len(fit.modules) == 1 and paths["med:0"].item.ID == tid
                    and calls == ([("module",)] if state == "active" else []), "Genuine Pyfa dispatch")
            for source in pairs:
                ref = read(ROOT / f"cases/ref/{source}/{case_id}.json")
                require(not ref.get("dataMismatch") and not ref.get("comparisonExclusions"), "Unmodified capture")
                require(ref["generator"]["data"] == "3503375" and ref["generator"]["version"] == (
                    COMMIT if source == "legacy" else "v2.68.0"), "Pinned reference identity")
                pairs[source].append(ref)
            pyfa_values = pairs["pyfa"][-1]["items"]["med:0"]
            require(all(paths["med:0"].getModifiedItemAttr(names[a]) == pyfa_values[str(a)] for a in PARAMS),
                    "Actual Pyfa source values match preserved reference")
            proof = read(ROOT / f"cases/ref/legacy/hacking-source/{case_id}.json")
            validate_proof(proof, tid, state, source_hashes)
            legacy_values = pairs["legacy"][-1]["items"]["med:0"]
            for key in pyfa_values.keys() & legacy_values.keys():
                if key == "1910" and tid in INTEGRATED:
                    require((pyfa_values[key], legacy_values[key]) == INTEGRATED[tid], "#180 raw disagreement")
                else:
                    require(pyfa_values[key] == legacy_values[key], "Unexpected source disagreement")
        for source, pair in pairs.items():
            for path, attrs in pair[0]["items"].items():
                changed = pair[1]["items"][path]
                require(all(changed[k] == v for k, v in attrs.items()), "Activation changed static source")
                require(set(changed) - set(attrs) <= ({"763"} if source == "legacy" and path == "med:0"
                                                    else set()), "Unexpected active attribute")
            require(pair[0]["stats"] == pair[1]["stats"], "Activation changed collected stats")
        print(tid, "actual dispatch, original paired controls and independent #180 rule verified")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sde", type=Path, default=ROOT / ".cache/sde/eve-online-static-data-3503375-jsonl.zip")
    parser.add_argument("--pyfa", type=Path, default=ROOT / ".tools/Pyfa-2.68.0")
    parser.add_argument("--db", type=Path, default=ROOT / ".tools/pyfa-venv/eve.db")
    parser.add_argument("--legacy-root", type=Path, default=Path("D:/AI/GPT6/N号引擎-维护-0.201-r45"))
    parser.add_argument("--retain-raw", type=Path)
    args = parser.parse_args()
    source_hashes = audit(args)
    if args.retain_raw:
        retain(args.retain_raw, source_hashes)
    validate(args, source_hashes)


if __name__ == "__main__":
    main()
