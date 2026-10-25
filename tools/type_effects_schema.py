"""Verify real child Host/MCP declarations, schemas and strict old catalogs against pinned official SDE."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import zipfile

from jsonschema import Draft202012Validator

ROOT = Path(__file__).resolve().parents[1]
VERSION = "type-effects-v1"
METHOD = "catalog.effects"
LANGUAGES = ("en", "zh", "ja", "de", "ru", "fr")
REFERENCES = ("duration", "discharge", "range", "falloff", "trackingSpeed", "resistance")


def validator(schema, definition):
    return Draft202012Validator({"$ref": f"#/$defs/{definition}", "$defs": schema["$defs"]})


def source_effects(archive):
    def rows(table):
        return {r["_key"]: r for line in archive.open(table + ".jsonl") if (r := json.loads(line))}

    types, dogma, effects, attributes, units = (rows(t) for t in
                                              ("types", "typeDogma", "dogmaEffects", "dogmaAttributes", "dogmaUnits"))

    def names(row):
        return {k: v for k, v in row.get("displayName", {}).items() if k in LANGUAGES}

    def attribute(attribute_id):
        if attribute_id is None or attribute_id < 0:
            return None
        definition = attributes.get(attribute_id)
        info = None
        if definition is not None:
            unit_id = definition.get("unitID")
            info = {"name": definition["name"], "displayName": names(definition), "unitId": unit_id,
                    "unit": {"displayName": names(units.get(unit_id, {}))} if unit_id is not None else None}
        return {"attributeId": attribute_id, "info": info}

    def modifier(row, index):
        func = row["func"]
        kind = {"LocationGroupModifier": ("groupId", "groupID"),
                "LocationRequiredSkillModifier": ("skillTypeId", "skillTypeID"),
                "OwnerRequiredSkillModifier": ("skillTypeId", "skillTypeID"),
                "EffectStopper": ("effectId", "effectID")}.get(func)
        return {"declarationIndex": index, "func": func,
                "domain": "targetID" if row["domain"] == "target" else row["domain"],
                "operation": None if func == "EffectStopper" else row["operation"],
                "modifiedAttribute": attribute(row.get("modifiedAttributeID")),
                "modifyingAttribute": attribute(row.get("modifyingAttributeID")),
                "filter": {"kind": kind[0], "id": row[kind[1]]} if kind else None}

    def project(type_id):
        result = []
        for declaration in sorted(dogma.get(type_id, {}).get("dogmaEffects", []), key=lambda d: d["effectID"]):
            row = effects[declaration["effectID"]]
            result.append({"effectId": row["_key"], "isDefault": declaration["isDefault"], "name": row["name"],
                           "category": row["effectCategoryID"], "isOffensive": row.get("isOffensive", False),
                           "isAssistance": row.get("isAssistance", False),
                           **{key + "Attribute": attribute(row.get(key + "AttributeID")) for key in REFERENCES},
                           "modifiers": [modifier(m, i) for i, m in enumerate(row.get("modifierInfo", []))]})
        return result

    # Real fixed-source hull, active/passive module, skill, implant, internal empty type,
    # stopper (source alias target) and signed -1 assignment. No synthetic sample is called native.
    samples = {0, 587, 438, 2048, 3300, 9942, 447, 484}
    # Exercise every imported declaration shape present on types, not just the five GUI examples.
    seen = set()
    for type_id, row in sorted(dogma.items()):
        for declaration in row.get("dogmaEffects", []):
            effect = effects[declaration["effectID"]]
            shapes = {(m["func"], m["domain"], m.get("operation")) for m in effect.get("modifierInfo", [])}
            shapes.add(("category", effect["effectCategoryID"]))
            if shapes - seen:
                samples.add(type_id)
                seen.update(shapes)
    assert types[0]["published"] is False and project(0) == []
    return project, sorted(samples)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    parser.add_argument("--sde", type=Path)
    args = parser.parse_args()
    lock = json.loads((ROOT / "data/source-lock.json").read_text("utf-8"))
    path = args.sde or Path(os.environ.get("NENGINE_SDE_ZIP", ROOT / ".cache/sde" / lock["sourceUrl"].split("/")[-1]))
    assert hashlib.sha256(path.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(path) as archive:
        project, samples = source_effects(archive)
    schema = json.loads((ROOT / "src/NEngine.Host/Fitting/type-effects-v1.schema.json").read_text("utf-8"))
    Draft202012Validator.check_schema(schema)
    request_schema, response_schema = (validator(schema, key) for key in ("request", "response"))
    invalid = json.loads((ROOT / "tests/fixtures/type-effects-v1/invalid.json").read_text("utf-8"))
    legacy = json.loads((ROOT / "src/NEngine.Host/Fitting/fit-eval-v1.schema.json").read_text("utf-8"))
    goldens = json.loads((ROOT / "tests/fixtures/fit-eval-v1/catalog.response.json").read_text("utf-8"))
    search = json.loads((ROOT / "tests/fixtures/fit-eval-v1/localized-search.json").read_text("utf-8"))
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
            return reply["result"] if mode == "serve" else reply["result"]["structuredContent"]

        try:
            discovery = None
            if mode == "mcp":
                call("initialize", {"protocolVersion": "2025-06-18"})
                tools = call("tools/list", {})["result"]["tools"]
                discovered = next(t["inputSchema"] for t in tools if t["name"] == METHOD)
                Draft202012Validator.check_schema(discovered)
                discovery = Draft202012Validator(discovered)
            engine = invoke("engine.info", {})
            for type_id in samples:
                request = {"schemaVersion": VERSION, "typeId": type_id}
                request_schema.validate(request)
                if discovery:
                    discovery.validate(request)
                result = invoke(METHOD, request)
                response_schema.validate(result)
                assert result == {"schemaVersion": VERSION, "engineVersion": engine["engineVersion"],
                                  "dataBuild": lock["buildNumber"], "dataSourceSha256": lock["sha256"],
                                  "typeId": type_id, "source": "official-sde:typeDogma.dogmaEffects+dogmaEffects",
                                  "semantics": "static-declarations", "effects": project(type_id)}, type_id
                count += 1
            for raw in invalid:
                bad = json.loads(raw)
                # JSON Schema cannot know SDE identity or duplicate keys lost by JSON parsing.
                semantic = isinstance(bad, dict) and (bad.get("typeId") == 2147483647
                                                      or raw.count('"typeId"') > 1)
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
            # Strict legacy responses are still byte-shape compatible, not merely additive-friendly.
            for golden in goldens:
                result = invoke("catalog.type", golden["request"])
                validator(legacy, "catalogTypeInfo").validate(result)
                assert result == golden["response"]
            result = invoke("catalog.search", search["request"])
            validator(legacy, "catalogPage").validate(result)
            assert result == search["response"]
            request = json.loads((ROOT / "tests/fixtures/fit-eval-v1/rifter.request.json").read_text("utf-8"))
            result = invoke("fit.evaluate", request)
            validator(legacy, "response").validate(result)
            result["engineVersion"] = "__ENGINE_VERSION__"
            assert result == json.loads((ROOT / "tests/fixtures/fit-eval-v1/rifter.response.json").read_text("utf-8"))
        finally:
            process.stdin.close()
            process.wait(timeout=30)
            error = process.stderr.read()
            assert process.returncode == 0 and not error, (process.returncode, error)
    print(f"{count} actual Host/MCP responses match pinned SDE declarations, names, units and schemas; "
          "discovery/admission and strict legacy catalog/evaluate regressions passed")


if __name__ == "__main__":
    main()
