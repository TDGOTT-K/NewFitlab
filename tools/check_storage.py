"""Free-space admission for local/CI output; never deletes, reserves or truncates evidence."""
import time

MODULE_CLOCK = (time.perf_counter_ns(), time.process_time_ns())

import argparse
import contextlib
import json
import os
import shutil
import sys
from pathlib import Path

GIB = 1024 ** 3
OPERATING_HEADROOM = GIB
DIAGNOSTIC_HEADROOM = 2 * GIB
MANAGED = bool(os.environ.get('FITLAB_JOB_ROOT'))
SCRATCH_LIMIT = 9_000_000_000 if MANAGED else 40 * GIB
SCRATCH_FREE = 10 * GIB
RECOVERY = (
    "Preserve existing TRX/traces. Free capacity explicitly or select another results/temporary volume; "
    "set NENGINE_DIAGNOSTICS_DIR to a volume with diagnostic headroom. "
    "No data was cleaned and no samples were retried."
)


def clock():
    return time.perf_counter_ns(), time.process_time_ns()


@contextlib.contextmanager
def measured(context, phase, started=None):
    """Observe existing work, including partial failures; a returned phase is not admission."""
    observed = clock()
    wall, cpu = started or observed
    work = {}

    def emit(event, completed):
        now = observed if event == "begin" else clock()
        print(json.dumps({**context, "kind": "storage_timing", "phase": phase, "event": event,
                          "captured_unix_ns": time.time_ns(), "wall_ms": (now[0] - wall) / 1e6,
                          "cpu_ms": (now[1] - cpu) / 1e6, "completed": completed, "work": work}), flush=True)

    emit("begin", False)
    completed = False
    try:
        yield work
        completed = True
    finally:
        emit("end", completed)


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


def scratch_snapshot(root, expected, work=None):
    """Inspect the actual existing tree; never follow a reparse point or fall back to another volume."""
    work = {} if work is None else work
    work.update(directories=0, entries=0, files=0, vanished=0, root_bytes=0)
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
            work["vanished"] += 1
            continue
        work["directories"] += 1
        with iterator as entries:
            for entry in entries:
                work["entries"] += 1
                try:
                    stat = entry.stat(follow_symlinks=False)
                except FileNotFoundError:
                    # A vanished entry contributes no bytes; other I/O failures still reject admission.
                    work["vanished"] += 1
                    continue
                if entry.is_symlink() or getattr(stat, "st_file_attributes", 0) & 0x400:
                    raise OSError(f"Scratch reparse point is not admitted: {entry.path}")
                if entry.is_dir(follow_symlinks=False):
                    pending.append(entry.path)
                else:
                    total += stat.st_size
                    work["files"] += 1
                    work["root_bytes"] = total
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


def inspect_storage(args, context):
    targets = [(role, getattr(args, role)) for role in ("workspace", "results", "temporary", "diagnostics")
               if getattr(args, role)]
    try:
        if args.scratch_root:
            with measured(context, "scratch") as work:
                scratch_snapshot(args.scratch_root, args.scratch_expected_bytes, work)
        with measured(context, "volumes") as work:
            work["targets"] = len(targets)
            volumes = storage_snapshot(targets, ci_workspace=args.ci_workspace)
            work["volumes"] = len(volumes)
    except OSError as error:
        print(f"Storage inspection failed at {args.stage}: {error}", file=sys.stderr)
        return 1
    print(f"Storage ({args.stage}):\n{describe_storage(volumes)}", flush=True)
    if any(volume["free"] < volume["required"] for volume in volumes):
        print(f"Insufficient storage headroom at {args.stage}. {RECOVERY}", file=sys.stderr)
        return 0 if args.report_only else 1
    return 0


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    for role in ("workspace", "results", "temporary", "diagnostics"):
        parser.add_argument("--" + role)
    parser.add_argument("--stage", required=True)
    parser.add_argument("--report-only", action="store_true")
    parser.add_argument("--ci-workspace", action="store_true")
    parser.add_argument("--scratch-root")
    parser.add_argument("--scratch-expected-bytes", type=int, default=1_000_000_000 if MANAGED else 16 * GIB)
    parser.add_argument("--timing-id", default="")
    args = parser.parse_args(argv)
    context = {"stage": args.stage, "invocation": args.timing_id or f"python-{os.getpid()}", "pid": os.getpid()}
    # Begin wall/CPU values cover module imports and argument parsing, NOT interpreter launch.
    # Caller total minus Python total also includes scheduling, logging and process teardown.
    with measured(context, "python", MODULE_CLOCK) as work:
        work["exit_code"] = inspect_storage(args, context)
        return work["exit_code"]


if __name__ == "__main__":
    raise SystemExit(main())
