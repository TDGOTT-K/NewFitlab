"""Read-only unique original117 inventory from source rows and actual retained TRX; no engine execution."""
import json
import re
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
TESTS = ROOT / "tests/NEngine.Integration.Tests/NativeFitting/WarpSources"
REQUESTS = ROOT / "docs/requests/T191/testing"
NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}

def key(cls, method, args):
    return cls + "." + method + json.dumps(args, separators=(",", ":"))

inventory = {}
for cls in ("WarpSourceTests", "WarpSourceBoundaryTests", "WarpSourceHostTests"):
    source = (TESTS / (cls + ".cs")).read_text(encoding="utf-8")
    pattern = r"((?:\s*\[(?:Fact|Theory|InlineData\([^\n]*?\))\])+?)\s*public void (\w+)\("
    for match in re.finditer(pattern, source):
        attrs, method = match.groups()
        if method == "Paired_returned_analysis_metadata_refusals_preserve_independent_case_identity":
            continue
        rows = [json.loads("[" + values + "]") for values in re.findall(r"InlineData\((.*?)\)", attrs)]
        for args in rows or [[]]:
            case = key(cls, method, args)
            assert case not in inventory
            inventory[case] = {"class": cls, "method": method, "args": args, "actual_evidence": []}
assert len(inventory) == 117, len(inventory)

def evidence(case, pin, run, outcome, scope):
    assert case in inventory, case
    item = {"execution_pin": pin, "run": run, "outcome": outcome, "scope": scope}
    if item not in inventory[case]["actual_evidence"]:
        inventory[case]["actual_evidence"].append(item)

# Historical outcomes stay bound to their old helper pin, never current assertions.
for name in ("test-a89d3cf5546f40f1b3c17a3ec63941cb", "test-6b22e470d79e4d08851cc18681f8de3d"):
    run = ROOT / "artifacts/T191" / name
    result = json.loads((run / "result.json").read_text(encoding="utf-8"))
    for trx in (run / "trx").glob("*.trx"):
        for row in ET.parse(trx).findall(".//t:UnitTestResult", NS):
            match = re.search(r"(WarpSource(?:\w+)?Tests)\.(\w+)(?:\((.*)\))?$", row.get("testName"))
            cls, method, parameters = match.groups()
            if method == "Missing_explicit_sources_never_use_real_declared_defaults_for_Validate":
                values = re.match(r"attribute: (\d+)", parameters).group(1)
            else:
                values = re.sub(r"(^|,\s+)\w+:\s*", r"\1", parameters or "")
                values = re.sub(r"\b(True|False)\b", lambda m: m[0].lower(), values)
            case = key(cls, method, json.loads("[" + values + "]"))
            evidence(case, result["actual_head"], str(run.relative_to(ROOT)), row.get("outcome"),
                     "Historical old assertions only; not updated-helper PASS")

natural = "Natural_sources_match_full_public_graph_and_bits"
for filename, args in (("natural-single-result.json", [[447, True, 2]]),
                       ("natural-pair-result.json", [[447, True, 2], [447, False, 2]])):
    data = json.loads((REQUESTS / filename).read_text(encoding="utf-8"))
    for values in args:
        evidence(key("WarpSourceTests", natural, values), data["execution_sha"], data["run"], "Passed",
                 "Later exact selector; capacity repetitions remain one unique original case")

four = json.loads((REQUESTS / "four-boundary-result.json").read_text(encoding="utf-8"))
for method, args in (("Complete_metadata_refuses_inactive_before_invalid_explicit_source", ["rangeAttributeID"]),
                     ("Exact_explicit_units_are_checked_before_inactive_and_value", [1350]),
                     ("Missing_explicit_sources_never_use_real_declared_defaults_for_Validate", [1470]),
                     ("Legal_civilian_zero_never_invents_a_direct_skill_requirement", [])):
    evidence(key("WarpSourceBoundaryTests", method, args), four["execution_sha"], four["run"], "Passed",
             "Later exact four selector/all original assertions")
for filename in ("ten-unit-missing-result.json", "negative-result.json", "metadata-result.json"):
    data = json.loads((REQUESTS / filename).read_text(encoding="utf-8"))
    for case in data["cases_in_execution_order"]:
        kind, attribute = case["sample"].split("-", 1)
        if kind == "metadata":
            method = "Complete_metadata_refuses_inactive_before_invalid_explicit_source"
            evidence(key("WarpSourceBoundaryTests", method, [attribute]), data["execution_sha"],
                     data["run"], "Passed", "Later exact bounded selector/all original assertions")
            continue
        attribute = int(attribute)
        method = {"unit": "Exact_explicit_units_are_checked_before_inactive_and_value",
                  "missing": "Missing_explicit_sources_never_use_real_declared_defaults_for_Validate",
                  "value": "Original_negative_and_zero_activation_gate_keeps_exact_layered_errors"}[kind]
        args = [attribute, 0 if attribute == 73 else -1] if kind == "value" else [attribute]
        evidence(key("WarpSourceBoundaryTests", method, args), data["execution_sha"], data["run"], "Passed",
                 "Later exact bounded selector/all original assertions")
prestate = json.loads((REQUESTS / "representative-result.json").read_text(encoding="utf-8"))
evidence(key("WarpSourceBoundaryTests", "Prestate_failure_keeps_priority_without_erasing_source_coverage", []),
         prestate["source_and_test"], prestate["test_run"], "Passed",
         "Only original7dea assertions actually executed; later state/errors/identity additions unverified")

counts = {"original_unique_cases": 117, "later_bounded_unique_pass_cases": 0,
          "old_prestate_only_pass_cases": 0, "historical_only_pass_cases": 0,
          "historical_failed_without_later_pass_cases": 0, "never_executed_original_cases": 0}
for case in inventory.values():
    runs = case["actual_evidence"]
    if any(r["scope"].startswith("Later") for r in runs):
        state = "later_bounded_unique_pass_cases"
    elif any(r["scope"].startswith("Only original7dea") for r in runs):
        state = "old_prestate_only_pass_cases"
    elif any(r["outcome"] == "Passed" for r in runs):
        state = "historical_only_pass_cases"
    elif runs:
        state = "historical_failed_without_later_pass_cases"
    else:
        state = "never_executed_original_cases"
    case["scope_status"] = state
    counts[state] += 1
assert sum(v for k, v in counts.items() if k != "original_unique_cases") == 117
print(json.dumps({"counts_by_distinct_evidence_scope_not_combined_final_PASS": counts,
                  "cases": list(inventory.values()),
                  "exclusions": "Recording wrappers, paired draft Fact and proposed absence controls not counted. "
                                "Same natural true repeated for capacity counts once. IO zero-byte runs not counts",
                  "final_pin_full117": "Not executed; old successes and later additions not retroactive"}, indent=2))
