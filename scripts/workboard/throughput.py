"""Opt-in, read-only receipt accounting. Process minutes are not coding time or product progress."""
import json
import math
import sqlite3
import time
from collections import Counter
from itertools import islice
from pathlib import Path

from .resources import common_dir


MAX_RECORDS = 4096
MAX_ROWS = 100
MAX_WARNINGS = 40
MAX_RECEIPT_BYTES = 2 * 1024 * 1024
WORK_KINDS = ("implementation", "reference", "tooling", "unknown")


def _number(value):
    if not isinstance(value, (int, float)) or isinstance(value, bool):
        return False
    try:
        return math.isfinite(value)
    except OverflowError:
        return False


def _task(record):
    value = record.get("task")
    return value if isinstance(value, str) and len(value) <= 100 else None


def _text(value):
    return value[:200] if isinstance(value, str) else None


def _kind(record, tasks):
    frozen = record.get("task_spec")
    value = frozen.get("work_kind") if isinstance(frozen, dict) else None
    source = "request.task_spec"
    if not isinstance(frozen, dict) or "work_kind" not in frozen:
        task = tasks.get(_task(record), {})
        value, source = task.get("work_kind"), "current_task"
    return (value if value in WORK_KINDS else "unknown"), source


class _Scan:
    def __init__(self):
        self.counts = Counter()
        self.warnings = []
        self.truncated = {}
        self.warning_count = 0

    def warn(self, code, path):
        self.counts[code] += 1
        self.warning_count += 1
        if len(self.warnings) < MAX_WARNINGS:
            self.warnings.append({"code": code, "receipt": str(path)[-500:]})

    def paths(self, directory, source, directories=False):
        if not directory.is_dir():
            self.truncated[source] = False
            return []
        try:
            entries = list(islice(directory.iterdir(), MAX_RECORDS + 1))
        except OSError:
            self.warn("unreadable_directory", directory)
            self.truncated[source] = True
            return []
        self.truncated[source] = len(entries) > MAX_RECORDS
        self.counts[source + "_entries_scanned"] = min(len(entries), MAX_RECORDS)
        if directories:
            return sorted(p for p in entries[:MAX_RECORDS] if p.is_dir())
        return sorted(p for p in entries[:MAX_RECORDS] if p.suffix == ".json" and p.is_file())

    def load(self, path, required=True):
        if not path.is_file():
            if required:
                self.warn("missing_receipt", path)
            return None
        try:
            if path.stat().st_size > MAX_RECEIPT_BYTES:
                self.warn("oversized_receipt", path)
                return None
            value = json.loads(path.read_text(encoding="utf-8"))
            if not isinstance(value, dict):
                raise ValueError("receipt is not an object")
            return value
        except (OSError, UnicodeError, ValueError):
            self.warn("invalid_receipt", path)
            return None


def _identity(request, path):
    claim = request.get("claim")
    if (isinstance(claim, dict) and _task(request) and isinstance(claim.get("epoch"), int)
            and not isinstance(claim["epoch"], bool)):
        return "{}:{}".format(_task(request), claim["epoch"])
    return "directory:" + path.name


def _worker(path, tasks, scan):
    request = scan.load(path / "request.json") or {}
    result = scan.load(path / "exit.json", required=False)
    kind, kind_source = _kind(request, tasks)
    row = {"id": _identity(request, path), "task": _task(request), "work_kind": kind,
           "kind_source": kind_source, "receipt": str(path), "state": "exit_missing",
           "start": None, "end": None, "timing": "unknown"}
    if result is None:
        scan.counts["worker_exit_missing"] += 1
        return row
    if result.get("model_started") is False:
        row.update(state="not_started", timing="not_applicable")
        return row
    code = result.get("exit_code")
    if not isinstance(code, int) or isinstance(code, bool):
        row["state"] = "returned_outcome_unknown"
        scan.warn("worker_outcome_unknown", path)
    else:
        row["state"] = "returned_success" if (code == 0 and not result.get("timed_out")
                                               and not result.get("error")) else "returned_failure"
    start = result.get("wrapper_started", request.get("wrapper_started"))
    finish = result.get("wrapper_finished", result.get("finished"))
    seconds = result.get("seconds")
    exact = _number(start)
    if not exact:
        preflight = request.get("preflight")
        if isinstance(preflight, dict):
            receipt = scan.load(path / "preflight/result.json") or {}
            start = receipt.get("finished") if receipt.get("passed") is True else None
        else:
            start = request.get("started")
        if _number(start):
            row["timing"] = "approximate"
    else:
        row["timing"] = "exact"
    if _number(start) and not _number(finish) and _number(seconds) and seconds >= 0:
        finish = start + seconds
    if not _number(start) or not _number(finish) or finish < start:
        scan.warn("worker_time_unknown", path)
        row["timing"] = "unknown"
        return row
    row.update(start=start, end=finish)
    return row


