"""Free-space admission for local/CI output; never deletes, reserves or truncates evidence."""
import argparse
import shutil
import sys
from pathlib import Path

GIB = 1024 ** 3
OPERATING_HEADROOM = GIB
DIAGNOSTIC_HEADROOM = 2 * GIB
RECOVERY = (
    "Preserve existing TRX/traces. Free capacity explicitly or select another results/temporary volume; "
    "set NENGINE_DIAGNOSTICS_DIR to a volume with diagnostic headroom. "
    "No data was cleaned and no samples were retried."
)


def locate_target(path):
    """Use the nearest existing ancestor, including junctions/mounts, without creating output directories."""
    target = Path(path).absolute().resolve()
    existing = target
    while not existing.exists():
        if existing.parent == existing:
            raise FileNotFoundError(f"No existing volume for target: {target}")
        existing = existing.parent
    return target, existing, existing.stat().st_dev


def storage_snapshot(targets):
    volumes = {}
    for role, path in targets:
        target, existing, device = locate_target(path)
        free = shutil.disk_usage(existing).free
        volume = volumes.setdefault(device, {"free": free, "required": OPERATING_HEADROOM, "targets": []})
        volume["free"] = min(volume["free"], free)
        volume["targets"].append((role, target))
        if role == "diagnostics":
            volume["required"] = OPERATING_HEADROOM + DIAGNOSTIC_HEADROOM
    return list(volumes.values())


def describe_storage(volumes):
    return "\n".join(
        f"free_bytes={volume['free']} required_bytes={volume['required']} "
        + "targets=" + "; ".join(f"{role}:{path}" for role, path in volume["targets"])
        for volume in volumes
    )


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    for role in ("workspace", "results", "temporary", "diagnostics"):
        parser.add_argument("--" + role)
    parser.add_argument("--stage", required=True)
    parser.add_argument("--report-only", action="store_true")
    args = parser.parse_args(argv)
    targets = [(role, getattr(args, role)) for role in ("workspace", "results", "temporary", "diagnostics")
               if getattr(args, role)]
    try:
        volumes = storage_snapshot(targets)
    except OSError as error:
        print(f"Storage inspection failed at {args.stage}: {error}", file=sys.stderr)
        return 1
    print(f"Storage ({args.stage}):\n{describe_storage(volumes)}", flush=True)
    if any(volume["free"] < volume["required"] for volume in volumes):
        print(f"Insufficient storage headroom at {args.stage}. {RECOVERY}", file=sys.stderr)
        return 0 if args.report_only else 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
