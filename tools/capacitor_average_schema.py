"""capacitor-average-v1 schema controls; optional real Host/MCP validation, never a reference generator."""
import argparse
import copy
import json
import os
from pathlib import Path
import subprocess

from jsonschema import Draft202012Validator
from referencing import Registry, Resource

ROOT = Path(__file__).resolve().parents[1]
METHOD = "fit.capacitorAverage"
VERSION = "capacitor-average-v1"


def schemas():
    folder = ROOT / "src/NEngine.Host/Fitting"
    definitions = [json.loads((folder / name).read_text("utf-8")) for name in
                   ("capacitor-average-v1.schema.json", "capacitor-usage-v1.schema.json", "fit-eval-v1.schema.json")]
    registry = Registry()
    for schema in definitions:
        Draft202012Validator.check_schema(schema)
        registry = registry.with_resource(schema["$id"], Resource.from_contents(schema))
    return {key: Draft202012Validator({"$ref": definitions[0]["$id"] + "#/$defs/" + key}, registry=registry)
            for key in ("request", "response")}


def controls(validators, fit):
    # These are synthetic JSON-contract shapes, NOT executed model outputs or reference answers.
    usage = dict(schemaVersion="capacitor-usage-v1", engineVersion="synthetic-contract", dataBuild=0,
                 dataSourceSha256="0" * 64, scope="ownModuleActivationOnly", cyclePolicy="initialCycleIgnoreReload",
                 activationAssumption="successfulActivationWithSelectedCharge",
                 units=dict(cost="GJ/activation", cycle="s/activation", rate="GJ/s"), complete=True,
                 totalOwnUsageGjPerSecond=0, knownOwnUsageSubtotalGjPerSecond=0, modules=[], issues=[],
                 unavailableReasons=[])
    response = dict(schemaVersion=VERSION, model="constantOwnLoadNaturalRechargeNotDiscreteActivationGuarantee",
                    cyclePolicy=usage["cyclePolicy"], activationAssumption=usage["activationAssumption"],
                    supplyAssumption="selectedChargeContinuouslyAvailableNoReload", usage=usage, complete=True,
                    units=dict(capacity="GJ", recharge="s", rate="GJ/s", fraction="0..1"), capacityGj=250,
                    rechargeSeconds=125, peakRechargeGjPerSecond=5, peakSurplusGjPerSecond=5,
                    stableFromFullInAverageModel=True, stableFraction=1, unstableFraction=0, unavailableReasons=[])
    validators["request"].validate(dict(schemaVersion=VERSION, fit=fit))
    validators["response"].validate(response)
    count = 1
    for key in response:
        bad = copy.deepcopy(response)
        del bad[key]
        assert not validators["response"].is_valid(bad), key
        count += 1
    for key, value in (("stableFraction", 25), ("rechargeSeconds", 0), ("complete", False),
                       ("stableFromFullInAverageModel", False), ("peakSurplusGjPerSecond", None)):
        bad = copy.deepcopy(response)
        bad[key] = value
        assert not validators["response"].is_valid(bad), (key, value)
        count += 1
    incomplete = copy.deepcopy(response)
    incomplete["complete"] = False
    for key in ("capacityGj", "rechargeSeconds", "peakRechargeGjPerSecond", "peakSurplusGjPerSecond",
                "stableFromFullInAverageModel", "stableFraction", "unstableFraction"):
        incomplete[key] = None
    incomplete["unavailableReasons"] = [dict(path="med:0", reason="receiptModelRequired")]
    validators["response"].validate(incomplete)
    excessive = copy.deepcopy(response)
    excessive.update(stableFromFullInAverageModel=False, peakSurplusGjPerSecond=-1,
                     stableFraction=None, unstableFraction=None)
    validators["response"].validate(excessive)
    bad = copy.deepcopy(response)
    bad["usage"].update(complete=False, totalOwnUsageGjPerSecond=None, unavailableReasons=["synthetic"])
    assert not validators["response"].is_valid(bad)
    print(f"{count + 3} synthetic contract controls passed; no model/Host execution claimed")


def native_inputs(dotnet, validators, samples):
    count = 0
    for mode in ("serve", "mcp"):
        process = subprocess.Popen([str(dotnet), str(ROOT / "src/NEngine.Cli/bin/Release/net10.0/NEngine.Cli.dll"),
                                    mode, "--stdio"], cwd=ROOT,
                                   env=dict(os.environ, DOTNET_ROOT=str(dotnet.parent)),
                                   stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                   text=True, encoding="utf-8")

        def call(method, params):
            process.stdin.write(json.dumps(dict(jsonrpc="2.0", id=1, method=method, params=params)) + "\n")
            process.stdin.flush()
            return json.loads(process.stdout.readline())["result"]

        def invoke(method, params):
            if mode == "serve":
                return call(method, params)
            tool = call("tools/call", dict(name=method, arguments=params))
            assert not tool.get("isError"), tool
            assert tool["structuredContent"] == json.loads(tool["content"][0]["text"])
            return tool["structuredContent"]

        try:
            discovery = None
            if mode == "mcp":
                call("initialize", dict(protocolVersion="2025-06-18"))
                discovery = Draft202012Validator(next(t["inputSchema"] for t in call("tools/list", {})["tools"]
                                                       if t["name"] == METHOD))
            for sample in samples:
                request = dict(schemaVersion=VERSION, fit=sample["request"])
                validators["request"].validate(request)
                if discovery:
                    discovery.validate(request)
                before = invoke("fit.evaluate", request["fit"])
                result = invoke(METHOD, request)
                validators["response"].validate(result)
                assert result["usage"] == invoke("fit.capacitorUsage", dict(
                    schemaVersion="capacitor-usage-v1", fit=request["fit"]))
                assert result["complete"] == (sample["id"] not in ("nos", "injector"))
                assert "cap.stability" in before["unsupported"]
                assert before == invoke("fit.evaluate", request["fit"])
                count += 1
        finally:
            process.stdin.close()
            process.wait(timeout=30)
            error = process.stderr.read()
            assert process.returncode == 0 and not error, (process.returncode, error)
    print(f"{count} real Host/MCP responses validated using existing native usage inputs, NOT native average captures")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--schema-only", action="store_true")
    mode.add_argument("--dotnet", type=Path)
    args = parser.parse_args()
    validators = schemas()
    samples = json.loads((ROOT / "tests/fixtures/capacitor-usage-v1/pyfa.json").read_text("utf-8"))["samples"]
    controls(validators, samples[-1]["request"])
    if args.dotnet:
        native_inputs(args.dotnet, validators, samples)


if __name__ == "__main__":
    main()
