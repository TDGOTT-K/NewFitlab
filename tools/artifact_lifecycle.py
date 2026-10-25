"""New disposable-artifact lifecycle metadata, not cleanup admission or a deletion command.

The producer must exclusively create the directory under an admitted root while holding the
shared retention mutex. This pure model cannot establish that physical provenance. Readers
must still apply the existing identity, reference, denial and protected-path admission.
"""
import json
from pathlib import PureWindowsPath
import re
import sys

SCHEMA = "artifact-retention-v1"
MAX_BYTES = 16384
MAX_REQUEST_BYTES = 2 * MAX_BYTES
FIELDS = {"schemaVersion", "owner", "run", "artifactId", "path", "category", "regeneration",
          "createdUtc", "retainUntilUtc", "writer", "references", "state", "outcome", "identity"}


def text(value, name, maximum=512):
    if not isinstance(value, str) or not value or len(value) > maximum or "\0" in value:
        raise ValueError("Invalid " + name)
    return value


def number(value, name):
    if type(value) is not int or not 0 <= value <= 9223372036854775807:
        raise ValueError("Invalid " + name)
    return value


def validate(record):
    if not isinstance(record, dict) or record.keys() != FIELDS or record["schemaVersion"] != SCHEMA:
        raise ValueError("Unsupported artifact record")
    for name in ("owner", "run", "artifactId"):
        if not re.fullmatch(r"[A-Za-z0-9_-]{1,128}", text(record[name], name, 128)):
            raise ValueError("Invalid " + name)
    path = PureWindowsPath(text(record["path"], "path", 1024))
    if not path.is_absolute() or ".." in path.parts:
        raise ValueError("Artifact path must be an absolute, non-traversing Windows path")
    identity = record["identity"]
    if not isinstance(identity, dict) or identity.keys() != {"device", "fileId"}:
        raise ValueError("Invalid directory identity")
    for name in ("device", "fileId"):
        if not re.fullmatch(r"[0-9a-f]{1,32}", text(identity[name], name, 32)):
            raise ValueError("Invalid directory identity")
    if int(identity["fileId"], 16) == 0:
        raise ValueError("Directory file identity unavailable")
    if record["category"] not in ("temporary", "regenerable-cache"):
        raise ValueError("Only explicit regenerable artifacts may be registered")
    text(record["regeneration"], "regeneration", 2048)
    number(record["createdUtc"], "createdUtc")
    if number(record["retainUntilUtc"], "retainUntilUtc") < record["createdUtc"]:
        raise ValueError("Retention deadline precedes creation")
    writer = record["writer"]
    if not isinstance(writer, dict) or writer.keys() != {"lease", "pid", "startedUtcTicks"}:
        raise ValueError("Invalid writer identity")
    text(writer["lease"], "writer lease", 128)
    if number(writer["pid"], "writer pid") == 0:
        raise ValueError("Writer pid must be positive")
    number(writer["startedUtcTicks"], "writer start")
    refs = record["references"]
    if not isinstance(refs, list) or len(refs) > 32:
        raise ValueError("Too many references")
    for reference in refs:
        text(reference, "reference")
    if len(set(refs)) != len(refs):
        raise ValueError("Duplicate reference")
    if (record["state"], record["outcome"]) not in (
            ("active", None), ("closed", "success"), ("closed", "failed")):
        raise ValueError("Invalid lifecycle state/outcome")
    if len(json.dumps(record, ensure_ascii=False).encode("utf-8")) > MAX_BYTES:
        raise ValueError("Artifact record exceeds byte limit")
    return record


def create(*, owner, run, artifact_id, path, category, regeneration, created_utc, retain_until_utc,
           writer, references, identity):
    """Called only after exclusive new-directory creation; never adopts an existing artifact."""
    return validate({"schemaVersion": SCHEMA, "owner": owner, "run": run, "artifactId": artifact_id,
                     "path": path, "category": category, "regeneration": regeneration,
                     "createdUtc": created_utc, "retainUntilUtc": retain_until_utc, "writer": writer,
                     "references": references, "state": "active", "outcome": None, "identity": identity})


def transition(record, lease, operation, *, reference=None, outcome=None):
    validate(record)
    if lease != record["writer"]["lease"]:
        raise ValueError("Writer lease mismatch")
    if operation == "close":
        if outcome not in ("success", "failed"):
            raise ValueError("Close requires an explicit outcome")
        if record["state"] == "closed" and record["outcome"] != outcome:
            raise ValueError("A closed outcome cannot be rewritten")
        return validate(record | {"state": "closed", "outcome": outcome})
    if operation not in ("reference", "dereference"):
        raise ValueError("Unsupported lifecycle operation")
    text(reference, "reference")
    refs = record["references"]
    if operation == "reference":
        refs = refs if reference in refs else refs + [reference]
    else:
        refs = [entry for entry in refs if entry != reference]
    return validate(record | {"references": refs})


def decision(record, now_utc):
    """No stale-process inference, reference discovery, directory scan or deletion authority."""
    validate(record)
    number(now_utc, "nowUtc")
    if record["state"] == "active":
        reason = "active-writer"
    elif record["outcome"] != "success":
        reason = "unresolved-failed-run"
    elif record["references"]:
        reason = "explicit-reference"
    elif now_utc < record["retainUntilUtc"]:
        reason = "retention-deadline"
    else:
        reason = "closed-unreferenced-expired-regenerable"
    return {"schemaVersion": SCHEMA, "artifactId": record["artifactId"], "path": record["path"],
            "candidate": reason == "closed-unreferenced-expired-regenerable", "reason": reason,
            "deletionAuthority": False}


def request(command):
    operation = command["operation"]
    if operation == "create":
        return create(**command["registration"])
    if operation == "decide":
        return decision(command["record"], command["nowUtc"])
    return transition(command["record"], command["lease"], operation,
                      reference=command.get("reference"), outcome=command.get("outcome"))


if __name__ == "__main__":
    try:
        payload = sys.stdin.buffer.read(MAX_REQUEST_BYTES + 1)
        if len(payload) > MAX_REQUEST_BYTES:
            raise ValueError("Lifecycle request exceeds byte limit")
        result = request(json.loads(payload))
        print(json.dumps(result, ensure_ascii=False, separators=(",", ":")))
    except (ValueError, KeyError, TypeError) as error:
        print(json.dumps({"error": str(error)}), file=sys.stderr)
        raise SystemExit(2) from error