def _workers(directory, tasks, scan):
    found, conflicted = {}, set()
    for path in scan.paths(directory, "workers", directories=True):
        row = _worker(path, tasks, scan)
        old = found.get(row["id"])
        if old:
            scan.warn("duplicate_worker_identity", path)
            conflict = any(old[key] != row[key] for key in ("start", "end", "work_kind", "state"))
            if conflict:
                scan.warn("conflicting_worker_identity", path)
                if old["timing"] == row["timing"] == "exact":
                    conflicted.add(row["id"])
            quality = {"exact": 3, "approximate": 2, "not_applicable": 1, "unknown": 0}
            if quality[row["timing"]] > quality[old["timing"]]:
                found[row["id"]] = row
        else:
            found[row["id"]] = row
    for identity in conflicted:
        found[identity].update(start=None, end=None, timing="unknown", state="conflicting_receipts")
    return list(found.values())


def _clip(start, end, lower, upper):
    return max(0, min(end, upper) - max(start, lower))


def _integral(intervals, lower, upper):
    changes = Counter({lower: 0, upper: 0})
    for start, end in intervals:
        start, end = max(start, lower), min(end, upper)
        if end > start:
            changes[start] += 1
            changes[end] -= 1
    previous, active, area, occupied, peak = lower, 0, 0, 0, 0
    histogram = Counter()
    for stamp, change in sorted(changes.items()):
        elapsed = stamp - previous
        histogram[active] += elapsed
        area += active * elapsed
        if active:
            occupied += elapsed
            peak = max(peak, active)
        active += change
        previous = stamp
    return {"peak": peak, "mean_over_window": round(area / (upper - lower), 6),
            "process_minutes": round(area / 60, 6), "occupied_wall_minutes": round(occupied / 60, 6),
            "wall_minutes_by_concurrency": {str(k): round(v / 60, 6) for k, v in sorted(histogram.items())}}


def _validation(directory, scan, lower, upper):
    rows, seen, counts, waits, runs = [], set(), Counter(), [], []
    for path in scan.paths(directory, "validation"):
        value = scan.load(path)
        if value is None:
            continue
        identity = value.get("run_id", value.get("id", path.stem))
        if not isinstance(identity, str) or len(identity) > 100:
            scan.warn("invalid_validation_identity", path)
            identity = path.stem
        if identity in seen:
            scan.warn("duplicate_validation_identity", path)
            continue
        seen.add(identity)
        requested, acquired, finished = (value.get(k) for k in ("requested", "acquired", "finished"))
        stamps = [v for v in (requested, acquired, finished) if _number(v)]
        if stamps and (min(stamps) > upper or (_number(finished) and finished <= lower)):
            continue
        if not stamps:
            scan.warn("validation_time_unknown", path)
        elif ((_number(requested) and _number(acquired) and acquired < requested)
              or (_number(finished) and finished < max(stamps))):
            scan.warn("validation_invalid_time", path)
            requested, acquired, finished = None, None, None
        state = value.get("state", "unknown")
        if state not in ("waiting", "running", "finished", "not_started", "orphan_running", "interrupted"):
            state = "unknown"
        counts[state] += 1
        counts["orphan_tail_unknown"] += state == "orphan_running"
        failed = (bool(value.get("error")) or value.get("passed") is False
                  or (_number(value.get("exit_code")) and value["exit_code"] != 0)
                  or state in ("not_started", "interrupted", "orphan_running"))
        counts["failed"] += failed
        if state == "finished" and "passed" not in value and "exit_code" not in value and not failed:
            counts["finished_result_unknown"] += 1
        waiting_end = acquired if _number(acquired) else finished if state == "not_started" else None
        if _number(requested) and _number(waiting_end) and waiting_end >= requested:
            waits.append((requested, waiting_end))
        elif state != "finished" or not _number(requested):
            counts["wait_time_unknown"] += 1
        if _number(acquired) and _number(finished) and finished >= acquired:
            runs.append((acquired, finished))
        elif state in ("running", "orphan_running", "finished"):
            counts["run_time_unknown"] += 1
        rows.append({"id": identity, "name": _text(value.get("name")), "lane": _text(value.get("lane")),
                     "state": state, "failed": failed, "receipt": str(path),
                     "requested": requested if _number(requested) else None,
                     "acquired": acquired if _number(acquired) else None,
                     "finished": finished if _number(finished) else None})
    keys = ("waiting", "running", "failed", "finished", "not_started", "orphan_running", "interrupted",
            "unknown", "finished_result_unknown", "wait_time_unknown", "run_time_unknown", "orphan_tail_unknown")
    return {"counts": {k: counts[k] for k in keys}, "wait": _integral(waits, lower, upper),
            "run": _integral(runs, lower, upper), "receipts": rows[:MAX_ROWS], "rows_truncated": len(rows) > MAX_ROWS}


