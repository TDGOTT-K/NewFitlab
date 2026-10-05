"""Bounded restart packet for a 250k coordinator; no dependency on the original preparation conversation."""
import hashlib
import json
import time
from pathlib import Path

from .evidence import catalog
from .model import AssetDiscovery, git, packet, read_json
from .planning import work_options
from .resources import validation_activity
from .dependencies import states, holds, changes


def _construction_brief(construction):
    """Display only: hash every exact pin entry without changing construction or launch authority."""
    return {key: {**state, "pins": [
        {**{field: value for field, value in pin.items() if field != "entries"},
         "entry_count": len(pin["entries"]),
         "entries_sha256": hashlib.sha256(json.dumps(
             pin["entries"], ensure_ascii=False, separators=(",", ":")).encode("utf-8")).hexdigest()}
        for pin in state["pins"]]} for key, state in construction.items()}


def coordinator_packet(root, plan, tasks, board, *, evidence=None, discovery=None):
    if discovery is None:
        with AssetDiscovery(root) as discovery:
            return coordinator_packet(root, plan, tasks, board, evidence=evidence, discovery=discovery)
    discovery.check_root(root)
    config = read_json(Path(root) / "docs/plan/coordinator.json")
    reading = packet(root, {"read": config["read"], "card": config["role_card"],
                            "read_budget_bytes": config["read_budget_bytes"], "id": "coordinator"},
                     discovery=discovery)
    state = board.coordinator_state()
    messages = board.inbox(state["cursor"], limit=21)
    page = [{**m, "body": m["body"][:600], "body_truncated": len(m["body"]) > 600} for m in messages[:20]]
    if evidence is None:
        evidence = catalog(root, plan["suites"], discovery=discovery)
    claims = board.claims()
    accepted = board.accepted(tasks, plan, evidence=evidence, discovery=discovery)
    construction = states(board, tasks, accepted)
    checkpoints = [r["task"] for r in board.db.execute("SELECT task FROM candidates")]
    ready = board.ready(plan, tasks, accepted=accepted, claims=claims, construction=construction)
    after_start = ready if plan["execution_enabled"] else board.ready(
        {**plan, "execution_enabled": True}, tasks, accepted=accepted, claims=claims, construction=construction)
    rows = []
    for task_id, claim in claims.items():
        if claim["state"] in ("accepted", "released"):
            continue
        rows.append({"task": task_id, "owner": claim["owner"], "epoch": claim["epoch"], "state": claim["state"],
                     "lease_expired": claim["expires"] <= time.time(),
                     "next": "poll then review-packet" if claim["state"] == "running" else "review-packet and inbox"})
    options = work_options(plan, tasks, claims, accepted, config["first_wave_priority"],
                           construction, checkpoints)
    return {"schema": 1, "head": git(root, "rev-parse", "HEAD"),
            "worktree_changes": git(root, "status", "--short"), "execution_enabled": plan["execution_enabled"],
            "requires_original_preparer": config["requires_original_preparer"], "reading": reading,
            "saved_context": state, "active_work": rows,
            "messages": {"items": page, "has_more": len(messages) > 20,
                         "next_cursor": page[-1]["seq"] if page else state["cursor"]},
            "evidence": {s: {"current": any(e["current"] and e["suite"] == s for e in evidence),
                             "receipts": [e["path"] for e in evidence if e["current"] and e["suite"] == s][-2:]}
                         for s in plan["suites"]},
            "verified_preparation": [k for k, v in accepted.items() if v["current"]
                                     and tasks[k]["kind"] == "preparation"],
            "ready": ready,
            "work_options": {**options, "construction": _construction_brief(options["construction"])},
            "dependency_repairs": changes(board),
            "held_work": [{"task": key, "epoch": claim["epoch"], "holds": holds(board, key, claim["epoch"])}
                          for key, claim in claims.items() if holds(board, key, claim["epoch"])],
            "validation_activity": validation_activity(root),
            "revalidation_required": [k for k, v in accepted.items() if not v["current"]
                                      and tasks[k]["kind"] == "execution"],
            "revalidation_action": "Historical stale proofs do not require redispatch or refreshing acceptance. "
                                   "Use consumed artifact pins for construction; validate the next integrated batch.",
            "historical_stale_acceptance_count": sum(not v["current"] and
                                                      claims.get(k, {}).get("state") == "accepted"
                                                      for k, v in accepted.items()),
            "after_start_authorization": after_start,
            "gated": [{"id": t["id"], "gate": t["gate"]} for t in tasks.values() if t.get("gate")],
            "priority": config["first_wave_priority"], "max_workers": plan.get("max_workers", 4),
            "launch_policy": "Resume requires authorization; fixed development candidates are not acceptance."}
