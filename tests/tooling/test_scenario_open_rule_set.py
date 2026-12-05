"""Live scenario.open discovery and admission regressions."""
from decimal import Decimal
import json
from pathlib import Path
import re
from subprocess import CompletedProcess
import sys
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
from mcp_schema import stdio, validation_errors
from scenario_open_schema import fixtures, main, read_fixture


def validate_fixture_numbers():
    schema = {"type": "number", "maximum": Decimal("1000.5")}
    for token, rejected in (("1000.5", False), ("1000.50000000000001", True), ("1000.5000000000002", True)):
        with patch.object(Path, "read_text", return_value=f'{{"x": {token}}}'):
            request = read_fixture("unused.json")
        if bool(validation_errors(schema, [(token, request["x"])])) != rejected:
            raise SystemExit(f"Unexpected discovery maximum result for {token}")
        replies = '{"id":1,"result":{}}\n{"id":2,"result":{}}\n'
        with patch("mcp_schema.subprocess.run", return_value=CompletedProcess([], 0, replies)) as run:
            stdio(Path("dotnet"), ("tools/call", {"name": "scenario.open", "arguments": request}))
        call = run.call_args.kwargs["input"].splitlines()[1]
        sent = json.loads(call, parse_float=Decimal)["params"]["arguments"]["x"]
        if sent != Decimal(token):
            raise SystemExit(f"Fixture number changed or became a string on the wire: {token} -> {sent!r}")

    integers = [(token, Decimal(token)) for token in ("1.0", "1.00000000000000001")]
    failures = validation_errors({"type": "integer"}, [*integers, ("bool", True), ("int", 1)])
    if [name for name, _, _ in failures] != ["1.00000000000000001", "bool"]:
        raise SystemExit(f"Unexpected integer validation result: {failures}")
    print("Fixture numbers preserve decimal precision in discovery and MCP requests")


def validate_regressions(dotnet, schema):
    validate_fixture_numbers()
    request = {key: value for key, value in list(fixtures())[-1][1].items() if key != "ruleSetId"}

    def open_call(arguments):
        return "tools/call", {"name": "scenario.open", "arguments": arguments}

    def manifest_id(reply):
        if reply.get("isError"):
            raise SystemExit(f"scenario.open failed: {reply['structuredContent']}")
        return reply["structuredContent"]["manifest"]["ruleSetId"]

    base = {key: request[key] for key in ("seed", "durationSeconds", "teams")}
    ships = [dict(request["ships"][0], id=f"ship-{i}", name=f"Ship {i}") for i in range(101)]
    counts = {n: dict(base, ships=ships[:n]) for n in (0, 1, 100, 101)}
    failures = validation_errors(schema, [*counts.items(), ("empty teams", dict(counts[1], teams=[]))])
    if [(name, path) for name, path, _ in failures] != [(0, "$.ships"), (101, "$.ships"), ("empty teams", "$.teams")]:
        raise SystemExit(f"Unexpected discovery result for ship-count or empty-team boundaries: {failures}")
    if tuple(schema["properties"]["ships"].get(key) for key in ("minItems", "maxItems")) != (1, 100):
        raise SystemExit("scenario.open must advertise minItems=1 and maxItems=100")
    empty, single, overflow = stdio(dotnet, *(open_call(counts[n]) for n in (0, 1, 101)))
    manifest_id(single)
    for reply in (empty, overflow):
        error = reply["structuredContent"]
        if not reply.get("isError") or (error["code"], error["message"], error["data"]["path"]) != (
                -32602, "INVALID_INPUT", "ships/durationSeconds"):
            raise SystemExit(f"Expected Host ship count rejection: {error}")

    omitted, explicit_null = stdio(dotnet, open_call(request), open_call(dict(request, ruleSetId=None)))
    active = manifest_id(omitted)
    if not re.fullmatch(r"sha256:[0-9a-f]{64}", active) or manifest_id(explicit_null) != active:
        raise SystemExit("Omission and null must return the same canonical manifest.ruleSetId")
    wrong = active[:-1] + ("0" if active[-1] != "0" else "1")
    malformed = ("sha256:bad", "sha256:" + "A" * 64, active + "\n")
    valid = [request, *(dict(request, ruleSetId=value) for value in (None, active, wrong))]
    invalid = [(value, dict(request, ruleSetId=value)) for value in malformed]
    failures = validation_errors(schema, enumerate(valid))
    if failures or any(not validation_errors(schema, [sample]) for sample in invalid):
        raise SystemExit(f"ruleSetId discovery does not describe the optional canonical ID: {failures}")
    description = schema["properties"]["ruleSetId"].get("description", "")
    if "exactly match" not in description or "manifest.ruleSetId" not in description:
        raise SystemExit("ruleSetId discovery must explain how to select the active ID")

    matched, *rejected = stdio(dotnet, *(open_call(dict(request, ruleSetId=value))
                                         for value in (active, malformed[0], wrong)))
    if manifest_id(matched) != active:
        raise SystemExit("Reopening with manifest.ruleSetId returned a different ID")
    for reply in rejected:
        error = reply["structuredContent"]
        if not reply.get("isError") or (error["code"], error["message"], error["data"]["path"]) != (
                -32008, "VERSION_MISMATCH", "ruleSetId"):
            raise SystemExit(f"Expected ruleSetId VERSION_MISMATCH: {error}")
    print("scenario.open ruleSetId discovery and admission verified over MCP stdio")
    validate_authored_limits(dotnet, schema)
    validate_apply_and_bundle_paths(dotnet, schema, request)


