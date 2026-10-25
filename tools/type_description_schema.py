"""Real child Host/MCP type-description-v1 schema/source parity and strict legacy catalog regression."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import zipfile

from jsonschema import Draft202012Validator

ROOT = Path(__file__).resolve().parents[1]
VERSION = "type-description-v1"
METHOD = "catalog.description"


def validator(schema, definition):
    return Draft202012Validator({"$ref": f"#/$defs/{definition}", "$defs": schema["$defs"]})


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    parser.add_argument("--sde", type=Path)
    args = parser.parse_args()
    lock = json.loads((ROOT / "data/source-lock.json").read_text(encoding="utf-8"))
    path = args.sde or Path(os.environ.get("NENGINE_SDE_ZIP", ROOT / ".cache/sde" / lock["sourceUrl"].split("/")[-1]))
    assert hashlib.sha256(path.read_bytes()).hexdigest() == lock["sha256"]
    with zipfile.ZipFile(path) as archive:
        types = {r["_key"]: r for line in archive.open("types.jsonl") if (r := json.loads(line))}
    schema = json.loads((ROOT / "src/NEngine.Host/Fitting/type-description-v1.schema.json").read_text("utf-8"))
    Draft202012Validator.check_schema(schema)
    request_schema, response_schema = (validator(schema, key) for key in ("request", "response"))
    invalid = json.loads((ROOT / "tests/fixtures/type-description-v1/invalid.json").read_text("utf-8"))
    legacy = json.loads((ROOT / "src/NEngine.Host/Fitting/fit-eval-v1.schema.json").read_text("utf-8"))
    strict_type = validator(legacy, "catalogTypeInfo")
    strict_page = validator(legacy, "catalogPage")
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
            input_schema = None
            if mode == "mcp":
                call("initialize", {"protocolVersion": "2025-06-18"})
                tools = call("tools/list", {})["result"]["tools"]
                input_schema = next(t["inputSchema"] for t in tools if t["name"] == METHOD)
                Draft202012Validator.check_schema(input_schema)
                input_schema = Draft202012Validator(input_schema)
            engine = invoke("engine.info", {})
            # Native samples: ship, equipment, skill, character item, missing property, missing language.
            for type_id in (587, 2889, 3300, 1373, 0, 91849):
                request = {"schemaVersion": VERSION, "typeId": type_id}
                request_schema.validate(request)
                if input_schema:
                    input_schema.validate(request)
                result = invoke(METHOD, request)
                response_schema.validate(result)
                assert result == {"schemaVersion": VERSION, "engineVersion": engine["engineVersion"],
                                  "dataBuild": lock["buildNumber"], "dataSourceSha256": lock["sha256"],
                                  "typeId": type_id, "source": "official-sde:types.description",
                                  "textFormat": "eve-markup", "description": types[type_id].get("description")}
                count += 1
            # Explicitly synthetic schema controls; not claimed as native fixed-SDE empty samples.
            for description in (None, {}, {"en": ""}, {"zz": "<b>&amp;</b>\r\n"}):
                control = dict(result, description=description)
                response_schema.validate(control)
            for raw in invalid:
                bad = json.loads(raw)
                # Unknown type is schema-valid but rejected semantically. Duplicate JSON keys are
                # likewise transport admission, not JSON Schema's post-parse data model.
                if isinstance(bad, dict) and bad.get("typeId") == 2147483647:
                    request_schema.validate(bad)
                elif raw.count('"typeId"') < 2:
                    assert not request_schema.is_valid(bad)
                    if input_schema:
                        assert not input_schema.is_valid(bad)
                params = raw if mode == "serve" else '{"name":"' + METHOD + '","arguments":' + raw + '}'
                rejected = raw_call(METHOD if mode == "serve" else "tools/call", params)
                if mode == "serve":
                    assert rejected["error"]["code"] == -32602 and "result" not in rejected
                elif not isinstance(bad, dict):
                    assert rejected["error"]["code"] == -32602 and "result" not in rejected
                else:
                    assert rejected["result"]["isError"]
                    assert rejected["result"]["structuredContent"]["code"] == -32602
            for golden in goldens:
                result = invoke("catalog.type", golden["request"])
                strict_type.validate(result)
                assert result == golden["response"]
            result = invoke("catalog.search", search["request"])
            strict_page.validate(result)
            assert result == search["response"]
            result = invoke("catalog.search", {})
            strict_page.validate(result)
            assert len(result["types"]) == 50
        finally:
            process.stdin.close()
            process.wait(timeout=30)
            error = process.stderr.read()
            assert process.returncode == 0 and not error, (process.returncode, error)
    print(f"{count} real Host/MCP responses match pinned official source and JSON Schema; "
          "malformed/unknown rejection, synthetic empty schemas and strict legacy catalogs passed")


if __name__ == "__main__":
    main()
