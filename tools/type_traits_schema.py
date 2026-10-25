"""Complete pinned typeBonus parity through real child Host/MCP, schemas and strict existing contracts."""
import argparse
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import subprocess
import zipfile

from jsonschema import Draft202012Validator
from type_effects_schema import source_effects

ROOT = Path(__file__).resolve().parents[1]
VERSION = "type-traits-v1"
METHOD = "catalog.traits"
LANGUAGES = ("en", "zh", "ja", "de", "ru", "fr")


def validator(schema, definition):
    return Draft202012Validator({"$ref": f"#/$defs/{definition}", "$defs": schema["$defs"]})


def load(path):
    return json.loads((ROOT / path).read_text("utf-8"))


def source_traits(archive):
    def rows(table):
        return {r["_key"]: r for line in archive.open(table + ".jsonl") if (r := json.loads(line))}

    raw, types, units = (rows(t) for t in ("typeBonus", "types", "dogmaUnits"))
    assert len(raw) == 652
    assert Counter(k for row in raw.values() for k in row) == {
        "_key": 652, "roleBonuses": 490, "types": 533, "miscBonuses": 74, "iconID": 64}
    entries = []
    for row in raw.values():
        entries.extend(row.get("roleBonuses", []) + row.get("miscBonuses", []))
        for group in row.get("types", []):
            entries.extend(group["_value"])
    assert len(entries) == 3924 and sum(b.get("bonus", 0) < 0 for b in entries) == 33
    assert sum("bonus" not in b for b in entries) == 778
    assert sum("unitID" not in b for b in entries) == 777
    assert sum("isPositive" in b for b in entries) == 265
    assert all(isinstance(v, str) for b in entries for v in b["bonusText"].values())
    assert {k for b in entries for k in b["bonusText"]} == {"de", "en", "es", "fr", "ja", "ko", "ru", "zh"}
    assert all(b["bonusText"] and all(b["bonusText"].values()) for b in entries)

    def bonus(row, index):
        unit_id = row.get("unitID")
        labels = units.get(unit_id, {}).get("displayName", {})
        return {"declarationIndex": index, "importance": row.get("importance"), "bonus": row.get("bonus"),
                "unitId": unit_id, "unit": {"displayName": {k: labels[k] for k in LANGUAGES if k in labels}}
                if unit_id is not None else None, "isPositive": row.get("isPositive"),
                "bonusText": row.get("bonusText")}

    def bonuses(row, field):
        return [bonus(b, i) for i, b in enumerate(row[field])] if field in row else None

    def project(type_id):
        if type_id not in raw:
            return None
        row = raw[type_id]
        return {"iconId": row.get("iconID"), "roleBonuses": bonuses(row, "roleBonuses"),
                "types": [{"declarationIndex": i, "skillTypeId": g["_key"], "bonuses": bonuses(g, "_value")}
                          for i, g in enumerate(row["types"])] if "types" in row else None,
                "miscBonuses": bonuses(row, "miscBonuses")}

    # All rows (not selected shapes), plus all actual no-row types in the Data test below and sample transports.
    assert not types[0]["published"] and project(0) is None
    assert project(587)["types"][0]["skillTypeId"] == 3329
    assert [b["bonus"] for b in project(587)["types"][0]["bonuses"]] == [7.5, 10]
    assert project(582)["roleBonuses"] and project(582)["types"]
    assert project(3069)["miscBonuses"] and project(3069)["iconId"] is not None
    return project, sorted(set(raw) | {0, 2889, 3300, 91849}), types


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    parser.add_argument("--sde", type=Path)
    args = parser.parse_args()
    lock = load("data/source-lock.json")
    path = args.sde or Path(os.environ.get("NENGINE_SDE_ZIP", ROOT / ".cache/sde" / lock["sourceUrl"].split("/")[-1]))
    assert hashlib.sha256(path.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(path) as archive:
        project, samples, types = source_traits(archive)
        effects, effect_samples = source_effects(archive)
    schema = load("src/NEngine.Host/Fitting/type-traits-v1.schema.json")
    Draft202012Validator.check_schema(schema)
    request_schema, response_schema = (validator(schema, key) for key in ("request", "response"))
    legacy = load("src/NEngine.Host/Fitting/fit-eval-v1.schema.json")
    description_schema = load("src/NEngine.Host/Fitting/type-description-v1.schema.json")
    effects_schema = load("src/NEngine.Host/Fitting/type-effects-v1.schema.json")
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
                assert discovered["required"] == ["schemaVersion", "typeId"]
                assert discovered["additionalProperties"] is False
                discovery = Draft202012Validator(discovered)
            engine = invoke("engine.info", {})
            identity = {"schemaVersion": VERSION, "engineVersion": engine["engineVersion"],
                        "dataBuild": lock["buildNumber"], "dataSourceSha256": lock["sha256"],
                        "source": "official-sde:typeBonus", "semantics": "display-declarations",
                        "textFormat": "eve-markup"}
            for type_id in samples:
                request = {"schemaVersion": VERSION, "typeId": type_id}
                request_schema.validate(request)
                if discovery:
                    discovery.validate(request)
                result = invoke(METHOD, request)
                response_schema.validate(result)
                assert result == dict(identity, typeId=type_id, traits=project(type_id)), type_id
                count += 1
            # Explicit synthetic schema controls; C# tests also exercise actual importer/binary/transports.
            for traits in (None, {"iconId": None, "roleBonuses": None, "types": None, "miscBonuses": None},
                           {"iconId": 0, "roleBonuses": [], "types": [], "miscBonuses": []}):
                response_schema.validate(dict(identity, typeId=0, traits=traits))
            for raw in load("tests/fixtures/type-traits-v1/invalid.json"):
                bad = json.loads(raw)
                semantic = isinstance(bad, dict) and (bad.get("typeId") == 2147483647
                           or raw.count('"typeId"') > 1 or raw.count('"schemaVersion"') > 1)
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
            # Existing strict responses remain unchanged, including effects and descriptions.
            for golden in load("tests/fixtures/fit-eval-v1/catalog.response.json"):
                result = invoke("catalog.type", golden["request"])
                validator(legacy, "catalogTypeInfo").validate(result)
                assert result == golden["response"]
            search = load("tests/fixtures/fit-eval-v1/localized-search.json")
            result = invoke("catalog.search", search["request"])
            validator(legacy, "catalogPage").validate(result)
            assert result == search["response"]
            for type_id in (587, 0, 91849):
                result = invoke("catalog.description", {"schemaVersion": "type-description-v1", "typeId": type_id})
                validator(description_schema, "response").validate(result)
                assert result == {"schemaVersion": "type-description-v1", "engineVersion": engine["engineVersion"],
                                  "dataBuild": lock["buildNumber"], "dataSourceSha256": lock["sha256"],
                                  "typeId": type_id, "source": "official-sde:types.description",
                                  "textFormat": "eve-markup", "description": types[type_id].get("description")}
            for type_id in effect_samples:
                result = invoke("catalog.effects", {"schemaVersion": "type-effects-v1", "typeId": type_id})
                validator(effects_schema, "response").validate(result)
                assert result["effects"] == effects(type_id)
            result = invoke("fit.evaluate", load("tests/fixtures/fit-eval-v1/rifter.request.json"))
            validator(legacy, "response").validate(result)
            result["engineVersion"] = "__ENGINE_VERSION__"
            assert result == load("tests/fixtures/fit-eval-v1/rifter.response.json")
        finally:
            process.stdin.close()
            process.wait(timeout=30)
            error = process.stderr.read()
            assert process.returncode == 0 and not error, (process.returncode, error)
    print(f"{count} actual Host/MCP traits responses: all 652 source rows, 3924 ordered bonuses, 8 languages, "
          "33 negatives and missing fields match pinned source; schema/discovery/admission and strict old "
          "catalog/description/effects/evaluate passed. Synthetic empty controls are not official samples.")


if __name__ == "__main__":
    main()