def validate_apply_and_bundle_paths(dotnet, schema, request):
    listed, = stdio(dotnet, ("tools/list", {}), parse_float=Decimal)
    apply, = (tool["inputSchema"] for tool in listed["tools"] if tool["name"] == "scenario.apply")
    validate_apply_payloads(apply)
    validate_apply_time_us(apply)
    owner = request["teams"][0]["id"]
    path = "Lib/Tools.js"
    bundle = {"main.js": "module.exports.loop=()=>{};", path: "  module.exports = 1;\n"}
    invalid = ("", "/x", "a\\b", "a//b", "a/", ".", "a/./b", "..", "a/../b", "a/..")
    samples = [(True, bundle), (True, dict(bundle, **{"a/..\n": ""})),
               (False, {path: ""}), (False, dict(bundle, **{path: None})),
               *((False, dict(bundle, **{name: ""})) for name in invalid)]
    for valid, source in samples:
        opening = dict(request, scripts={owner: source})
        replacing = dict(sessionId="s", opId="a1696132-84dc-4e61-ae06-05c65510f59f",
                         expectedRevision=0, owner=owner, source=source)
        for discovered, payload in ((schema, opening), (apply, replacing)):
            if bool(validation_errors(discovered, [(source, payload)])) == valid:
                raise SystemExit(f"Unexpected script path discovery result for {payload}")
    print("scenario.open scripts and scenario.apply source advertise the same relative path rules")


def validate_authored_limits(dotnet, schema):
    catalog = {name.rsplit(":", 1)[-1]: request for name, request in fixtures()}
    request = dict(catalog["authored-delayed-pulse-resolution"])
    pulse, = request.pop("commands")
    move = catalog["authored-displacement-completion"]["commands"][0]
    move = dict(move, command=dict(move["command"], ship=pulse["command"]["ship"]))
    immediate, = catalog["authored-immediate-kinetic-pulse"]["commands"]
    samples = [
        ("omitted", request, None),
        ("null", dict(request, commands=None), None),
        ("empty", dict(request, commands=[]), None),
        ("unrelated", dict(request, commands=[immediate] * 3), None),
        ("displacement limit", dict(request, commands=[move] * 128), None),
        ("delayed pulse limit", dict(request, commands=[pulse] * 2), None),
        ("both limits", dict(request, commands=[move] * 128 + [pulse] * 2 + [immediate] * 3), None),
        ("displacement overflow", dict(request, commands=[move] * 129), "commands/displacement"),
        ("delayed pulse overflow", dict(request, commands=[pulse] * 3), "commands/2/command/radialPulseAfter"),
    ]
    samples.extend(authored_field_samples(catalog))
    for name, args, path in samples:
        reply, = stdio(dotnet, ("tools/call", {"name": "scenario.open", "arguments": args}))
        failures = validation_errors(schema, [(name, args)])
        if [error[1] for error in failures] != (["$.commands"] if path else []):
            raise SystemExit(f"{name}: unexpected discovery validation result {failures}")
        result = reply["structuredContent"]
        observed = (result["code"], result["message"], result["data"]["path"]) if reply.get("isError") else None
        if observed != ((-32602, "INVALID_INPUT", path) if path else None):
            raise SystemExit(f"{name}: unexpected Host admission result {observed}")
    print("scenario.open authored command count, fields and payload presence verified over stdio")


