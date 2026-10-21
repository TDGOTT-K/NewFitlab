"""#672 shield-only controls using the existing frozen native static collector.

--capture retains full native receiver answers and source receipts; default validates retained inputs,
definitions and controls without executing a reference engine or rewriting numeric answers.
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

BEARERS = (42529, 43555, 88261)
CHARGES = (42694, 42695, 42696)
DIRECTORY = ROOT / "cases/ref/legacy/shield-burst-self"
RECIPIENTS = ("Damage Control II\nEM Shield Amplifier II\nEM Shield Amplifier II\n"
              "Small Shield Booster II\nSmall Remote Shield Booster II\n"
              "Small Remote Shield Booster II /offline\nSmall Armor Repairer II")


def original(args):
    data = args.legacy_root / "artifacts/sde-mutation-index-002"
    manifest = read(data / "manifest.json")
    lock = read(ROOT / "data/source-lock.json")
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
                  if any(e["effectID"] == 6733 for e in d.get("dogmaEffects", []))) == list(BEARERS)
    assert sorted(t for t, r in types.items() if r.get("published") and r["groupID"] == 1769) == list(CHARGES)
    effect = effects[6733]
    assert effect["effectCategoryID"] == 1 and not effect.get("modifierInfo")
    assert not effect.get("preExpression") and not effect.get("postExpression")
    assert {k: v for k, v in effect.items() if k.endswith("AttributeID")} == {
        "dischargeAttributeID": 6, "durationAttributeID": 73, "rangeAttributeID": 54}
    for tid in BEARERS:
        assert types[tid]["published"] and types[tid]["groupID"] == 1770 and groups[1770]["categoryID"] == 7
        assert dogma[tid]["dogmaEffects"] == [
            {"effectID": e, "isDefault": e == 6733} for e in (12, 16, 5264, 6733)]
    for tid, buff in zip(CHARGES, (11, 10, 12)):
        values = {a["attributeID"]: a["value"] for a in dogma[tid]["dogmaAttributes"]}
        assert [values[a] for a in (2468, 2470, 2472, 2536)] == [buff, 0, 0, 0]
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
        "legacySourceSha256": source_hashes,
        "effect": effect, "bearers": {str(t): dogma[t] for t in BEARERS},
        "charges": {str(t): dogma[t] for t in CHARGES}, "dbuffRevision": 3542233,
        "dbuffSha256": digest, "definitions": {str(i): definitions[str(i)] for i in (10, 11, 12)},
        "independentEffects": {str(i): effects[i] for i in (6737, 6777, 5573)},
        "attributes": {str(i): attrs[i] for i in (6, 73, 263, 271, 272, 273, 274)},
        "decision": "#672 /6221679073; sole applicable legacy self reception;12.1(3), medium confidence"}
    return types, data, evidence


def cases(types):
    def make(suffix, tid, charge, state, hull="Vulture", skills="all5", recipients=RECIPIENTS):
        ammo = ", " + types[charge]["name"]["en"] if charge else ""
        return {"id": "shield-self-" + suffix, "source": "issue #672 explicit native static self reception",
            "eft": f"[{hull}, Shield self reception]\n{types[tid]['name']['en']}{ammo}\n{recipients}",
            "skills": skills, "states": {"high:0": state, "med:2": "active"}}
    for tid in BEARERS:
        for charge in CHARGES:
            for state in ("online", "active"):
                yield make(f"{tid}-{charge}-{state}", tid, charge, state)
    for suffix, tid, hull, skills in (("drake", 43555, "Drake", "all5"),
            ("skills-zero", 42529, "Vulture", {"default": 5, "levels": {"3351": 0}}),
            ("skills-iii", 42529, "Vulture", {"default": 5, "levels": {"3351": 3}})):
        for state in ("online", "active"):
            yield make(f"{suffix}-{state}", tid, 42694, state, hull, skills)
    # A capital hull admits both capital shield roles: DBuff11 includes24571 but excludes21802.
    for state in ("online", "active"):
        item = make(f"capital-{state}", 43555, 42694, state, "Minokawa", recipients=
                    "Capital Remote Shield Booster I\nCapital Shield Booster I\nSmall Armor Repairer II")
        item["states"] = {"high:0": state}
        yield item
    item = make("unloaded", 42529, None, "active")
    yield item
    # Loaded/offline source values differ under legacy; #349's boundary is NOT filtered as a pass.
    yield make("offline-unloaded", 42529, None, "offline")


def validate_control(case, observed):
    assert observed["input"] == case
    assert observed["context"] == {"reactiveArmorMode": "initial", "areaEffectMode": "assume_self_reception"}
    analysis, request = observed["analysis"], observed["request"]
    assert analysis["staticCoverageComplete"]
    assert not analysis["errors"]
    receipt = analysis.get("staticCommandBursts")
    active = case["states"]["high:0"] == "active" and ", " in case["eft"].splitlines()[1]
    if not active:
        assert not receipt or not receipt["sources"]
        return
    assert receipt["grantsRuntimeAdmission"] is False
    source, = receipt["sources"]
    native = source["input"]
    assert native["effectId"] == 6733 and native["moduleTypeId"] in BEARERS
    assert native["chargeTypeId"] in CHARGES
    module, = [i for i in request["items"] if i["id"] == native["moduleId"]]
    assert (module["typeId"], module["chargeTypeId"]) == (native["moduleTypeId"], native["chargeTypeId"])
    assert native["companionRevision"] == 3542233 and not native["grantsRuntimeAdmission"]
    binding, = receipt["bindings"]
    assert binding["selectedSourceId"] == source["sourceId"]
    assert binding["buffId"] == {42694: 11, 42695: 10, 42696: 12}[native["chargeTypeId"]]
    assert binding["operation"] == "PostPercent"
    assert binding["value"] == native["slots"][0]["value"]
    assert binding["targetKeys"] and len(binding["targetKeys"]) == len(set(binding["targetKeys"]))
    assert all(s["buffId"] == 0 and s["value"] == 0 for s in native["slots"][1:])
    if binding["buffId"] == 11:
        expected = {f"module.{i['id']}/{a}" for i in request["items"]
                    if i["typeId"] in (400, 3588, 3616) for a in (6, 73)}
    else:
        expected = {f"ship/{a}" for a in (271, 272, 273, 274)} if binding["buffId"] == 10 else {"ship/263"}
    assert set(binding["targetKeys"]) == expected


def capture(args, types, data, evidence):
    native = collector("legacy")
    options = SimpleNamespace(legacy_root=args.legacy_root, data=data, commit=COMMIT, cli=args.cli,
        reuse_capture=None, tactical_modes={}, cargo_capacity=False, holds=False, hold_definitions={},
        warp_speed=False, lock_times=False, preserve_stats_from=None,
        assume_self_reception=True, output=ROOT / "cases/ref/legacy")
    work = Path(tempfile.mkdtemp(prefix="shield-672-", dir=args.work_root))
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
    tables = native.tables(data)
    for case in cases(types):
        path = ROOT / f"cases/fits/{case['id']}.json"
        assert not path.exists(), "Existing case must not be silently recaptured"
        save(path, case)
        native.capture(path, options, cli, dotnet, env, work, generator, tables)
        raw = work / case["id"]
        analysis = read(raw / "sde-fit.json")
        observed = {"input": case, "request": read(raw / "fit-all5.json"),
            "context": read(raw / "metrics.json"), "generator": generator,
            "rawSha256": {p.name: hashlib.sha256(p.read_bytes()).hexdigest()
                          for p in sorted(raw.glob("*.json"))},
            "analysis": {k: analysis[k] for k in ("staticCoverageComplete", "errors", "warnings", "coverage",
                "attributes", "staticCommandBursts") if k in analysis}}
        validate_control(case, observed)
        save(DIRECTORY / (case["id"] + ".json"), observed)
        print("OK " + case["id"], flush=True)
    save(DIRECTORY / "audit.json", evidence)
    return work


def validate(types, evidence, raw=None):
    assert read(DIRECTORY / "audit.json") == evidence
    count = 0
    for case in cases(types):
        assert read(ROOT / f"cases/fits/{case['id']}.json") == case
        observed = read(DIRECTORY / (case["id"] + ".json"))
        validate_control(case, observed)
        assert read(ROOT / f"cases/ref/legacy/{case['id']}.json")["generator"] == observed["generator"]
        assert observed["generator"]["version"] == COMMIT
        assert observed["generator"]["sourceSha256"] == evidence["sdeSha256"]
        if raw:
            directory = raw / case["id"]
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
            keys = active["staticCommandBursts"]["bindings"][0]["targetKeys"]
            assert all(active["attributes"][k]["value"] != online["attributes"][k]["value"] for k in keys)
            native = active["staticCommandBursts"]["sources"][0]["input"]
            source_key = "module." + native["moduleId"] + "/2469"
            assert active["attributes"][source_key]["value"] == online["attributes"][source_key]["value"]
            for module in observed["request"]["items"]:
                if module["typeId"] in (20703, 1183):  # capital local shield / small armor repairer
                    for attr in (6, 73):
                        key = f"module.{module['id']}/{attr}"
                        assert active["attributes"][key]["value"] == online["attributes"][key]["value"]
        count += 1
    print(f"{count} original shield inputs/receipts validated; no execution or numeric rewriting")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--legacy-root", type=Path, default=LEGACY)
    parser.add_argument("--capture", action="store_true")
    parser.add_argument("--cli", type=Path, help="Reuse an unchanged frozen CLI built by the existing collector")
    parser.add_argument("--raw", type=Path, help="Validate all retained original input/context/output hashes")
    parser.add_argument("--work-root", type=Path, default=Path("C:/ci-diag"))
    args = parser.parse_args()
    types, data, evidence = original(args)
    if args.capture:
        args.raw = capture(args, types, data, evidence)
    validate(types, evidence, args.raw)


if __name__ == "__main__":
    main()
