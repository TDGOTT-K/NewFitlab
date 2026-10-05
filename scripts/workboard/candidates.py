"""Reviewed development checkpoints and explicit, scoped dependency repair signals."""
import json
import time
import uuid
from pathlib import Path

from .dependencies import changes, holds, require_closed, require_unheld, matches_checkout, snapshot
from .integration import verify_integration
from .model import contains, git, overlaps, safe_path


def publish(board, tasks, task_id, reviewer, receipts, note, integrated_head=None):
    from .development import inspect_development
    task = tasks[task_id]
    row = board.claims().get(task_id)
    if not row or row["state"] != "submitted" or row["owner"] == reviewer or not note.strip():
        raise ValueError("candidate requires submitted checkpoint, separate review and a consumption note")
    require_unheld(board, task_id, row["epoch"])
    details = json.loads(row["details"])
    if set(task.get("consumes", {})) != set(task["depends"]):
        raise ValueError("candidate publication requires explicit artifact consumption for every dependency")
    require_closed(board, details, task["write"])
    if set(task["depends"]) != {p["task"] for p in details.get("dependency_pins", [])}:
        raise ValueError("legacy checkpoint needs a reviewed pinned request before speculative publication")
    git(board.root, "diff", "--quiet", "HEAD")
    mapping = verify_integration(board.root, task, details, integrated_head)
    if any(not (board.root / p).is_file() for p in task["outputs"]):
        raise ValueError("candidate required output missing")
    checks = [inspect_development(board.root, Path(p)) for p in receipts]
    if not checks or any(not c["current"] for c in checks) or {c["kind"] for c in checks} != {"build", "test"}:
        raise ValueError("candidate needs current typed dev-build and nonempty passed dev-test receipts")
    from .environment import check_prepared_references
    check_prepared_references(board.root)
    summaries = [{k: v for k, v in check.items() if k != "source"} for check in checks]
    value = {"id": uuid.uuid4().hex, "task": task_id, "head": git(board.root, "rev-parse", "HEAD"),
             "reviewer": reviewer, "checks": summaries, "note": note, "created": time.time(), "mapping": mapping}
    with board.transaction():
        current = board.claims().get(task_id)
        if current != row:
            raise ValueError("checkpoint claim changed during review; inspect its current identity")
        require_unheld(board, task_id, row["epoch"])
        require_closed(board, details, task["write"])
        board.db.execute("INSERT OR REPLACE INTO candidates VALUES (?,?,?,?,?,?)",
                         (task_id, value["id"], value["head"], reviewer, json.dumps(value), value["created"]))
        board.message(task_id, reviewer, "handoff", "Reviewed candidate available; final acceptance pending: "
                      + value["id"] + "; " + note)
    return value


def invalidate(board, tasks, provider, reviewer, paths, reason):
    if not reason.strip() or not paths or any(not safe_path(p) or
                                            not any(contains(s, p) for s in tasks[provider]["write"])
                                            for p in paths):
        raise ValueError("repair needs reason and paths within provider write scope")
    change_id, now = uuid.uuid4().hex, time.time()
    with board.transaction():
        changed, affected = impact(tasks, board.claims(), provider, paths)
        board.db.execute("INSERT INTO dependency_changes VALUES (?,?,?,?,?,?,NULL)",
                         (change_id, provider, json.dumps(changed), reason, reviewer, now))
        for key, claim in affected.items():
            board.db.execute("INSERT INTO work_holds VALUES (?,?,?,?,?)",
                             (key, claim["epoch"], change_id, reason, now))
            board.message(key, reviewer, "blocker", "DEPENDENCY_HOLD " + change_id + ": " + reason
                          + "; save work and stop. Coordinator reconciles this checkout before resume.")
    return {"change": change_id, "provider": provider, "affected": sorted(affected),
            "next": "new protocol workers stop their tree; inspect exit receipts before recover/resume"}


def impact(tasks, claims, provider, paths):
    changed = {provider: paths}
    affected = {}
    # Propagate through actual launch pins. Old launches use declared task edges conservatively.
    while True:
        added = False
        for key, task in tasks.items():
            if key in changed:
                continue
            claim = claims.get(key, {})
            details = json.loads(claim.get("details", "{}"))
            pins = details.get("dependency_pins")
            consumers = list(pins or [])
            pinned = {p["task"] for p in consumers}
            consumers.extend({"task": p, "paths": task.get("consumes", {}).get(p, {}).get(
                "paths", tasks[p]["write"])} for p in task["depends"] if p not in pinned)
            if any(p["task"] in changed and any(overlaps(a, b) for a in p["paths"]
                   for b in changed[p["task"]]) for p in consumers):
                if claim.get("state") in ("running", "submitted", "blocked"):
                    affected[key] = claim
                changed[key] = tasks[key]["write"]
                added = True
        if not added:
            break
    return changed, affected


def clear_change(board, change_id, reviewer, reason):
    change = next((c for c in changes(board) if c["id"] == change_id), None)
    if not change or not reason.strip():
        raise ValueError("open change and reconciliation reason required")
    provider = change["provider"]
    candidate = board.db.execute("SELECT * FROM candidates WHERE task=?", (provider,)).fetchone()
    acceptance = board.db.execute("SELECT * FROM acceptances WHERE task=?", (provider,)).fetchone()
    revision = git(board.root, "rev-parse", "HEAD")
    paths = json.loads(change["paths"])[provider]
    records = [r for r in (candidate, acceptance) if r and r["created"] > change["created"]]
    if not any(matches_checkout(board.root, {"paths": paths, "entries": snapshot(board.root, r["head"], paths)})
               for r in records):
        raise ValueError("publish or accept a reviewed replacement after this repair was opened")
    with board.transaction():
        board.db.execute("UPDATE dependency_changes SET resolved=? WHERE id=?",
                         (json.dumps({"head": revision, "owner": reviewer, "reason": reason,
                                      "at": time.time()}), change_id))
        board.message(provider, reviewer, "decision", "Dependency repair resolved: " + change_id + "; " + reason)
    return {"resolved": change_id, "head": revision,
            "next": "holds fence old tokens; reconcile stopped worktrees, recover and resume with fresh pins"}


def worker_control(board, task_id):
    claim = board.claims()[task_id]
    blocked = holds(board, task_id, claim["epoch"])
    return {"task": task_id, "epoch": claim["epoch"], "action": "stop" if blocked else "continue",
            "holds": blocked, "state": claim["state"]}
