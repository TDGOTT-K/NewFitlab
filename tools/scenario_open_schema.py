"""Validate successful scenario.open fixtures against live MCP discovery (requires jsonschema)."""
import argparse
from decimal import Decimal
import json
from pathlib import Path
import sys

from mcp_schema import discovery_schema, run_with_jsonschema, validation_errors

ROOT = Path(__file__).resolve().parents[1]


def read_fixture(path):
    return json.loads((ROOT / path).read_text(encoding="utf-8"), parse_float=Decimal)


def fixtures():
    catalogs = read_fixture("cases/mcp-station-catalogs.json")
    for name in catalogs:
        catalog = f"cases/{name}"
        for case in read_fixture(catalog):
            yield f"{catalog}:{case['id']}", case["input"]
    directional = "tests/fixtures/combat-replay-v1/directional-contacts.json"
    yield directional, read_fixture(directional)["input"]


def validate(schema):
    samples = list(fixtures())
    failures = validation_errors(schema, samples)
    if failures:
        raise SystemExit("\n".join(f"{fixture} {path}: {message}" for fixture, path, message in failures))
    print(f"{len(samples)} scenario.open fixtures validate against MCP tools/list")

    narrowed = dict(schema, allOf=[*schema.get("allOf", []), {"properties": {"durationSeconds": {"maximum": 14}}}])
    failures = validation_errors(narrowed, samples)
    paid = "cases/docking-cycle-681.json:paid-armor-stop-then-dock-681"
    if (paid, "$.durationSeconds") not in [(fixture, path) for fixture, path, _ in failures]:
        raise SystemExit(f"Negative control did not reject {paid} $.durationSeconds: {failures}")
    print(f"Negative control rejects {paid} $.durationSeconds")


def validate_ship_counts(schema, fixture):
    request = {key: fixture[key] for key in ("seed", "durationSeconds", "teams")}
    ship = fixture["ships"][0]
    ships = [dict(ship, id=f"ship-{i}", name=f"Ship {i}") for i in range(101)]
    samples = {count: dict(request, ships=ships[:count]) for count in (0, 1, 100, 101)}
    failures = validation_errors(schema, samples.items())
    if [(count, path) for count, path, _ in failures] != [(0, "$.ships"), (101, "$.ships")]:
        raise SystemExit(f"Unexpected scenario.open ship count validation: {failures}")
    advertised = schema["properties"]["ships"]
    if (advertised.get("minItems"), advertised.get("maxItems")) != (1, 100):
        raise SystemExit("scenario.open must advertise minItems=1 and maxItems=100")
    print("scenario.open discovery rejects 0 and 101 ships and accepts 1 and 100")
    return samples


def main(regression=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dotnet", type=Path, required=True)
    parser.add_argument("--install-dependency", action="store_true", help="Use a temporary pinned jsonschema install")
    args = parser.parse_args()
    dotnet = args.dotnet.resolve()
    if not args.install_dependency:
        schema = discovery_schema(dotnet)
        validate(schema)
        if regression is not None:
            regression(dotnet, schema)
        return

    raise SystemExit(run_with_jsonschema(Path(sys.argv[0]).resolve(), "--dotnet", str(dotnet)))


if __name__ == "__main__":
    main()
