"""Explain scheduling from the same dependency/path facts used by claims; no new scheduling authority."""
import time

from .model import overlaps


def work_options(plan, tasks, claims, accepted, priority=(), construction=None, checkpoints=()):
    active = {k: v for k, v in claims.items() if k in tasks and v["state"] in ("running", "submitted", "blocked")}
    slots = max(0, plan.get("max_workers", 4) - sum(v["state"] == "running" for v in claims.values()))
    candidates, waiting, ongoing = [], [], []
    for key, task in tasks.items():
        if task["kind"] != "execution":
            continue
        claim = claims.get(key, {})
        if claim.get("state") == "accepted" or accepted.get(key, {}).get("current"):
            continue
        if key in active:
            state = claim["state"]
            ongoing.append({"task": key, "state": state,
                            "lease_expired": claim.get("expires", 0) <= time.time(),
                            "next": "review_return" if state == "submitted" else
                            "inspect_failure_before_recovery" if state == "blocked" else "continue_and_poll"})
            continue
        if task.get("lifecycle") == "historical":
            continue
        reasons = []
        if task.get("gate"):
            reasons.append({"kind": "gate", "gate": task["gate"]})
        available = (construction or {}).get(key)
        if available is not None:
            reasons.extend(available["reasons"])
        else:
            for dependency in task["depends"]:
                if not accepted.get(dependency, {}).get("current"):
                    reasons.append({"kind": "dependency_evidence" if dependency in accepted else "dependency_output",
                                    "task": dependency})
        conflicts = [other for other in active
                     if not (active[other]["state"] == "submitted" and other in checkpoints) and any(overlaps(a, b)
                     for a in task["write"] for b in tasks[other]["write"])]
        if conflicts:
            reasons.append({"kind": "write_conflict", "tasks": conflicts})
        if reasons:
            waiting.append({"task": key, "reasons": reasons})
        else:
            candidates.append(key)
    candidates.sort(key=lambda k: (priority.index(k) if k in priority else len(priority), k))
    batch = []
    for key in candidates:
        if len(batch) == slots:
            break
        if not any(overlaps(a, b) for old in batch for a in tasks[key]["write"] for b in tasks[old]["write"]):
            batch.append(key)
    return {"authorization": "enabled" if plan["execution_enabled"] else "paused",
            "available_slots": slots, "runnable_candidates": candidates,
            "parallel_batch": batch if plan["execution_enabled"] else [],
            "parallel_after_resume": batch, "hard_waits": waiting, "ongoing": ongoing,
            "capacity_wait": [k for k in candidates if k not in batch],
            "construction": construction or {},
            "running_by_kind": {kind: [key for key, claim in claims.items()
                                       if claim["state"] == "running" and tasks.get(key, {}).get("work_kind") == kind]
                                for kind in ("implementation", "reference", "tooling")},
            "validation_policy": "light checks independent across checkouts; heavy verify queues automatically"}
