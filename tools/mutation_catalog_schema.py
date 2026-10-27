"""Check explicit mutation catalog source parity, actual Host/MCP schemas and unchanged legacy defaults."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import zipfile

from jsonschema import Draft202012Validator
from type_effects_schema import validator

ROOT = Path(__file__).resolve().parents[1]
VERSION = "mutation-catalog-v1"
METHOD = "catalog.mutations"
LANGUAGES = ("en", "zh", "ja", "de", "ru", "fr")


def load(path):
    return json.loads((ROOT / path).read_text("utf-8"))


def source_catalog(archive, version=VERSION):
    def rows(table):
        return {r["_key"]: r for line in archive.open(table + ".jsonl") if (r := json.loads(line))}

    types, groups, categories, dogma, attributes, units, mutations = (rows(t) for t in (
        "types", "groups", "categories", "typeDogma", "dogmaAttributes", "dogmaUnits", "dynamicItemAttributes"))

    def names(row, field):
        return {k: v for k, v in row.get(field, {}).items() if k in LANGUAGES}

    def summary(type_id):
        row = types[type_id]
        group = groups[row["groupID"]]
        category = categories[group["categoryID"]]
        return {"typeId": type_id, "name": row.get("name", {}).get("en", ""), "groupId": row["groupID"],
                "categoryId": group["categoryID"], "published": row.get("published", False),
                "names": names(row, "name"), "groupNames": names(group, "name"),
                "categoryNames": names(category, "name")}

    def raw_attribute(base_id, source):
        attribute_id = source["_key"]
        definition = attributes.get(attribute_id)
        info, meta = None, None
        if definition is not None:
            unit_id = definition.get("unitID")
            info = {"name": definition["name"], "displayName": names(definition, "displayName"), "unitId": unit_id,
                    "unit": {"displayName": names(units.get(unit_id, {}), "displayName")}
                    if unit_id is not None else None}
            meta = {"defaultValue": definition.get("defaultValue", 0),
                    "stackable": definition.get("stackable", False),
                    "highIsGood": definition.get("highIsGood", False),
                    "minAttributeId": definition.get("minAttributeID"),
                    "maxAttributeId": definition.get("maxAttributeID")}
        own = {r["attributeID"]: r["value"] for r in dogma.get(base_id, {}).get("dogmaAttributes", [])}
        for field, native_id in (("mass", 4), ("capacity", 38), ("volume", 161), ("radius", 162)):
            if field in types[base_id]:
                own.setdefault(native_id, types[base_id][field])
        value = own.get(attribute_id)
        endpoints = [value * source[k] for k in ("min", "max")] if value is not None else None
        result = {"attributeId": attribute_id, "info": info, "definition": meta,
                "multiplierMin": source["min"], "multiplierMax": source["max"], "baseValue": value,
                "minimum": min(endpoints) if endpoints else None, "maximum": max(endpoints) if endpoints else None}
        if version == "mutation-catalog-v2":
            result["sourceHighIsGoodOverride"] = source.get("highIsGood")
        return result

    by_base = {}
    for mutaplasmid_id, row in sorted(mutations.items()):
        seen = set()
        for mapping in row["inputOutputMapping"]:
            for base_id in sorted(mapping["applicableTypes"]):
                assert base_id not in seen, (mutaplasmid_id, base_id)
                seen.add(base_id)
                rolls = [raw_attribute(base_id, a) for a in sorted(row["attributeIDs"], key=lambda a: a["_key"])]
                by_base.setdefault(base_id, []).append({"mutaplasmid": summary(mutaplasmid_id),
                    "result": summary(mapping["resultingType"]), "attributes": rolls,
                    "status": "available" if all(a["baseValue"] is not None for a in rolls)
                    else "missingBaseAttribute"})
    return summary, by_base


def preference_contract(schema, by_base):
    """Source declarations and strict additive shape; never infer an effective preference."""
    explicit, absent = {}, set()
    for options in by_base.values():
        for option in options:
            for attribute in option["attributes"]:
                key = (option["mutaplasmid"]["typeId"], attribute["attributeId"])
                value = attribute["sourceHighIsGoodOverride"]
                if value is None:
                    absent.add(key)
                else:
                    explicit[key] = value
                    assert value != attribute["definition"]["highIsGood"], key
    expected = {(m, 20): False for m in (47699, 47700, 47701, 85557, 85558, 85559)}
    expected.update({(m, 73): True for m in (52228, 52229, 52231, 85490, 85492, 85493)})
    assert explicit == expected and len(absent) == 2112 and not absent.intersection(explicit)
    sample = next(a for options in by_base.values() for o in options for a in o["attributes"])
    check = validator(schema, "attribute")
    old = validator(load("src/NEngine.Host/Fitting/mutation-catalog-v1.schema.json"), "attribute")
    field = "sourceHighIsGoodOverride"
    for value in (None, False, True):
        candidate = dict(sample, **{field: value})
        check.validate(candidate)
        assert not old.is_valid(candidate)
    for value in (0, 1, "false", [], {}):
        assert not check.is_valid(dict(sample, **{field: value}))
    without = {key: value for key, value in sample.items() if key != field}
    old.validate(without)
    assert not check.is_valid(without) and not check.is_valid(dict(sample, effectiveHighIsGood=True))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    parser.add_argument("--sde", type=Path)
    parser.add_argument("--version", choices=(VERSION, "mutation-catalog-v2"), default=VERSION)
    args = parser.parse_args()
    lock = load("data/source-lock.json")
    path = args.sde or Path(os.environ.get("NENGINE_SDE_ZIP", ROOT / ".cache/sde" / lock["sourceUrl"].split("/")[-1]))
    assert hashlib.sha256(path.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(path) as archive:
        summary, by_base = source_catalog(archive, args.version)
    schema = load(f"src/NEngine.Host/Fitting/{args.version}.schema.json")
    Draft202012Validator.check_schema(schema)
    if args.version == "mutation-catalog-v2":
        preference_contract(schema, by_base)
    request_schema, response_schema = (validator(schema, key) for key in ("request", "response"))
    legacy = load("src/NEngine.Host/Fitting/fit-eval-v1.schema.json")
    count = 0
    for mode in ("serve", "mcp"):
        cli = ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"
        process = subprocess.Popen([str(args.dotnet), str(cli), mode, "--stdio"], cwd=ROOT,
                                   env=dict(os.environ, DOTNET_ROOT=str(args.dotnet.parent)),
                                   stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                   text=True, encoding="utf-8")

        def raw_call(method, params):
            process.stdin.write('{"jsonrpc":"2.0","id":1,"method":' + json.dumps(method)
                                + ',"params":' + params + '}\n')
            process.stdin.flush()
            return json.loads(process.stdout.readline())

        def call(method, params):
            return raw_call(method, json.dumps(params))

        def invoke(method, request):
            reply = call(method, request) if mode == "serve" else call("tools/call", {
                "name": method, "arguments": request})
            if mode == "serve":
                return reply["result"]
            result = reply["result"]
            assert not result.get("isError")
            assert json.loads(result["content"][0]["text"]) == result["structuredContent"]
            return result["structuredContent"]

        try:
            discovery = None
            if mode == "mcp":
                call("initialize", {"protocolVersion": "2025-06-18"})
                tools = call("tools/list", {})["result"]["tools"]
                discovered = next(t["inputSchema"] for t in tools if t["name"] == METHOD)
                Draft202012Validator.check_schema(discovered)
                assert discovered["required"] == ["schemaVersion", "baseTypeId"]
                assert discovered["properties"]["schemaVersion"]["enum"] == [VERSION, "mutation-catalog-v2"]
                discovery = Draft202012Validator(discovered)
            engine = invoke("engine.info", {})
            identity = {"schemaVersion": args.version, "engineVersion": engine["engineVersion"],
                        "dataBuild": lock["buildNumber"], "dataSourceSha256": lock["sha256"],
                        "source": "official-sde:dynamicItemAttributes+typeDogma+dogmaAttributes",
                        "semantics": "native-absolute-before-fitting"}
            for base_id in sorted(set(by_base) | {0, 587, 47700, 47702, 60478}):
                request = {"schemaVersion": args.version, "baseTypeId": base_id}
                request_schema.validate(request)
                if discovery:
                    discovery.validate(request)
                result = invoke(METHOD, request)
                response_schema.validate(result)
                assert result == dict(identity, base=summary(base_id), options=by_base.get(base_id, [])), base_id
                count += 1
            for raw in load("tests/fixtures/mutation-catalog-v1/invalid.json"):
                raw = raw.replace(VERSION, args.version)
                bad = json.loads(raw)
                semantic = isinstance(bad, dict) and (bad.get("baseTypeId") == 2147483647
                           or raw.count('"baseTypeId"') > 1 or raw.count('"schemaVersion"') > 1)
                for check in (request_schema, discovery):
                    if check:
                        assert check.is_valid(bad) == semantic, raw
                params = raw if mode == "serve" else '{"name":"' + METHOD + '","arguments":' + raw + '}'
                rejected = raw_call(METHOD if mode == "serve" else "tools/call", params)
                if mode == "serve" or not isinstance(bad, dict):
                    assert rejected["error"]["code"] == -32602 and "result" not in rejected
                else:
                    assert rejected["result"]["isError"]
                    assert rejected["result"]["structuredContent"]["code"] == -32602
            for golden in load("tests/fixtures/fit-eval-v1/catalog.response.json"):
                result = invoke("catalog.type", golden["request"])
                validator(legacy, "catalogTypeInfo").validate(result)
                assert result == golden["response"]
            search = load("tests/fixtures/fit-eval-v1/localized-search.json")
            result = invoke("catalog.search", search["request"])
            validator(legacy, "catalogPage").validate(result)
            assert result == search["response"]
            result = invoke("fit.evaluate", load("tests/fixtures/fit-eval-v1/rifter.request.json"))
            validator(legacy, "response").validate(result)
            result["engineVersion"] = "__ENGINE_VERSION__"
            assert result == load("tests/fixtures/fit-eval-v1/rifter.response.json")
        finally:
            process.stdin.close()
            process.wait(timeout=30)
            error = process.stderr.read()
            assert process.returncode == 0 and not error, (process.returncode, error)
    pairs = sum(len(options) for options in by_base.values())
    print(f"{args.version}: {count} actual Host/MCP catalog responses match all {pairs} official SDE pairs, "
          "complete attributes, "
          "identities/native ranges/metadata; strict schema/discovery/errors and old catalog/evaluate defaults pass. "
          "No rolls generated, player captures or GUI/native/E2E acceptance claimed.")


if __name__ == "__main__":
    main()