def _reviews(tasks, claims, workers, upper, scan, board):
    by_id, rows = {r["id"]: r for r in workers}, []
    try:
        submissions = {(r["task"], r["epoch"]): r["submitted"] for r in board.db.execute(
            "SELECT s.* FROM submission_times s JOIN claims c ON s.task=c.task AND s.epoch=c.epoch "
            "WHERE c.state='submitted'")}
    except sqlite3.OperationalError:
        submissions = {}
        scan.counts["submission_timestamp_table_unavailable"] += 1
    for task_id, claim in sorted(claims.items()):
        if claim.get("state") != "submitted":
            continue
        try:
            details = json.loads(claim.get("details", "{}"))
            if not isinstance(details, dict):
                raise ValueError("details is not an object")
        except (TypeError, ValueError):
            scan.warn("invalid_claim_details", task_id)
            details = {}
        stamp = submissions.get((task_id, claim.get("epoch")),
                                details.get("submitted_at", details.get("submitted_utc")))
        source = "submitted_at"
        timing = "exact"
        if not _number(stamp):
            worker = by_id.get("{}:{}".format(task_id, claim.get("epoch")), {})
            stamp, source, timing = worker.get("end"), "returned_proxy", worker.get("timing", "unknown")
        if not _number(stamp) or stamp > upper:
            stamp, source, timing = None, "unknown", "unknown"
            scan.counts["review_age_unknown"] += 1
        kind, kind_source = _kind({**details, "task": task_id}, tasks)
        rows.append({"task": task_id, "epoch": claim.get("epoch"), "work_kind": kind,
                     "kind_source": kind_source, "age_minutes": round((upper - stamp) / 60, 6)
                     if stamp is not None else None, "age_source": source, "timing": timing})
    known = [r["age_minutes"] for r in rows if r["age_minutes"] is not None]
    return {"count": len(rows), "oldest_age_minutes": max(known) if known else None,
            "age_unknown": sum(r["age_minutes"] is None for r in rows),
            "tasks": rows[:MAX_ROWS], "rows_truncated": len(rows) > MAX_ROWS}


def flow_metrics(root, tasks, board, *, hours=6, now=None):
    """Reconstruct closed intervals only; no PID liveness, mtime, events.jsonl or source-line inference.

    Legacy seconds are aligned to preflight.finished or request.started, with an unknown launch gap.
    Missing exits never contribute duration. Resource finished is not proof that a test suite passed.
    Scan and detail limits are reported: a truncated report is a sample, not the whole recent window.
    """
    upper = time.time() if now is None else now
    if not _number(hours) or hours <= 0 or not _number(upper):
        raise ValueError("hours must be positive and now must be a finite epoch timestamp")
    lower, scan = upper - hours * 3600, _Scan()
    if not _number(lower):
        raise ValueError("window must have finite epoch bounds")
    common = common_dir(root)
    claims = board.claims()
    workers = _workers(common / "workboard-runs", tasks, scan)
    intervals, minutes, exact_minutes, approximate_minutes, rows = [], Counter(), Counter(), Counter(), []
    counts = Counter()
    for row in workers:
        claim = claims.get(row["task"], {})
        if row["id"] == "{}:{}".format(row["task"], claim.get("epoch")):
            row["claim_state"] = claim.get("state")
        start, end = row["start"], row["end"]
        if start is not None:
            seconds = _clip(start, end, lower, upper)
            if not seconds:
                continue
            intervals.append((start, end))
            minutes[row["work_kind"]] += seconds / 60
            target = exact_minutes if row["timing"] == "exact" else approximate_minutes
            target[row["work_kind"]] += seconds / 60
        else:
            # Untimed records are visible even if their relation to the window cannot be proved.
            scan.counts["worker_window_membership_unknown"] += 1
        counts[row["state"]] += 1
        counts[row["timing"]] += 1
        rows.append({**row, "window_process_minutes": round(seconds / 60, 6) if start is not None else None})
    worker_result = {"concurrency": _integral(intervals, lower, upper), "counts": dict(counts),
                     "process_minutes_by_work_kind": {k: round(minutes[k], 6) for k in WORK_KINDS},
                     "exact_process_minutes_by_work_kind": {k: round(exact_minutes[k], 6) for k in WORK_KINDS},
                     "approximate_process_minutes_by_work_kind":
                         {k: round(approximate_minutes[k], 6) for k in WORK_KINDS},
                     "runs": rows[:MAX_ROWS], "rows_truncated": len(rows) > MAX_ROWS}
    validation = _validation(common / "validation/runs", scan, lower, upper)
    reviews = _reviews(tasks, claims, workers, upper, scan, board)
    return {"schema": 1, "window": {"start": lower, "end": upper, "hours": hours},
            "workers": worker_result, "validation": validation, "review_queue": reviews,
            "coverage": {"scan_limit_per_source": MAX_RECORDS, "detail_limit": MAX_ROWS,
                         "scan_truncated": scan.truncated, "counts": dict(scan.counts),
                         "warnings_truncated": scan.warning_count > len(scan.warnings)},
            "warnings": scan.warnings,
            "meaning": "Process minutes count recorded process intervals, not coding time or accepted product work.",
            "limitations": ["Approximate timing aligns exit.seconds after preflight or request; launch gap unknown.",
                            "Missing end receipts do not prove liveness; recorded active states are unconfirmed.",
                            "Finished resources without outcome do not prove tests passed or expose all failures.",
                            "returned_proxy review age measures time since return, not the exact submission time.",
                            "Untimed receipts have unknown window membership; truncated scans omit records."]}