def authored_field_samples(catalog):
    fields = dict(module="high:0", target="target", range=0, quantity=1, enabled=False, chargeTypeId=185)
    special = {
        "authored-displacement-completion": "displacement",
        "authored-immediate-kinetic-pulse": "radialPulse",
        "authored-delayed-pulse-resolution": "radialPulseAfter",
    }
    payloads = {payload: catalog[fixture]["commands"][0]["command"][payload] for fixture, payload in special.items()}
    yield "normal module command", catalog["independent-auto-repeat-open-apply"], None
    for fixture, payload in special.items():
        request = catalog[fixture]
        authored = request["commands"][0]
        yield f"{payload} omitted fields", request, None
        inactive = {key: value for key, value in payloads.items() if key != payload}
        variants = [("explicit nulls", dict.fromkeys([*fields, *inactive]), None)]
        variants.extend((key, {key: value}, f"commands/0/command/{payload}") for key, value in fields.items())
        variants.extend((f"inactive {key}", {key: value}, f"commands/0/command/{key}")
                        for key, value in inactive.items())
        path = f"commands/0/command/{payload}"
        variants.append(("null active payload", {payload: None}, path))
        command = {key: value for key, value in authored["command"].items() if key != payload}
        yield f"{payload} missing active payload", dict(request, commands=[dict(authored, command=command)]), path
        for name, values, path in variants:
            args = dict(request, commands=[dict(authored, command=dict(authored["command"], **values))])
            yield f"{payload} {name}", args, path


def apply_payloads():
    cases = read_fixture("cases/mcp-command-contract-682.json")
    case, = (case for case in cases if case["id"] == "apply-nullable-inactive-payload")
    for step in case["steps"]:
        args = dict(step["arguments"], sessionId="fixture", opId="00000000-0000-4000-8000-000000000001")
        yield args, step.get("error", False)


def validate_apply_payloads(schema):
    for args, rejected in apply_payloads():
        failures = validation_errors(schema, [("apply-nullable-inactive-payload", args)])
        if bool(failures) != rejected:
            raise SystemExit(f"scenario.apply discovery mismatch for {args}: {failures}")
    print("scenario.apply discovery matches all seven stdio fixture shapes")


def validate_apply_time_us(schema):
    for token, paths in (("1", []), ("1.00000000000000001", ["$.commands[0].timeUs"])):
        catalog = ('[{"id":"apply-nullable-inactive-payload","steps":[{"arguments":'
                   '{"expectedRevision":0,"owner":"red","commands":'
                   '[{"ship":"rifter","action":"deactivate","module":"high:0","timeUs":' + token + '}]}}]}]')
        with patch.object(Path, "read_text", return_value=catalog):
            (args, _), = apply_payloads()
        failures = validation_errors(schema, [(token, args)])
        if [path for _, path, _ in failures] != paths:
            raise SystemExit(f"Unexpected scenario.apply timeUs discovery result for {token}: {failures}")
    print("scenario.apply fixture timeUs accepts the integer and rejects the adjacent fraction")


if __name__ == "__main__":
    main(validate_regressions)
