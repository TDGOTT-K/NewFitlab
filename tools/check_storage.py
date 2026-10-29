"""Free-space admission for local/CI output; never deletes, reserves or truncates evidence."""
import argparse
import os
import shutil
import sys
from pathlib import Path

GIB = 1024 ** 3
OPERATING_HEADROOM = GIB
DIAGNOSTIC_HEADROOM = 2 * GIB
SCRATCH_LIMIT = 40 * GIB
SCRATCH_FREE = 10 * GIB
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


def storage_snapshot(targets, ci_workspace=False):
    volumes = {}
    for role, path in targets:
        target, existing, device = locate_target(path)
        free = shutil.disk_usage(existing).free
        volume = volumes.setdefault(device, {"free": free, "required": OPERATING_HEADROOM, "targets": []})
        volume["free"] = min(volume["free"], free)
        volume["targets"].append((role, target))
        if role == "diagnostics" or (role == "workspace" and ci_workspace):
            volume["required"] = OPERATING_HEADROOM + DIAGNOSTIC_HEADROOM
    return list(volumes.values())


def scratch_snapshot(root, expected):
    """Inspect the actual existing tree; never follow a reparse point or fall back to another volume."""
    root = Path(root).absolute()
    if expected < 0 or root.resolve(strict=True) != root or not root.is_dir():
        raise OSError(f"Invalid scratch root/expected bytes: {root}, {expected}")
    total = 0
    pending = [root]
    while pending:
        directory = pending.pop()
        try:
            iterator = os.scandir(directory)
        except FileNotFoundError:
            # Concurrent cleanup may remove a directory after it was queued.
            continue
        with iterator as entries:
            for entry in entries:
                try:
                    stat = entry.stat(follow_symlinks=False)
                except FileNotFoundError:
                    # A vanished entry contributes no bytes; other I/O failures still reject admission.
                    continue
                if entry.is_symlink() or getattr(stat, "st_file_attributes", 0) & 0x400:
                    raise OSError(f"Scratch reparse point is not admitted: {entry.path}")
                if entry.is_dir(follow_symlinks=False):
                    pending.append(entry.path)
                else:
                    total += stat.st_size
    free = shutil.disk_usage(root).free
    print(f"scratch_root={root} root_bytes={total} expected_bytes={expected} "
          f"limit_bytes={SCRATCH_LIMIT} free_bytes={free} required_free_bytes={SCRATCH_FREE}", flush=True)
    if total + expected > SCRATCH_LIMIT or free < SCRATCH_FREE:
        raise OSError("Scratch capacity limit: stop this write; no fallback or cleanup.")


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
    parser.add_argument("--ci-workspace", action="store_true")
    parser.add_argument("--scratch-root")
    parser.add_argument("--scratch-expected-bytes", type=int, default=16 * GIB)
    args = parser.parse_args(argv)
    targets = [(role, getattr(args, role)) for role in ("workspace", "results", "temporary", "diagnostics")
               if getattr(args, role)]
    try:
        if args.scratch_root:
            scratch_snapshot(args.scratch_root, args.scratch_expected_bytes)
        volumes = storage_snapshot(targets, ci_workspace=args.ci_workspace)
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
