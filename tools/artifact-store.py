"""Internal bounded metadata I/O; invoke only through artifact-run.ps1's shared short mutex.

No deletion, adoption, recursive registry enumeration, stale-lease recovery or D fallback.
The physical root/identity/guard checks are mandatory even when metadata says candidate=true.
"""
import contextlib
import json
import math
import os
from pathlib import Path, PureWindowsPath
import stat
import sys
import time

import artifact_lifecycle as model
from check_storage import scratch_snapshot

ROOT = Path("E:/AO-Scratch-NewFitlab")
MARKER = "artifact-retention.v1.json"
PENDING = "artifact-retention.v1.pending"
CATEGORIES = {"temporary": "temp", "regenerable-cache": "cache"}


class ReaderBudgetExhausted(ValueError):
    pass


class ReaderBudget:
    """A debit-only slice of the parent pass, never a fresh pass allowance."""
    def __init__(self, remaining):
        fields = {"seconds", "scans", "readBytes", "deadlineUtcMilliseconds"}
        if not isinstance(remaining, dict) or remaining.keys() != fields:
            raise ValueError("Reader requires explicit remaining time/scan/read allowances")
        seconds = remaining["seconds"]
        if type(seconds) not in (int, float) or not math.isfinite(seconds) or not 0 <= seconds <= 15:
            raise ValueError("Invalid parent remaining time")
        for name in ("scans", "readBytes"):
            model.number(remaining[name], "remaining " + name)
        model.number(remaining["deadlineUtcMilliseconds"], "parent deadline")
        self.remaining = remaining.copy()
        self.used = {"scans": 0, "readBytes": 0}
        self.started = time.monotonic()
        # Include subprocess startup/transit time; never restart the parent's time slice on receipt.
        until_parent_deadline = max(0, remaining["deadlineUtcMilliseconds"] / 1000 - time.time())
        self.deadline = self.started + min(seconds, until_parent_deadline)

    def take(self, *, scans=0, read_bytes=0):
        if (time.monotonic() >= self.deadline or scans > self.remaining["scans"] or
                read_bytes > self.remaining["readBytes"]):
            raise ReaderBudgetExhausted("Parent reader budget exhausted before I/O")
        self.remaining["scans"] -= scans
        self.remaining["readBytes"] -= read_bytes
        self.used["scans"] += scans
        self.used["readBytes"] += read_bytes

    def usage(self):
        return self.used | {"seconds": max(0, time.monotonic() - self.started)}


def query(path, budget):
    if budget is not None:
        budget.take(scans=1)
    return path.lstat()


def checked_path(value, budget=None):
    """Check existing ancestors root-first, never resolving through a reparse point."""
    if os.name != "nt":
        raise OSError("Artifact persistence requires the admitted Windows E root")
    windows = PureWindowsPath(value)
    base = PureWindowsPath(str(ROOT))
    if ".." in windows.parts or not windows.is_relative_to(base):
        raise ValueError("Artifact path is outside the fixed scratch root")
    tail = windows.relative_to(base).parts
    if len(tail) != 5 or tail[0] != "engine" or tail[1] not in CATEGORIES.values():
        raise ValueError("Expected an exact engine/{temp,cache}/owner/run/artifact path")
    for segment in tail[2:]:
        if not model.re.fullmatch(r"[A-Za-z0-9_-]{1,128}", segment):
            raise ValueError("Invalid artifact path segment")
    path = Path(str(windows))
    chain = list(reversed(path.parents)) + [path]
    for ancestor in chain:
        try:
            info = query(ancestor, budget)
        except FileNotFoundError:
            continue
        if info.st_file_attributes & 0x400 or not stat.S_ISDIR(info.st_mode):
            raise OSError("Linked/non-directory artifact ancestor: " + str(ancestor))
    return path


def identity(path, budget=None):
    info = query(path, budget)
    if info.st_file_attributes & 0x400 or not stat.S_ISDIR(info.st_mode) or not info.st_ino:
        raise OSError("Artifact directory identity unavailable or linked")
    return {"device": format(info.st_dev, "x"), "fileId": format(info.st_ino, "x")}


def guard():
    # This operation writes only bounded metadata. The producer retains its own bulk preflight.
    with contextlib.redirect_stdout(sys.stderr):
        scratch_snapshot(ROOT, 2 * model.MAX_BYTES)


