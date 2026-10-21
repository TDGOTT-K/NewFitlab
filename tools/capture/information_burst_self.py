"""#676 information-only full native static self-reception controls.

--capture uses the unchanged frozen collector; default checks retained inputs, complete selectors,
source operands and provenance without executing a reference engine or rewriting numerical answers.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import tempfile
from types import SimpleNamespace

from warp_disrupt_actions import COMMIT, LEGACY, ROOT, collector, read, save

BEARERS = (42527, 43554, 92455)
EXPEDITION = (89608, 89615, 89616)
CHARGES = (42835, 42836, 42837)
DIRECTORY = ROOT / "cases/ref/legacy/information-burst-self"
IDS = (2468, 2470, 2472, 2536)
VALUES = (2469, 2471, 2473, 2537)
PACKAGES = {42835: (16, 26, 0, 0), 42836: (17, 0, 0, 0), 42837: (18, 19, 0, 0)}
HULL = {16: (564,), 26: (76,), 18: (208, 209, 210, 211), 19: (2112, 2113)}
GROUPS = {201: (54, 238, 239, 240, 241, 2044), 208: (54, 309, 566, 2044),
          291: (54, 349, 351, 547, 596, 767, 847, 848, 2044), 379: (54, 554, 2044)}
RECIPIENTS = ("Ladar ECM II /offline\nRemote Sensor Dampener II\nTracking Disruptor II\n"
              "Target Painter II\nSensor Booster II\nSensor Booster II")


def original(args):
    data = args.legacy_root / "artifacts/sde-mutation-index-002"
    manifest, lock = read(data / "manifest.json"), read(ROOT / "data/source-lock.json")
    assert manifest["source"]["buildNumber"] == lock["buildNumber"] == 3503375
    assert manifest["source"]["sha256"] == lock["sha256"]
    tables, hashes = {}, {}
    for name in ("types", "groups", "typeDogma", "dogmaEffects", "dogmaAttributes", "dynamicItemAttributes"):
        raw = (data / (name + ".jsonl")).read_bytes()
        hashes[name] = hashlib.sha256(raw).hexdigest()
        assert hashes[name] == manifest["tables"][name]["sha256"]
        tables[name] = {r["_key"]: r for r in map(json.loads, raw.splitlines())}
    types, groups, dogma, effects, attrs, dynamic = tables.values()
    assert sorted(t for t, d in dogma.items()
                  if any(e["effectID"] == 6735 for e in d.get("dogmaEffects", []))) == sorted(BEARERS + EXPEDITION)
    assert sorted(t for t, r in types.items() if r.get("published") and r["groupID"] == 1773) == list(CHARGES)
    effect = effects[6735]
    assert effect["effectCategoryID"] == 1 and not effect.get("modifierInfo")
    assert not effect.get("preExpression") and not effect.get("postExpression")
    assert {k: v for k, v in effect.items() if k.endswith("AttributeID")} == {
        "dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54}
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1770 and groups[1770]["categoryID"] == 7
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6735} for e in (12, 16, 5264, 6735)]
        values = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert values[2469] == (1 if tid == 42527 else 1.25) and values[604] == 1773
    for tid, package in PACKAGES.items():
        values = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert tuple(values[a] for a in IDS) == package
        assert dogma[tid]["dogmaEffects"] == [{"effectID": 6737, "isDefault": True}]
    assert not [m for d in dynamic.values() for m in d["inputOutputMapping"]
                if set(m["applicableTypes"]) & set(BEARERS) or m["resultingType"] in BEARERS]
    raw = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
        f"{COMMIT}:tests/fixtures/command-burst-complete-dbuffs-3542233/dbuffs.json"])
    digest = hashlib.sha256(raw).hexdigest()
    assert digest == "9fc6a93769a824962ddf1a21ab1575d04d4bd7193ec3b703b2bb20e414ce92cf"
    definitions = json.loads(raw)
    source_hashes = {}
    for name in ("Dogma/EveFitting.cs", "Dogma/EveCommandBurst.cs", "Dogma/EveStaticCommandBurstContext.cs",
                 "Dogma/EveCommandBurstSourceInputs.cs", "CommandBursts.cs"):
        source = subprocess.check_output(["git", "-C", str(args.legacy_root), "show",
                                          f"{COMMIT}:src/NEngine.Core/{name}"])
        source_hashes[name] = hashlib.sha256(source).hexdigest()
    evidence = {"legacyCommit": COMMIT, "sdeSha256": lock["sha256"], "tableSha256": hashes,
        "legacySourceSha256": source_hashes, "effect": effect,
        "bearers": {str(t): dogma[t] for t in BEARERS + EXPEDITION},
        "charges": {str(t): dogma[t] for t in CHARGES}, "dbuffRevision": 3542233,
        "dbuffSha256": digest, "definitions": {str(i): definitions[str(i)] for i in (16, 17, 18, 19, 26)},
        "independentEffects": {str(i): effects[i] for i in (6737, 6778, 5575)},
        "attributes": {str(i): attrs[i] for i in (564, 76, 208, 209, 210, 211, 2112, 2113)},
        "decision": "#676 /6222164061; sole applicable legacy self reception;12.1(3), medium confidence",
        "residual": "Expedition89608/89615/89616 untouched; external/multiple sources and runtime excluded"}
    return tables, data, evidence


def cases(types):
    def make(suffix, tid, charge, state, hull="Vulture", skills="all5", recipients=RECIPIENTS):
        ammo = ", " + types[charge]["name"]["en"] if charge else ""
        return {"id": "information-self-" + suffix,
            "source": "issue #676 explicit native static self reception",
            "eft": f"[{hull}, Information self reception]\n{types[tid]['name']['en']}{ammo}\n{recipients}",
            "skills": skills, "states": {"high:0": state, "med:4": "active", "med:5": "active"}}
    for tid in BEARERS:
        for charge in CHARGES:
            for state in ("online", "active"):
                yield make(f"{tid}-{charge}-{state}", tid, charge, state)
    for suffix, hull, skills in (("myrmidon", "Myrmidon", "all5"),
            ("skills-zero", "Vulture", {"default": 5, "levels": {"3352": 0}}),
            ("skills-iii", "Vulture", {"default": 5, "levels": {"3352": 3}})):
        for state in ("online", "active"):
            case = make(f"{suffix}-{state}", 43554 if suffix == "myrmidon" else 42527, 42835, state, hull, skills,
                        "Sensor Booster II\nSensor Booster II" if hull == "Myrmidon" else RECIPIENTS)
            if hull == "Myrmidon":
                case["states"] = {"high:0": state, "med:0": "active", "med:1": "active"}
            yield case
    # Repeat group201 online while group379 is offline: every location_group receiver is observed.
    for state in ("online", "active"):
        yield make("selectors-" + state, 42527, 42836, state, recipients=
                   RECIPIENTS.replace("Ladar ECM II /offline", "Ladar ECM II")
                   .replace("Target Painter II", "Target Painter II /offline"))
    yield make("unloaded", 42527, None, "active")
    # Loaded/offline source diagnostics are not substituted for the locked parent-online rule (#349).
    yield make("offline-unloaded", 42527, None, "offline")


def validate_control(case, observed, types):
    assert observed["input"] == case
    assert observed["context"] == {"reactiveArmorMode": "initial", "areaEffectMode": "assume_self_reception"}
    analysis, request = observed["analysis"], observed["request"]
    assert analysis["staticCoverageComplete"] and not analysis["errors"]
    receipt = analysis.get("staticCommandBursts")
    active = case["states"]["high:0"] == "active" and ", " in case["eft"].splitlines()[1]
    if not active:
        assert not receipt or not receipt["sources"]
        return
    assert receipt["grantsRuntimeAdmission"] is False
    source, = receipt["sources"]
    native = source["input"]
    assert native["effectId"] == 6735 and native["moduleTypeId"] in BEARERS
    assert native["chargeTypeId"] in CHARGES
    module, = [i for i in request["items"] if i["id"] == native["moduleId"]]
    assert (module["typeId"], module["chargeTypeId"]) == (native["moduleTypeId"], native["chargeTypeId"])
    assert native["companionRevision"] == 3542233 and not native["grantsRuntimeAdmission"]
    package = PACKAGES[native["chargeTypeId"]]
    assert tuple(s["buffId"] for s in native["slots"] ) == package
    assert len(receipt["bindings"]) == sum(b != 0 for b in package)
    for binding in receipt["bindings"]:
        buff = binding["buffId"]
        slot = package.index(buff)
        assert binding["selectedSourceId"] == source["sourceId"] and binding["operation"] == "PostPercent"
        assert binding["value"] == native["slots"][slot]["value"]
        key = f"module.{native['moduleId']}/{VALUES[slot]}"
        assert analysis["attributes"][key]["value"] == binding["value"]
        expected = {f"ship/{a}" for a in HULL.get(buff, ())}
        if buff == 17:
            expected = {f"module.{i['id']}/{a}" for i in request["items"]
                        for a in GROUPS.get(types[i["typeId"]]["groupID"], ())}
        assert set(binding["targetKeys"]) == expected
        assert len(binding["targetKeys"]) == len(expected)


def capture(args, tables, data, evidence):
    native = collector("legacy")
    options = SimpleNamespace(legacy_root=args.legacy_root, data=data, commit=COMMIT, cli=args.cli,
        reuse_capture=None, tactical_modes={}, cargo_capacity=False, holds=False, hold_definitions={},
        warp_speed=False, lock_times=False, preserve_stats_from=None,
        assume_self_reception=True, output=ROOT / "cases/ref/legacy")
    work = Path(tempfile.mkdtemp(prefix="information-676-", dir=args.work_root))
    print(f"Native capture retained: {work}", flush=True)
    dotnet = args.legacy_root / ".tools/dotnet/dotnet.exe"
    env = dict(os.environ, DOTNET_ROOT=str(dotnet.parent), DOTNET_NOLOGO="1",
               DOTNET_CLI_TELEMETRY_OPTOUT="1")
    cli, commit = native.build(options, dotnet, env, work)
    assert commit == COMMIT
    generator = {"tool": "legacy", "version": commit, "data": "3503375",
        "coreDllSha256": hashlib.sha256((cli.parent / "NEngine.Core.dll").read_bytes()).hexdigest(),
        "sourceSha256": evidence["sdeSha256"], "reactiveArmorMode": "initial",
        "areaEffectMode": "assume_self_reception"}
    source_tables = native.tables(data)
    for case in cases(tables["types"]):
        path = ROOT / f"cases/fits/{case['id']}.json"
        observed_path = DIRECTORY / (case["id"] + ".json")
        if observed_path.exists():
            assert args.previous_raw, "Existing case must not be silently recaptured"
            assert read(path) == case
            validate_control(case, read(observed_path), tables["types"])
            print("Retained " + case["id"], flush=True)
            continue
        assert not path.exists() or args.previous_raw and read(path) == case
        save(path, case)
        native.capture(path, options, cli, dotnet, env, work, generator, source_tables)
        raw = work / case["id"]
        analysis = read(raw / "sde-fit.json")
        observed = {"input": case, "request": read(raw / "fit-all5.json"),
            "context": read(raw / "metrics.json"), "generator": generator,
            "rawSha256": {p.name: hashlib.sha256(p.read_bytes()).hexdigest()
                          for p in sorted(raw.glob("*.json"))},
            "analysis": {k: analysis[k] for k in ("staticCoverageComplete", "errors", "warnings", "coverage",
                "attributes", "staticCommandBursts") if k in analysis}}
        validate_control(case, observed, tables["types"])
        save(observed_path, observed)
        print("OK " + case["id"], flush=True)
    save(DIRECTORY / "audit.json", evidence)
    return work


def validate(tables, evidence, raw=None, previous_raw=None):
    assert read(DIRECTORY / "audit.json") == evidence
    count = 0
    for case in cases(tables["types"]):
        assert read(ROOT / f"cases/fits/{case['id']}.json") == case
        observed = read(DIRECTORY / (case["id"] + ".json"))
        validate_control(case, observed, tables["types"])
        assert read(ROOT / f"cases/ref/legacy/{case['id']}.json")["generator"] == observed["generator"]
        assert observed["generator"]["version"] == COMMIT
        assert observed["generator"]["sourceSha256"] == evidence["sdeSha256"]
        if raw:
            directory = raw / case["id"]
            if not directory.exists() and previous_raw:
                directory = next(p / case["id"] for p in previous_raw if (p / case["id"]).exists())
            assert observed["rawSha256"] == {p.name: hashlib.sha256(p.read_bytes()).hexdigest()
                                             for p in sorted(directory.glob("*.json"))}
            assert read(directory / "fit-all5.json") == observed["request"]
            assert read(directory / "metrics.json") == observed["context"]
            for damage in ("em", "thermal", "kinetic", "explosive"):
                assert read(directory / f"metrics-ehp-{damage}.json") == dict(observed["context"],
                    incomingDamage={d: int(d == damage) for d in ("em", "thermal", "kinetic", "explosive")})
        if case["id"].endswith("-active"):
            active = observed["analysis"]
            online = read(DIRECTORY / (case["id"].removesuffix("-active") + "-online.json"))["analysis"]
            for binding in active["staticCommandBursts"]["bindings"]:
                # A zero base remains zero under PostPercent; retained full outputs are authoritative.
                assert any(active["attributes"][k]["value"] != online["attributes"][k]["value"]
                           for k in binding["targetKeys"])
            native = active["staticCommandBursts"]["sources"][0]["input"]
            for attr in VALUES:
                key = f"module.{native['moduleId']}/{attr}"
                assert active["attributes"][key]["value"] == online["attributes"][key]["value"]
        count += 1
    print(f"{count} original information inputs/receipts validated; no numeric rewriting")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--cli", type=Path, help="Reuse an unchanged validated frozen native CLI")
    parser.add_argument("--raw", type=Path, help="Validate retained original input/context/output hashes")
    parser.add_argument("--previous-raw", type=Path, action="append", default=[],
                        help="Retain completed controls when resuming; repeat newest first")
    parser.add_argument("--work-root", type=Path, default=Path("C:/ci-diag"))
    args = parser.parse_args()
    tables, data, evidence = original(args)
    if args.capture:
        args.raw = capture(args, tables, data, evidence)
    validate(tables, evidence, args.raw, args.previous_raw)


if __name__ == "__main__":
    main()
