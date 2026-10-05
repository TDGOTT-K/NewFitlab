"""Explicit capture identity, candidate sealing, read-only inspection and approved publication."""
import argparse
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
from workboard import reference_bundle


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[1])
    commands = parser.add_subparsers(dest="command", required=True)
    identify = commands.add_parser("identity")
    identify.add_argument("plan")
    seal = commands.add_parser("seal")
    seal.add_argument("plan")
    seal.add_argument("observations")
    seal.add_argument("target")
    inspect = commands.add_parser("inspect")
    inspect.add_argument("bundle")
    inspect.add_argument("--historical-only", action="store_true")
    publish = commands.add_parser("publish")
    publish.add_argument("candidate")
    publish.add_argument("target")
    publish.add_argument("--approval", required=True)
    args = parser.parse_args()
    try:
        if args.command == "identity":
            result = reference_bundle.identity(args.root, args.plan)
        elif args.command == "seal":
            result = reference_bundle.seal(args.root, args.plan, args.observations, args.target)
        elif args.command == "inspect":
            bundle = reference_bundle._path(args.root, args.bundle)
            result = reference_bundle.inspect(bundle, None if args.historical_only else args.root)
        else:
            result = reference_bundle.publish(args.root, args.candidate, args.target, args.approval)
    except (OSError, ValueError, KeyError, TypeError, StopIteration) as error:
        print(json.dumps({"error": str(error)}, ensure_ascii=False), file=sys.stderr)
        return 1
    print(json.dumps(result, ensure_ascii=False, indent=2))
    return 1 if result.get("capture_matches") is False else 0


if __name__ == "__main__":
    raise SystemExit(main())