def encoded(record):
    model.validate(record)
    payload = json.dumps(record, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    if len(payload) > model.MAX_BYTES:
        raise ValueError("Artifact metadata exceeds byte limit")
    return payload


def write_record(path, record, *, initial):
    payload = encoded(record)
    checked_path(str(path))
    if record["identity"] != identity(path):
        raise ValueError("Artifact directory identity changed")
    target = path / MARKER
    if not initial:
        # Never replace an unknown marker or a path whose identity changed since the caller read it.
        current = read_record(str(path), budget=None)
        if current["writer"] != record["writer"] or current["artifactId"] != record["artifactId"]:
            raise ValueError("Artifact writer/registration changed")
    temporary = target if initial else path / PENDING
    # Failure preserves any partial file as unknown evidence; no automatic cleanup path.
    with temporary.open("xb") as output:
        output.write(payload)
        output.flush()
        os.fsync(output.fileno())
    checked_path(str(path))
    if record["identity"] != identity(path):
        raise ValueError("Artifact directory changed during metadata update")
    if not initial:
        os.replace(temporary, target)


def create_record(registration):
    values = registration.copy()
    category = values["category"]
    if category not in CATEGORIES:
        raise ValueError("Only explicit regenerable artifacts may be registered")
    expected = ROOT / "engine" / CATEGORIES[category] / values["owner"] / values["run"] / values["artifact_id"]
    if PureWindowsPath(values["path"]) != PureWindowsPath(str(expected)):
        raise ValueError("Registration path does not exactly match owner/run/artifact")
    if "identity" in values:
        raise ValueError("Directory identity must come from exclusive creation, not the caller")
    # Validate all caller-controlled metadata before the first physical write.
    model.create(**values, identity={"device": "0", "fileId": "1"})
    path = checked_path(str(expected))
    guard()
    path.mkdir(parents=True, exist_ok=False)
    checked_path(str(path))
    record = model.create(**values, identity=identity(path))
    write_record(path, record, initial=True)
    return record


def read_record(value, budget):
    path = checked_path(value, budget)
    directory_identity = identity(path, budget)
    try:
        query(path / PENDING, budget)
    except FileNotFoundError:
        pass
    else:
        raise ValueError("Incomplete metadata update; retain artifact")
    marker = path / MARKER
    info = query(marker, budget)
    if info.st_file_attributes & 0x400 or not stat.S_ISREG(info.st_mode) or info.st_size > model.MAX_BYTES:
        raise OSError("Artifact registration is linked, oversized or not a regular file")
    # Precharge the open/query AND the requested bytes, including one growth/EOF sentinel.
    requested = info.st_size + 1
    if budget is not None:
        budget.take(scans=1, read_bytes=requested)
    with marker.open("rb") as source:
        if budget is not None:
            budget.take()
        payload = source.read(requested)
    if len(payload) != info.st_size:
        raise ValueError("Artifact registration changed size while reading")
    record = model.validate(json.loads(payload))
    checked_path(str(path), budget)
    if (PureWindowsPath(record["path"]) != PureWindowsPath(str(path)) or
            record["identity"] != directory_identity or identity(path, budget) != directory_identity):
        raise ValueError("Artifact path/directory identity mismatch")
    return record


def retained(value, reason):
    return {"schemaVersion": model.SCHEMA, "artifactId": None, "path": value,
            "candidate": False, "reason": reason, "deletionAuthority": False}


def request(command):
    operation = command["operation"]
    if operation == "create":
        return create_record(command["registration"])
    path = command["path"]
    if operation in ("decide", "record"):
        budget = ReaderBudget(command["remaining"])
        try:
            directory = path
            if operation == "record":
                marker = PureWindowsPath(path)
                if not marker.is_absolute() or marker.name != MARKER:
                    raise ValueError("Expected absolute registration file")
                directory = str(marker.parent)
            record = read_record(directory, budget)
            budget.take()
            result = (model.decision(record, command["nowUtc"]) if operation == "decide" else
                      {"Status": "record", "Record": record, "Detail": "identity-bound-registration"})
        except (OSError, ValueError, KeyError, TypeError) as error:
            status = "unknown"
            if isinstance(error, ReaderBudgetExhausted):
                detail = "parent-reader-budget-exhausted"
            else:
                detail = "missing-unknown-or-identity-mismatch"
                if isinstance(error, FileNotFoundError):
                    status = "missing"
                elif isinstance(error, (ValueError, KeyError, TypeError)):
                    status = "invalid"
            result = (retained(path, detail) if operation == "decide" else
                      {"Status": status, "Record": None, "Detail": detail})
        return {"result": result, "usage": budget.usage()}
    record = read_record(path, budget=None)
    updated = model.transition(record, command["lease"], operation,
                               reference=command.get("reference"), outcome=command.get("outcome"))
    guard()
    write_record(checked_path(path), updated, initial=False)
    return updated


if __name__ == "__main__":
    try:
        payload = sys.stdin.buffer.read(model.MAX_REQUEST_BYTES + 1)
        if len(payload) > model.MAX_REQUEST_BYTES:
            raise ValueError("Artifact store request exceeds byte limit")
        result = request(json.loads(payload))
        print(json.dumps(result, ensure_ascii=False, separators=(",", ":")))
    except (OSError, ValueError, KeyError, TypeError) as error:
        print(json.dumps({"error": str(error)}), file=sys.stderr)
        raise SystemExit(2) from error
