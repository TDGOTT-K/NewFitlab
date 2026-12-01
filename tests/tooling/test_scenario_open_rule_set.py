"""Live scenario.open rule-set discovery and admission regression."""
from pathlib import Path
import re
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
from mcp_schema import stdio, validation_errors
from scenario_open_schema import fixtures, main


def validate_rule_set_id(dotnet, schema):
    _, request = list(fixtures())[-1]
    request = {key: value for key, value in request.items() if key != "ruleSetId"}

    def open_call(arguments):
        return "tools/call", {"name": "scenario.open", "arguments": arguments}

    def manifest_id(reply):
        if reply.get("isError"):
            raise SystemExit(f"scenario.open failed: {reply['structuredContent']}")
        return reply["structuredContent"]["manifest"]["ruleSetId"]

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


if __name__ == "__main__":
    main(validate_rule_set_id)
